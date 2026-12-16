using System;
using System.Diagnostics;
using System.Threading;

internal sealed class LoginTiming
{
    public string Result = "请在游戏中确认结果。";
    public bool Warning;
    public long ActivationMs { get; set; }
    public long NavigationMs { get; set; }
    public long InputMs { get; set; }
    public long TotalMs { get { return ActivationMs + NavigationMs + InputMs; } }
}

internal static class GameAutomation
{
    private const ushort KeyTab = 0x09;
    private const ushort KeyEnter = 0x0D;

    public static uint GameProcessId(IntPtr window)
    {
        uint pid;
        if (window == IntPtr.Zero || NativeMethods.GetWindowThreadProcessId(window, out pid) == 0)
            return 0;
        try
        {
            using (Process process = Process.GetProcessById((int)pid))
            {
                if (String.Equals(process.ProcessName, "Pixel Starships", StringComparison.OrdinalIgnoreCase)
                    && process.MainWindowHandle == window) return pid;
            }
        }
        catch (ArgumentException) { }
        catch (InvalidOperationException) { }
        catch (System.ComponentModel.Win32Exception) { }
        return 0;
    }

    public static IntPtr FindGameWindow(string titlePart, bool allowTitleOnly = false)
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
            if (GameProcessId(window) == 0) return true;
            found = window;
            return false;
        }, IntPtr.Zero);
        // Title-only matches are for the diagnostic button, never for calibration or input.
        return found == IntPtr.Zero && allowTitleOnly ? titleMatch : found;
    }

    public static LoginTiming Run(IntPtr window, Account account, ConfigData config, LoginStart start, Action<string> report)
    {
        Stopwatch timer = Stopwatch.StartNew();
        LoginTiming timing = new LoginTiming();
        IInputDriver input = new Win32InputDriver(window, config.UseSlowTyping);
        input.Activate(config.UseImageRecognition == true);
        timing.ActivationMs = timer.ElapsedMilliseconds;

        PointSetting accountPoint;
        if (config.UseImageRecognition == true)
        {
            using (GameVision vision = new GameVision())
            {
                accountPoint = NavigateByImage(window, vision, input, config, start, report);
            }
        }
        else
        {
            accountPoint = NavigateByCoordinates(input, config, start, report);
        }

        long inputStart = timer.ElapsedMilliseconds;
        timing.NavigationMs = inputStart - timing.ActivationMs;
        report("正在输入游戏账号…");
        EnterFields(window, input, account, accountPoint, config.UseImageRecognition == true, report);

        report("正在按回车登录…");
        input.SendKey(KeyEnter);
        timing.InputMs = timer.ElapsedMilliseconds - inputStart;
        if (config.UseImageRecognition == true)
        {
            report("操作已发送，正在观察游戏画面。Esc 可结束观察。");
            WatchResult(window, input, config, timing);
        }
        return timing;
    }

    internal static string Classify(string signal)
    {
        switch (signal)
        {
            case "invalid": return "检测到账号或密码错误提示。";
            case "network": return "检测到网络错误提示，请检查网络或加速器。";
            case "success": return "检测到登录成功提示，请核对游戏内账号。";
            case "main": return "已检测到主界面，请核对游戏内账号。";
            default: return "结果未确认，请查看游戏画面。";
        }
    }

    private static void WatchResult(IntPtr window, IInputDriver input, ConfigData config, LoginTiming timing)
    {
        timing.Result = Classify(null);
        timing.Warning = true;
        Stopwatch watch = Stopwatch.StartNew();
        string last = null;
        bool transitioned = false;
        try
        {
            using (GameVision vision = new GameVision())
            {
                while (watch.ElapsedMilliseconds < config.StepTimeoutMs)
                {
                    Thread.Sleep(160);
                    input.CheckReady();
                    string current = vision.ReadResult(window, config.MatchThreshold, input.CheckReady);
                    input.CheckReady();
                    if (current == "other") transitioned = true;
                    if (current == last && current != "unknown" && current != "other" &&
                        (current != "main" || transitioned))
                    {
                        timing.Result = Classify(current);
                        timing.Warning = current == "invalid" || current == "network";
                        return;
                    }
                    last = current;
                }
            }
        }
        catch (OperationCanceledException) { timing.Result = "已结束观察，请在游戏中确认结果。"; }
        catch (Exception) { timing.Result = "无法继续观察，请在游戏中确认结果。"; }
    }

    internal static void EnterFields(IntPtr window, IInputDriver input, Account account, PointSetting accountPoint,
        bool visual, Action<string> report)
    {
        input.ClickPoint(accountPoint, !visual);
        if (visual) FieldFocus.Wait(window, accountPoint, false, input.CheckReady);
        input.SendText(account.Username);
        Thread.Sleep(200);

        report("正在切换到密码框…");
        input.SendKey(KeyTab);
        if (visual) FieldFocus.Wait(window, accountPoint, true, input.CheckReady);
        else Thread.Sleep(300);

        report("正在输入游戏密码…");
        input.SendText(account.Password);
    }

    private static PointSetting NavigateByImage(IntPtr window, GameVision vision, IInputDriver input,
        ConfigData config, LoginStart start, Action<string> report)
    {
        PointSetting target = null;
        if (start == LoginStart.Automatic)
        {
            report("正在判断当前游戏页面…");
            StartMatch detected = vision.WaitForStart(window, config.MatchThreshold, config.StepTimeoutMs, input.CheckReady);
            start = detected.Page;
            target = detected.Point;
        }

        if (start == LoginStart.Main)
        {
            if (target == null)
            {
                report("正在识别主界面锤子图标…");
                VisionMatch hammer = vision.WaitForMatch(window, "hammer", config.MatchThreshold,
                    Math.Min(2000, config.StepTimeoutMs), input.CheckReady);
                input.CheckReady();
                target = hammer.Found ? hammer.Point : config.SettingsPoint;
                if (target == null || !target.IsSet)
                    throw VisionError(window, vision, "主界面锤子图标", hammer.Score);
            }
            report("正在打开游戏设置…");
            input.ClickPoint(target, false);
            // A match belongs to one frame only. Confirm every subsequent page afresh.
            target = null;
            start = LoginStart.Settings;
        }

        if (start == LoginStart.Settings)
        {
            if (target == null)
            {
                report("正在等待设置页出现…");
                target = RequireMatch(window, vision, "login_as", "设置页“登录为”", config, input);
            }
            report("正在打开账号登录窗口…");
            input.ClickPoint(target, false);
            target = null;
        }

        if (target != null) return target;
        report("正在等待账号登录框出现…");
        return RequireMatch(window, vision, "account", "账号输入框", config, input);
    }

    private static PointSetting NavigateByCoordinates(IInputDriver input, ConfigData config,
        LoginStart start, Action<string> report)
    {
        if (start == LoginStart.Automatic)
            throw new InvalidOperationException("自动判断起始页需要开启图像识别。");
        if (start == LoginStart.Main)
        {
            report("正在打开游戏设置…");
            input.ClickPoint(config.SettingsPoint, true);
            Thread.Sleep(550);
            input.CheckReady();
        }
        if (start != LoginStart.Dialog)
        {
            report("正在打开账号登录窗口…");
            input.ClickPoint(config.LoginAsPoint, true);
            Thread.Sleep(650);
            input.CheckReady();
        }
        return config.AccountPoint;
    }

    private static PointSetting RequireMatch(IntPtr window, GameVision vision, string templateName,
        string displayName, ConfigData config, IInputDriver input)
    {
        VisionMatch match = vision.WaitForMatch(window, templateName, config.MatchThreshold,
            config.StepTimeoutMs, input.CheckReady);
        input.CheckReady();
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
}
