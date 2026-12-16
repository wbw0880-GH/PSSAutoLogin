using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

internal sealed partial class MainForm
{
    private readonly CheckBox autoLaunch = new CheckBox { Text = "登录时自动启动游戏（Steam）", Dock = DockStyle.Fill };
    private readonly Button startGame = new Button { Text = "启动游戏", Dock = DockStyle.Fill };
    private bool waitingForGame;

    private void AddLaunchControls(TableLayoutPanel table)
    {
        StyleSecondaryButton(startGame);
        startGame.Margin = new Padding(3, 4, 8, 4);
        autoLaunch.Checked = config.AutoLaunch;
        autoLaunch.CheckedChanged += delegate { config.AutoLaunch = autoLaunch.Checked; };
        startGame.Click += delegate { LaunchGame(false, false); };
        table.Controls.Add(autoLaunch, 0, 1);
        table.Controls.Add(startGame, 0, 2);
    }

    private void LaunchGame(bool login, bool quick)
    {
        if (busy || captureTimer.Enabled || waitingForGame) return;
        if (login && (!useVisionCheck.Checked || HasEdits()))
        {
            SetStatus("自动启动后登录需要图像识别，请先保存账号并开启识别。", Color.DarkOrange);
            return;
        }
        string title = titleText.Text.Trim();
        if (title.Length == 0) { SetStatus("请先填写窗口标题。", Color.DarkOrange); return; }
        Process[] running = Process.GetProcessesByName("Pixel Starships");
        foreach (Process process in running) process.Dispose();
        if (running.Length != 0)
        {
            SetStatus("游戏进程已运行，请等待窗口出现并检查窗口标题。", Color.DarkOrange);
            return;
        }
        try
        {
            using (Process client = Process.Start(new ProcessStartInfo("steam://rungameid/378760") { UseShellExecute = true })) { }
        }
        catch { SetStatus("无法启动游戏，请检查 Steam 或手动打开 PSS。", Color.DarkRed); return; }
        waitingForGame = true;
        SetBusy(true);
        SetStatus("等待游戏启动，最多 90 秒。请确保加速器已开启，按 Esc 取消等待。", Color.DarkBlue);
        Thread worker = new Thread(delegate()
        {
            Stopwatch watch = Stopwatch.StartNew();
            IntPtr verified = IntPtr.Zero;
            string error = "等待游戏超时，请检查 Steam、网络和加速器。";
            try
            {
                while (watch.ElapsedMilliseconds < 90000)
                {
                    if ((NativeMethods.GetAsyncKeyState(27) & 0x8000) != 0) throw new OperationCanceledException();
                    IntPtr game = GameAutomation.FindGameWindow(title);
                    if (game != IntPtr.Zero)
                    {
                        if (!login) { verified = game; break; }
                        Win32InputDriver input = new Win32InputDriver(game, false);
                        input.Activate(true);
                        using (GameVision vision = new GameVision())
                        {
                            int left = (int)Math.Max(1, 90000 - watch.ElapsedMilliseconds);
                            StartMatch match = vision.WaitForStart(game, Math.Max(.92, config.MatchThreshold), left, input.CheckReady);
                            input.CheckReady();
                            if (match.Page == LoginStart.Main) verified = game;
                            else error = "游戏未停在主界面，已停止自动登录。";
                        }
                        break;
                    }
                    Thread.Sleep(120);
                }
            }
            catch (OperationCanceledException) { error = "已取消等待，未执行登录。"; }
            catch (Exception) { error = "未能确认游戏主界面，请确认游戏可见后重试。"; }
            BeginInvoke((Action)delegate
            {
                waitingForGame = false;
                SetBusy(false);
                if (verified == IntPtr.Zero || GameAutomation.FindGameWindow(title) != verified)
                {
                    if (quick) ShowLauncher();
                    SetStatus(verified == IntPtr.Zero ? error : "游戏窗口发生变化，已停止。", Color.DarkOrange);
                    return;
                }
                if (!login) { SetStatus("已找到游戏窗口，请等待游戏加载。", Color.DarkGreen); return; }
                startPage.SelectedIndex = (int)LoginStart.Main;
                StartLogin(quick, verified);
                if (quick && !busy) ShowLauncher();
            });
        });
        worker.IsBackground = true;
        worker.Start();
    }
}
