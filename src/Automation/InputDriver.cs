using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

internal interface IInputDriver
{
    void Activate(bool useVision);
    void ClickPoint(PointSetting point, bool waitAfterClick);
    void SendKey(ushort key);
    void SendText(string text);
    void CheckReady();
}

internal sealed class Win32InputDriver : IInputDriver
{
    private const ushort KeyEscape = 0x1B;
    private readonly IntPtr window;
    private readonly uint processId;
    private readonly int characterIntervalMs;
    private NativeMethods.POINT focusPoint;
    private bool typing;

    public Win32InputDriver(IntPtr window, bool useSlowTyping)
    {
        processId = GameAutomation.GameProcessId(window);
        if (processId == 0) throw new InvalidOperationException("无法确认 PSS 主窗口，已停止操作。");
        this.window = window;
        characterIntervalMs = useSlowTyping ? 45 : 20;
    }

    public void Activate(bool useVision)
    {
        CheckCancelled();
        Stopwatch timer = Stopwatch.StartNew();
        if (NativeMethods.IsIconic(window)) NativeMethods.ShowWindowAsync(window, 9);
        if (!IsReady())
        {
            NativeMethods.BringWindowToTop(window);
            NativeMethods.SetForegroundWindow(window);
        }
        // Coordinate-only mode has no visual confirmation that the game has repainted.
        while (timer.ElapsedMilliseconds < 2000)
        {
            CheckCancelled();
            if (IsReady() && (useVision || timer.ElapsedMilliseconds >= 400)) return;
            Thread.Sleep(15);
        }
        throw new InvalidOperationException("游戏窗口未能切换到前台，请切回游戏后重试。");
    }

    private bool IsReady()
    {
        uint currentId;
        if (NativeMethods.GetWindowThreadProcessId(window, out currentId) == 0 || currentId != processId)
            throw new InvalidOperationException("游戏窗口已关闭或进程发生变化，已停止操作。");
        return NativeMethods.GetForegroundWindow() == window && !NativeMethods.IsIconic(window)
            && NativeMethods.IsWindowVisible(window);
    }

    public void CheckReady()
    {
        CheckCancelled();
        if (!IsReady()) throw new InvalidOperationException("游戏窗口已离开前台，已停止操作。");
        if (typing) NativeMethods.RequireVisiblePoint(window, focusPoint.X, focusPoint.Y);
    }

    public void ClickPoint(PointSetting point, bool waitAfterClick)
    {
        CheckReady();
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
        NativeMethods.RequireVisiblePoint(window, target.X, target.Y);
        if (!NativeMethods.SetCursorPos(target.X, target.Y)) throw new InvalidOperationException("无法移动鼠标。");
        Thread.Sleep(100);
        CheckReady();
        NativeMethods.POINT cursor;
        if (!NativeMethods.GetCursorPos(out cursor) || cursor.X != target.X || cursor.Y != target.Y)
            throw new InvalidOperationException("鼠标位置已变化，已取消点击。");
        NativeMethods.RequireVisiblePoint(window, target.X, target.Y);
        focusPoint = target;
        NativeMethods.mouse_event(NativeMethods.MOUSEEVENTF_LEFTDOWN, 0, 0, 0, UIntPtr.Zero);
        Thread.Sleep(70);
        NativeMethods.mouse_event(NativeMethods.MOUSEEVENTF_LEFTUP, 0, 0, 0, UIntPtr.Zero);
        if (waitAfterClick) Thread.Sleep(320);
    }

    public void SendKey(ushort key)
    {
        CheckReady();
        NativeMethods.INPUT[] inputs =
        {
            NativeMethods.KeyboardInput(key, '\0', 0),
            NativeMethods.KeyboardInput(key, '\0', NativeMethods.KEYEVENTF_KEYUP)
        };
        uint sent = NativeMethods.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(NativeMethods.INPUT)));
        if (sent != inputs.Length) throw new InvalidOperationException("Windows 拒绝了键盘输入，请尝试以相同权限运行游戏和登录器。");
    }

    public void SendText(string text)
    {
        typing = true;
        for (int i = 0; i < text.Length; i++)
        {
            CheckReady();
            if (!NativeMethods.PostMessage(window, NativeMethods.WM_CHAR, (UIntPtr)text[i], IntPtr.Zero))
                throw new InvalidOperationException("无法向游戏窗口发送字符，请尝试以相同权限运行游戏和登录器。");
            if (i < text.Length - 1) Thread.Sleep(characterIntervalMs);
        }
    }

    private static void CheckCancelled()
    {
        if ((NativeMethods.GetAsyncKeyState(KeyEscape) & 0x8000) != 0)
            throw new OperationCanceledException();
    }
}
