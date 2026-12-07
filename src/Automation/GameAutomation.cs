using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

internal static class GameAutomation
{
    private const ushort KeyTab = 0x09;
    private const ushort KeyEnter = 0x0D;
    private const ushort KeyEscape = 0x1B;

    public static IntPtr FindGameWindow(string titlePart)
    {
        if (String.IsNullOrWhiteSpace(titlePart)) return IntPtr.Zero;
        IntPtr found = IntPtr.Zero;
        IntPtr titleMatch = IntPtr.Zero;
        uint currentProcessId = NativeMethods.GetCurrentProcessId();
        NativeMethods.EnumWindows(delegate(IntPtr window, IntPtr parameter)
        {
            if (!NativeMethods.IsWindowVisible(window)) return true;
            uint windowProcessId;
            NativeMethods.GetWindowThreadProcessId(window, out windowProcessId);
            if (windowProcessId == currentProcessId) return true;
            string title = NativeMethods.GetWindowTitle(window);
            if (title.IndexOf(titlePart, StringComparison.OrdinalIgnoreCase) < 0) return true;
            if (titleMatch == IntPtr.Zero) titleMatch = window;
            try
            {
                using (Process process = Process.GetProcessById((int)windowProcessId))
                {
                    if (String.Equals(process.ProcessName, "Pixel Starships", StringComparison.OrdinalIgnoreCase))
                    {
                        found = window;
                        return false;
                    }
                }
            }
            catch
            {
            }
            return true;
        }, IntPtr.Zero);
        return found != IntPtr.Zero ? found : titleMatch;
    }

    public static void Run(Account account, ConfigData config, bool openLoginDialog, Action<string> report)
    {
        IntPtr window = FindGameWindow(config.WindowTitle);
        if (window == IntPtr.Zero) throw new InvalidOperationException("找不到游戏窗口。");
        Activate(window);
        CheckCancelled();
        Thread.Sleep(400);

        if (openLoginDialog)
        {
            report("正在打开游戏设置…");
            ClickPoint(window, config.SettingsPoint);
            Thread.Sleep(550);
            CheckCancelled();

            report("正在打开账号登录窗口…");
            ClickPoint(window, config.LoginAsPoint);
            Thread.Sleep(650);
            CheckCancelled();
        }

        report("正在输入游戏账号…");
        ClickPoint(window, config.AccountPoint);
        SendTextDirect(window, account.Username);
        Thread.Sleep(200);
        CheckCancelled();

        report("正在切换到密码框…");
        SendKey(KeyTab);
        Thread.Sleep(300);
        CheckCancelled();

        report("正在输入游戏密码…");
        SendTextDirect(window, account.Password);
        CheckCancelled();

        report("正在按回车登录…");
        SendKey(KeyEnter);
    }

    private static void Activate(IntPtr window)
    {
        if (NativeMethods.IsIconic(window)) NativeMethods.ShowWindowAsync(window, 9);
        NativeMethods.BringWindowToTop(window);
        NativeMethods.SetForegroundWindow(window);
    }

    private static void ClickPoint(IntPtr window, PointSetting point)
    {
        CheckCancelled();
        if (point == null || !point.IsSet) throw new InvalidOperationException("存在未校准的位置。");
        NativeMethods.RECT client;
        if (!NativeMethods.GetClientRect(window, out client)) throw new InvalidOperationException("无法读取游戏窗口大小。");
        int width = client.Right - client.Left;
        int height = client.Bottom - client.Top;
        NativeMethods.POINT target = new NativeMethods.POINT
        {
            X = client.Left + (int)Math.Round(point.X * width),
            Y = client.Top + (int)Math.Round(point.Y * height)
        };
        if (!NativeMethods.ClientToScreen(window, ref target)) throw new InvalidOperationException("坐标转换失败。");
        NativeMethods.SetForegroundWindow(window);
        NativeMethods.SetCursorPos(target.X, target.Y);
        Thread.Sleep(100);
        NativeMethods.mouse_event(NativeMethods.MOUSEEVENTF_LEFTDOWN, 0, 0, 0, UIntPtr.Zero);
        Thread.Sleep(70);
        NativeMethods.mouse_event(NativeMethods.MOUSEEVENTF_LEFTUP, 0, 0, 0, UIntPtr.Zero);
        Thread.Sleep(320);
    }

    private static void SendKey(ushort key)
    {
        NativeMethods.INPUT[] inputs =
        {
            NativeMethods.KeyboardInput(key, '\0', 0),
            NativeMethods.KeyboardInput(key, '\0', NativeMethods.KEYEVENTF_KEYUP)
        };
        uint sent = NativeMethods.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(NativeMethods.INPUT)));
        if (sent != inputs.Length) throw new InvalidOperationException("Windows 拒绝了键盘输入，请尝试以相同权限运行游戏和登录器。");
    }

    private static void SendTextDirect(IntPtr window, string text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            CheckCancelled();
            if (!NativeMethods.PostMessage(window, NativeMethods.WM_CHAR, (UIntPtr)text[i], IntPtr.Zero))
                throw new InvalidOperationException("无法向游戏窗口发送字符，请尝试以相同权限运行游戏和登录器。");
            if (i < text.Length - 1) Thread.Sleep(45);
        }
    }

    private static void CheckCancelled()
    {
        if ((NativeMethods.GetAsyncKeyState(KeyEscape) & 0x8000) != 0)
            throw new OperationCanceledException();
    }
}

