using System;
using System.Diagnostics;
using System.Threading;

internal sealed class LoginTiming
{
    public long ActivationMs { get; set; }
    public long NavigationMs { get; set; }
    public long InputMs { get; set; }
    public long TotalMs { get { return ActivationMs + NavigationMs + InputMs; } }
}

internal static class GameAutomation
{
    private const ushort KeyTab = 0x09;
    private const ushort KeyEnter = 0x0D;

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

    public static LoginTiming Run(Account account, ConfigData config, bool openLoginDialog, Action<string> report)
    {
        Stopwatch timer = Stopwatch.StartNew();
        LoginTiming timing = new LoginTiming();
        IInputDriver input = new Win32InputDriver();
        IntPtr window = FindGameWindow(config.WindowTitle);
        if (window == IntPtr.Zero) throw new InvalidOperationException("找不到游戏窗口。");
        Activate(window);
        input.CheckCancelled();
        Thread.Sleep(400);
        timing.ActivationMs = timer.ElapsedMilliseconds;

        using (GameVision vision = config.UseImageRecognition == true ? new GameVision() : null)
        {
            PointSetting accountPoint = config.AccountPoint;
            if (openLoginDialog)
            {
                if (vision != null)
                {
                    report("正在识别主界面锤子图标…");
                    VisionMatch hammer = vision.WaitForMatch(window, "hammer", config.MatchThreshold,
                        Math.Min(2000, config.StepTimeoutMs), input.CheckCancelled);
                    PointSetting settingsPoint = hammer.Found ? hammer.Point : config.SettingsPoint;
                    if (settingsPoint == null || !settingsPoint.IsSet)
                        throw VisionError(window, vision, "主界面锤子图标", hammer.Score);
                    input.ClickPoint(window, settingsPoint);

                    report("正在等待设置页出现…");
                    PointSetting loginAsPoint = RequireMatch(window, vision, "login_as", "设置页“登录为”", config, input);
                    report("正在打开账号登录窗口…");
                    input.ClickPoint(window, loginAsPoint);
                }
                else
                {
                    report("正在打开游戏设置…");
                    input.ClickPoint(window, config.SettingsPoint);
                    Thread.Sleep(550);
                    input.CheckCancelled();

                    report("正在打开账号登录窗口…");
                    input.ClickPoint(window, config.LoginAsPoint);
                    Thread.Sleep(650);
                    input.CheckCancelled();
                }
            }

            if (vision != null)
            {
                report("正在等待账号登录框出现…");
                accountPoint = RequireMatch(window, vision, "account", "账号输入框", config, input);
            }

            long inputStart = timer.ElapsedMilliseconds;
            timing.NavigationMs = inputStart - timing.ActivationMs;
            report("正在输入游戏账号…");
            input.ClickPoint(window, accountPoint);
            input.SendText(window, account.Username);
            Thread.Sleep(200);
            input.CheckCancelled();

            report("正在切换到密码框…");
            input.SendKey(KeyTab);
            Thread.Sleep(300);
            input.CheckCancelled();

            report("正在输入游戏密码…");
            input.SendText(window, account.Password);
            input.CheckCancelled();

            report("正在按回车登录…");
            input.SendKey(KeyEnter);
            timing.InputMs = timer.ElapsedMilliseconds - inputStart;
            return timing;
        }
    }

    private static PointSetting RequireMatch(IntPtr window, GameVision vision, string templateName,
        string displayName, ConfigData config, IInputDriver input)
    {
        VisionMatch match = vision.WaitForMatch(window, templateName, config.MatchThreshold,
            config.StepTimeoutMs, input.CheckCancelled);
        if (match.Found) return match.Point;
        throw VisionError(window, vision, displayName, match.Score);
    }

    private static Exception VisionError(IntPtr window, GameVision vision, string displayName, double score)
    {
        string screenshot = vision.SaveMaskedScreenshot(window);
        string message = "识别" + displayName + "超时（最高匹配 " + score.ToString("P0") +
            "），已停止操作。可调整窗口后重试，或关闭图像识别使用手动坐标。";
        if (!String.IsNullOrEmpty(screenshot)) message += " 脱敏截图：" + screenshot;
        return new InvalidOperationException(message);
    }

    private static void Activate(IntPtr window)
    {
        if (NativeMethods.IsIconic(window)) NativeMethods.ShowWindowAsync(window, 9);
        NativeMethods.BringWindowToTop(window);
        NativeMethods.SetForegroundWindow(window);
    }
}
