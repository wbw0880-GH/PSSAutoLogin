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

internal sealed partial class MainForm : Form
{
    private List<Account> accounts;
    private readonly List<string> recent = new List<string>();
    private bool accountsReadOnly;
    private readonly Button backupButton = new Button();
    private readonly Icon appIcon = new Icon(typeof(MainForm), "PSSAutoLogin.ico");
    private readonly Icon trayIcon;
    private readonly NotifyIcon tray = new NotifyIcon();
    private readonly ContextMenuStrip trayMenu = new ContextMenuStrip();
    private bool picking;
    private bool restoringWindow;
    private readonly ConfigData config;
    private readonly TabControl tabs = new TabControl();
    private readonly ComboBox startPage = new ComboBox();
    private readonly CheckBox useVisionCheck = new CheckBox();
    private readonly CheckBox slowTypingCheck = new CheckBox();
    private readonly CheckBox doubleClickLogin = new CheckBox();
    private readonly TextBox titleText = new TextBox();
    private readonly TextBox settingsPointText = new TextBox();
    private readonly TextBox loginAsPointText = new TextBox();
    private readonly TextBox accountPointText = new TextBox();
    private readonly Button loginButton = new Button();
    private readonly Button detectButton = new Button();
    private readonly Label statusLabel = new Label();
    private readonly Label footer = new Label();
    private const string SafetyHelp = "Esc 中止  ·  本地加密  ·  管理员权限运行";
    private readonly List<Button> captureButtons = new List<Button>();
    private readonly System.Windows.Forms.Timer captureTimer = new System.Windows.Forms.Timer();
    private bool loading;
    private bool busy;
    private int captureCountdown;
    private string captureTarget;
    private Button activeCaptureButton;

    public MainForm()
    {
        Icon = appIcon;
        trayIcon = new Icon(appIcon, SystemInformation.SmallIconSize);
        Text = "PSS 自动登录器 v" + Application.ProductVersion;
        Font = new Font("Microsoft YaHei UI", 9F);
        BackColor = Color.FromArgb(245, 247, 250);
        ClientSize = new Size(692, 612);
        MinimumSize = new Size(666, 638);
        StartPosition = FormStartPosition.CenterScreen;

        try
        {
            accounts = Storage.LoadAccounts();
        }
        catch (Exception)
        {
            accountsReadOnly = true;
            accounts = new List<Account>();
        }
        config = Storage.LoadConfig();
        BuildInterface();
        BindEvents();
        LoadConfigIntoInterface();
        InitializeTray();
        InitializeShortcut();
        if (accountsReadOnly)
        {
            SetBusy(false);
            SetStatus(Storage.CanRestoreAccounts ? "主文件缺失，请点击“备份与恢复”选择备份。" :
                "账号文件无法读取，已锁定账号编辑和登录。原文件未改动。", Color.DarkRed);
        }
    }

    private void InitializeTray()
    {
        tray.Icon = trayIcon;
        tray.Text = "PSS 自动登录器";
        trayMenu.Items.Add("快速切换账号", null, delegate { OpenQuickSwitch(); });
        trayMenu.Items.Add("打开登录器", null, delegate { ShowLauncher(); });
        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add("退出", null, delegate
        {
            if (!NativeMethods.IsWindowEnabled(Handle)) { ShowLauncher(); return; }
            if (busy || captureTimer.Enabled) return;
            if (HasEdits()) ShowLauncher();
            Close();
        });
        trayMenu.Opening += delegate
        {
            foreach (ToolStripItem item in trayMenu.Items) item.Enabled = !busy && !captureTimer.Enabled;
        };
        tray.ContextMenuStrip = trayMenu;
        tray.MouseDoubleClick += delegate(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) ShowLauncher();
        };
        Shown += delegate { tray.Visible = true; };
        Resize += delegate
        {
            if (!restoringWindow && WindowState == FormWindowState.Minimized && tray.Visible)
            {
                showPasswordCheck.Checked = false;
                Hide();
            }
        };
    }

    internal void ShowLauncher()
    {
        if (IsDisposed || Disposing || busy || captureTimer.Enabled) return;
        if (!NativeMethods.IsWindowEnabled(Handle))
        {
            NativeMethods.SetForegroundWindow(NativeMethods.GetLastActivePopup(Handle));
            return;
        }
        // Windows can reapply the minimized state when a hidden form is shown.
        restoringWindow = true;
        try
        {
            Show();
            if (WindowState == FormWindowState.Minimized || NativeMethods.IsIconic(Handle))
                WindowState = FormWindowState.Normal;
        }
        finally { restoringWindow = false; }
        Activate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            tray.Dispose();
            trayMenu.Dispose();
            captureTimer.Dispose();
        }
        base.Dispose(disposing);
        if (disposing)
        {
            trayIcon.Dispose();
            appIcon.Dispose();
        }
    }

    private void BuildInterface()
    {
        TableLayoutPanel root = CreateTable(1, 6);
        root.Padding = new Padding(14);
        root.BackColor = BackColor;
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        Controls.Add(root);

        TableLayoutPanel header = CreateTable(5, 1);
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 112));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 112));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 116));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 70));
        Label heading = new Label
        {
            Text = "PSS 自动登录",
            Dock = DockStyle.Fill,
            Font = new Font(Font.FontFamily, 15F, FontStyle.Bold),
            ForeColor = Color.FromArgb(16, 36, 64),
            TextAlign = ContentAlignment.MiddleLeft
        };
        Label version = new Label
        {
            Text = "v" + Application.ProductVersion,
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(102, 112, 133),
            TextAlign = ContentAlignment.MiddleRight
        };
        header.Controls.Add(heading, 0, 0);
        backupButton.Text = "备份与恢复";
        backupButton.Size = new Size(108, 30);
        backupButton.Anchor = AnchorStyles.Right;
        StyleSecondaryButton(backupButton);
        toolsButton.Text = "识别工具";
        toolsButton.Size = new Size(104, 30);
        toolsButton.Anchor = AnchorStyles.Right;
        StyleSecondaryButton(toolsButton);
        toolsButton.Click += delegate { OpenVisionTools(); };
        quickButton.Text = "快速切换";
        quickButton.Size = new Size(104, 30);
        quickButton.Anchor = AnchorStyles.Right;
        StyleSecondaryButton(quickButton);
        quickButton.Click += delegate { OpenQuickSwitch(); };
        header.Controls.Add(quickButton, 1, 0);
        header.Controls.Add(toolsButton, 2, 0);
        header.Controls.Add(backupButton, 3, 0);
        header.Controls.Add(version, 4, 0);
        root.Controls.Add(header, 0, 0);

        tabs.Dock = DockStyle.Fill;
        tabs.Padding = new Point(14, 6);
        TabPage accountPage = new TabPage("账号");
        TabPage settingsPage = new TabPage("登录设置");
        foreach (TabPage page in new[] { accountPage, settingsPage })
        {
            page.BackColor = Color.White;
            page.Padding = new Padding(10);
        }
        tabs.Controls.Add(accountPage);
        tabs.Controls.Add(settingsPage);
        root.Controls.Add(tabs, 0, 1);

        BuildAccountPage(accountPage);
        BuildManagementPage();

        TableLayoutPanel configLayout = CreateTable(3, 8);
        configLayout.BackColor = Color.White;
        configLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 116));
        configLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        configLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 94));
        for (int i = 0; i < 7; i++) configLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 35));
        configLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        settingsPage.Controls.Add(configLayout);

        titleText.Dock = DockStyle.Fill;
        titleText.Margin = new Padding(3, 5, 3, 3);
        detectButton.Text = "测试窗口";
        detectButton.Dock = DockStyle.Fill;
        detectButton.Margin = new Padding(6, 3, 0, 3);
        StyleSecondaryButton(detectButton);
        configLayout.Controls.Add(MakeLabel("窗口标题"), 0, 0);
        configLayout.Controls.Add(titleText, 1, 0);
        configLayout.Controls.Add(detectButton, 2, 0);
        AddPointRow(configLayout, 1, "锤子图标", settingsPointText, "settings");
        AddPointRow(configLayout, 2, "“登录为”按钮", loginAsPointText, "loginAs");
        AddPointRow(configLayout, 3, "账号输入框", accountPointText, "account");
        TextBox tabHint = new TextBox
        {
            ReadOnly = true,
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            BackColor = Color.White,
            ForeColor = Color.FromArgb(71, 84, 103),
            Text = "Tab 输入密码 · Enter 登录"
        };
        Label noCalibration = new Label
        {
            Text = "自动",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = Color.FromArgb(102, 112, 133)
        };
        configLayout.Controls.Add(MakeLabel("密码与确认"), 0, 4);
        configLayout.Controls.Add(tabHint, 1, 4);
        configLayout.Controls.Add(noCalibration, 2, 4);
        doubleClickLogin.Text = "双击账号直接登录（会发送回车）";
        doubleClickLogin.AutoSize = true;
        doubleClickLogin.Anchor = AnchorStyles.Left;
        configLayout.Controls.Add(MakeLabel("快捷操作"), 0, 5);
        configLayout.Controls.Add(doubleClickLogin, 1, 5);
        configLayout.SetColumnSpan(doubleClickLogin, 2);
        configLayout.Controls.Add(MakeLabel("快速切换热键"), 0, 6);
        configLayout.Controls.Add(shortcut, 1, 6);
        configLayout.Controls.Add(shortcutStatus, 2, 6);
        Label calibrationHelp = new Label
        {
            Text = "捕获后 3 秒内悬停到目标中心。最小化收至托盘，右键托盘图标可快速切换账号。",
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(102, 112, 133),
            TextAlign = ContentAlignment.MiddleLeft
        };
        configLayout.Controls.Add(calibrationHelp, 0, 7);
        configLayout.SetColumnSpan(calibrationHelp, 3);

        FlowLayoutPanel options = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false
        };
        Label startLabel = MakeLabel("起始页");
        startLabel.AutoSize = true;
        startLabel.Dock = DockStyle.None;
        startLabel.Margin = new Padding(0, 7, 4, 0);
        startPage.DropDownStyle = ComboBoxStyle.DropDownList;
        startPage.AccessibleName = "起始页";
        startPage.Width = 106;
        startPage.Margin = new Padding(0, 3, 18, 0);
        startPage.Items.AddRange(new object[] { "主界面", "设置页", "登录框" });
        startPage.SelectedIndex = (int)LoginStart.Main;
        useVisionCheck.Text = "图像识别";
        useVisionCheck.AutoSize = true;
        useVisionCheck.Margin = new Padding(0, 7, 0, 0);
        options.Controls.Add(startLabel);
        options.Controls.Add(startPage);
        options.Controls.Add(useVisionCheck);
        slowTypingCheck.Text = "兼容输入（45 ms）";
        slowTypingCheck.AutoSize = true;
        slowTypingCheck.Margin = new Padding(18, 7, 0, 0);
        options.Controls.Add(slowTypingCheck);
        root.Controls.Add(options, 0, 2);

        loginButton.Text = "一键登录";
        loginButton.Dock = DockStyle.Fill;
        loginButton.Margin = new Padding(0, 4, 0, 4);
        StylePrimaryButton(loginButton);
        root.Controls.Add(loginButton, 0, 3);

        statusLabel.Text = "请选择账号和起始页。开启图像识别后可选“自动判断”。";
        statusLabel.Dock = DockStyle.Fill;
        statusLabel.AutoEllipsis = true;
        statusLabel.TextAlign = ContentAlignment.MiddleLeft;
        root.Controls.Add(statusLabel, 0, 4);

        footer.Text = SafetyHelp;
        footer.Dock = DockStyle.Fill;
        footer.Font = new Font(Font.FontFamily, 8F);
        footer.ForeColor = Color.FromArgb(102, 112, 133);
        footer.TextAlign = ContentAlignment.MiddleCenter;
        root.Controls.Add(footer, 0, 5);
        captureTimer.Interval = 1000;
    }

    private void AddPointRow(TableLayoutPanel table, int row, string label, TextBox output, string target)
    {
        output.ReadOnly = true;
        output.Dock = DockStyle.Fill;
        output.Text = "未校准";
        Button capture = new Button { Text = "捕获位置", Dock = DockStyle.Fill, Tag = target };
        capture.Margin = new Padding(6, 3, 0, 3);
        StyleSecondaryButton(capture);
        capture.Click += CaptureButtonClick;
        captureButtons.Add(capture);
        table.Controls.Add(MakeLabel(label), 0, row);
        table.Controls.Add(output, 1, row);
        table.Controls.Add(capture, 2, row);
    }

    private void BindEvents()
    {
        BindAccountEvents();
        backupButton.Click += delegate { OpenBackups(); };
        startPage.SelectionChangeCommitted += delegate
        {
            switch ((LoginStart)startPage.SelectedIndex)
            {
                case LoginStart.Automatic:
                    SetStatus("无法判断页面时会停止。已知当前页面时，直接指定起始页更快。", Color.DimGray);
                    break;
                case LoginStart.Dialog:
                    SetStatus("将直接输入，请先确认账号框和密码框都为空。", Color.DimGray);
                    break;
                case LoginStart.Settings:
                    SetStatus("请停在游戏设置页，将从“登录为”开始。", Color.DimGray);
                    break;
                case LoginStart.Main:
                    SetStatus("请停在游戏主界面，将从锤子图标开始。", Color.DimGray);
                    break;
            }
        };
        useVisionCheck.CheckedChanged += delegate
        {
            if (useVisionCheck.Checked)
            {
                startPage.Items.Add("自动判断");
            }
            else
            {
                if (startPage.SelectedIndex == (int)LoginStart.Automatic)
                {
                    startPage.SelectedIndex = (int)LoginStart.Main;
                    SetStatus("已关闭图像识别，起始页切回主界面。请确认手动坐标。", Color.DarkOrange);
                }
                startPage.Items.RemoveAt((int)LoginStart.Automatic);
            }
        };
        loginButton.Click += delegate { StartLogin(); };
        detectButton.Click += delegate { DetectWindow(); };
        captureTimer.Tick += CaptureTimerTick;
        FormClosing += MainFormClosing;
    }

    private static TableLayoutPanel CreateTable(int columns, int rows)
    {
        return new TableLayoutPanel
        {
            ColumnCount = columns,
            RowCount = rows,
            Dock = DockStyle.Fill,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
    }

    private static void StylePrimaryButton(Button button)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = Color.FromArgb(29, 78, 216);
        button.BackColor = Color.FromArgb(37, 99, 235);
        button.ForeColor = Color.White;
        button.Font = new Font(button.Font, FontStyle.Bold);
        button.Cursor = Cursors.Hand;
    }

    private static void StyleSecondaryButton(Button button)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderColor = Color.FromArgb(208, 213, 221);
        button.FlatAppearance.MouseOverBackColor = Color.FromArgb(242, 244, 247);
        button.BackColor = Color.White;
        button.ForeColor = Color.FromArgb(52, 64, 84);
        button.Cursor = Cursors.Hand;
    }

    private static Label MakeLabel(string text)
    {
        return new Label
        {
            Text = text,
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(71, 84, 103),
            TextAlign = ContentAlignment.MiddleLeft
        };
    }

    private void LoadConfigIntoInterface()
    {
        titleText.Text = config.WindowTitle;
        useVisionCheck.Checked = config.UseImageRecognition == true;
        slowTypingCheck.Checked = config.UseSlowTyping;
        doubleClickLogin.Checked = config.DoubleClickLogin;
        ViewSelection selection = Storage.LoadSelection(config);
        if (selection.Recent != null)
            foreach (string id in selection.Recent)
                if (recent.Count < 8 && !recent.Contains(id) && accounts.Exists(delegate(Account a) { return a.Id == id; }))
                    recent.Add(id);
        if (selection.StartPage >= 0 && selection.StartPage < startPage.Items.Count)
            startPage.SelectedIndex = selection.StartPage;
        RefreshAccountList(selection.AccountId, false, selection);
        if (startPage.SelectedIndex == (int)LoginStart.Dialog)
            SetStatus("已恢复起始页“登录框”。登录前请确认游戏内账号和密码框都为空。", Color.DarkOrange);
        UpdatePointText(settingsPointText, config.SettingsPoint);
        UpdatePointText(loginAsPointText, config.LoginAsPoint);
        UpdatePointText(accountPointText, config.AccountPoint);
    }

    private static void UpdatePointText(TextBox textBox, PointSetting point)
    {
        textBox.Text = point.IsSet ? String.Format("横向 {0:P1}，纵向 {1:P1}", point.X, point.Y) : "未校准";
    }

    private void SaveConfigFromInterface()
    {
        config.WindowTitle = titleText.Text.Trim();
        config.UseImageRecognition = useVisionCheck.Checked;
        config.UseSlowTyping = slowTypingCheck.Checked;
        config.DoubleClickLogin = doubleClickLogin.Checked;
        config.SwitchShortcut = shortcut.Text;
        if (!accountsReadOnly)
            Storage.RememberSelection(config, new ViewSelection
            {
                AccountId = editingAccount == null ? null : editingAccount.Id,
                Recent = recent.FindAll(delegate(string id) { return accounts.Exists(delegate(Account a) { return a.Id == id; }); }),
                Group = CurrentGroup(),
                FavoritesOnly = favoritesOnly.Checked,
                StartPage = startPage.SelectedIndex
            });
        Storage.SaveConfig(config);
    }

    private void DetectWindow()
    {
        IntPtr window = GameAutomation.FindGameWindow(titleText.Text.Trim(), true);
        if (window == IntPtr.Zero)
        {
            SetStatus("未找到匹配窗口，请确认 PSS 已打开并检查窗口标题。", Color.DarkRed);
            return;
        }
        if (GameAutomation.GameProcessId(window) == 0)
            SetStatus("仅标题匹配，无法确认是 PSS 主窗口。已禁止校准和输入。", Color.DarkOrange);
        else
            SetStatus("已确认 Pixel Starships.exe 主窗口。", Color.DarkGreen);
    }

    private void CaptureButtonClick(object sender, EventArgs e)
    {
        if (busy || captureTimer.Enabled) return;
        if (GameAutomation.FindGameWindow(titleText.Text.Trim()) == IntPtr.Zero)
        {
            SetStatus("校准前请打开 PSS，并确保能查找到游戏窗口。", Color.DarkRed);
            return;
        }
        activeCaptureButton = (Button)sender;
        captureTarget = (string)activeCaptureButton.Tag;
        captureCountdown = 3;
        activeCaptureButton.Text = "3 秒后捕获";
        foreach (Button button in captureButtons) button.Enabled = false;
        backupButton.Enabled = false;
        toolsButton.Enabled = false;
        loginButton.Enabled = false;
        SetStatus("请将鼠标移到游戏内目标中心，保持不动。", Color.DarkBlue);
        captureTimer.Start();
    }

    private void CaptureTimerTick(object sender, EventArgs e)
    {
        captureCountdown--;
        if (captureCountdown > 0)
        {
            activeCaptureButton.Text = captureCountdown + " 秒后捕获";
            return;
        }
        captureTimer.Stop();
        try
        {
            CaptureCurrentPoint();
            SetStatus("位置已记录，继续校准其余位置或开始登录。", Color.DarkGreen);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Color.DarkRed);
        }
        finally
        {
            activeCaptureButton.Text = "捕获位置";
            activeCaptureButton = null;
            foreach (Button button in captureButtons) button.Enabled = true;
            backupButton.Enabled = !busy;
            toolsButton.Enabled = !busy;
            loginButton.Enabled = !accountsReadOnly;
        }
    }

    private void CaptureCurrentPoint()
    {
        IntPtr window = GameAutomation.FindGameWindow(titleText.Text.Trim());
        if (window == IntPtr.Zero) throw new InvalidOperationException("游戏窗口已关闭或标题发生变化。");
        NativeMethods.POINT screenPoint;
        if (!NativeMethods.GetCursorPos(out screenPoint)) throw new InvalidOperationException("无法读取鼠标位置。");
        NativeMethods.POINT clientPoint = screenPoint;
        if (!NativeMethods.ScreenToClient(window, ref clientPoint)) throw new InvalidOperationException("坐标转换失败。");
        NativeMethods.RECT client;
        if (!NativeMethods.GetClientRect(window, out client)) throw new InvalidOperationException("无法读取游戏窗口大小。");
        int width = client.Right - client.Left;
        int height = client.Bottom - client.Top;
        if (width <= 0 || height <= 0 || clientPoint.X < 0 || clientPoint.Y < 0 || clientPoint.X >= width || clientPoint.Y >= height)
            throw new InvalidOperationException("鼠标不在游戏客户区内，请重新捕获。");

        PointSetting point = new PointSetting
        {
            IsSet = true,
            X = (double)clientPoint.X / width,
            Y = (double)clientPoint.Y / height
        };
        if (captureTarget == "settings")
        {
            config.SettingsPoint = point;
            UpdatePointText(settingsPointText, point);
        }
        else if (captureTarget == "loginAs")
        {
            config.LoginAsPoint = point;
            UpdatePointText(loginAsPointText, point);
        }
        else
        {
            config.AccountPoint = point;
            UpdatePointText(accountPointText, point);
        }
        config.WindowTitle = titleText.Text.Trim();
        Storage.SaveConfig(config);
    }

    private void OpenQuickSwitch()
    {
        if (busy || captureTimer.Enabled || dragging || loading || picking || Disposing || IsDisposed) return;
        if (!NativeMethods.IsWindowEnabled(Handle)) return;
        if (accountsReadOnly || accounts.Count == 0 || HasEdits())
        {
            ShowLauncher();
            tabs.SelectedIndex = 0;
            SetStatus(accountsReadOnly ? "账号库只读，请先检查备份。" : HasEdits() ?
                "请先保存或撤销修改，再快速切换账号。" : "请先添加并保存账号。", Color.DarkOrange);
            return;
        }
        showPasswordCheck.Checked = false;
        picking = true;
        try
        {
            string selected = editingAccount == null ? null : editingAccount.Id;
            using (QuickSwitchForm picker = new QuickSwitchForm(accounts, selected, startPage, recent) { Icon = this.Icon })
            {
                if (picker.ShowDialog(this) != DialogResult.OK || picker.SelectedId == null) return;
                string id = picker.SelectedId;
                Account target = accounts.Find(delegate(Account item) { return item.Id == id; });
                if (target == null || HasEdits()) return;
                RefreshAccountList(id);
                if (SelectedAccount() != target || editingAccount != target) return;
                startPage.SelectedIndex = picker.StartPage;
            }
            StartLogin(true);
            if (!busy) ShowLauncher();
        }
        finally { picking = false; }
    }

    private void StartLogin(bool quick = false, IntPtr launchedWindow = default(IntPtr))
    {
        if (busy || captureTimer.Enabled || accountsReadOnly) return;
        footer.Text = ShortcutHelp;
        if (String.IsNullOrEmpty(passwordText.Text))
        {
            MessageBox.Show(this, "游戏密码不能为空。", "无法登录", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        LoginStart start = (LoginStart)startPage.SelectedIndex;
        if (!useVisionCheck.Checked && (!config.AccountPoint.IsSet ||
            (start != LoginStart.Dialog && !config.LoginAsPoint.IsSet) ||
            (start == LoginStart.Main && !config.SettingsPoint.IsSet)))
        {
            string calibrationMessage = start == LoginStart.Main
                ? "请先校准主界面锤子图标、设置页“登录为”和账号输入框的位置。"
                : start == LoginStart.Settings ? "请先校准设置页“登录为”和账号输入框的位置。"
                : "请先校准账号输入框的位置。";
            MessageBox.Show(this, calibrationMessage, "尚未校准", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        IntPtr window = GameAutomation.FindGameWindow(titleText.Text.Trim());
        if (launchedWindow != IntPtr.Zero && (launchedWindow != window || NativeMethods.GetForegroundWindow() != window))
        {
            SetStatus("游戏窗口发生变化，已取消登录。", Color.DarkOrange);
            return;
        }
        if (window == IntPtr.Zero)
        {
            if (autoLaunch.Checked) { LaunchGame(true, quick); return; }
            SetStatus("未找到匹配的 PSS 主窗口，请检查游戏进程和窗口标题。", Color.DarkRed);
            return;
        }

        Account account = SaveCurrentAccount(true);
        if (account == null) return;
        try
        {
            SaveConfigFromInterface();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "设置保存失败：" + ex.Message, "保存失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        Account accountCopy = new Account
        {
            Id = account.Id,
            Name = account.Name,
            Username = account.Username,
            Password = account.Password
        };
        ConfigData configCopy = config.Clone();
        SetBusy(true);
        if (quick) Hide();
        SetStatus("正在自动登录，请勿操作鼠标键盘；按 Esc 可中止。", Color.DarkBlue);
        Thread worker = new Thread(delegate()
        {
            try
            {
                LoginTiming timing = GameAutomation.Run(window, accountCopy, configCopy, start, delegate(string message)
                {
                    BeginInvoke((Action)(delegate { SetStatus(message, Color.DarkBlue); }));
                });
                BeginInvoke((Action)(delegate
                {
                    SetBusy(false);
                    SetStatus(String.Format("登录操作已发送，用时 {0:F2} 秒。{1}",
                        timing.TotalMs / 1000.0, timing.Result), timing.Warning ? Color.DarkOrange : Color.DarkGreen);
                    if (quick && timing.Warning && tray.Visible)
                        tray.ShowBalloonTip(3000, "PSS 自动登录", timing.Result, ToolTipIcon.Warning);
                    footer.Text = String.Format("窗口激活 {0} ms  ·  界面定位 {1} ms  ·  输入与提交 {2} ms",
                        timing.ActivationMs, timing.NavigationMs, timing.InputMs);
                    recent.Remove(accountCopy.Id);
                    recent.Insert(0, accountCopy.Id);
                    if (recent.Count > 8) recent.RemoveAt(8);
                    try { SaveConfigFromInterface(); }
                    catch { footer.Text = "最近使用记录未保存。"; }
                }));
            }
            catch (OperationCanceledException)
            {
                BeginInvoke((Action)(delegate
                {
                    SetBusy(false);
                    if (quick) ShowLauncher();
                    SetStatus("已按 Esc 中止自动操作。", Color.DarkOrange);
                }));
            }
            catch (Exception ex)
            {
                BeginInvoke((Action)(delegate
                {
                    SetBusy(false);
                    if (quick) ShowLauncher();
                    SetStatus("自动登录失败：" + ex.Message, Color.DarkRed);
                }));
            }
        });
        worker.IsBackground = true;
        worker.Start();
    }

    private void SetBusy(bool value)
    {
        busy = value;
        backupButton.Enabled = !value && !captureTimer.Enabled;
        toolsButton.Enabled = !value && !captureTimer.Enabled;
        shortcut.Enabled = !value;
        autoLaunch.Enabled = !value;
        startGame.Enabled = !value;
        update.Enabled = !value && !checking;
        bool canEdit = !value && !accountsReadOnly;
        quickButton.Enabled = canEdit;
        exportButton.Enabled = canEdit;
        importButton.Enabled = canEdit;
        accountTools.Enabled = canEdit;
        groupText.Enabled = canEdit;
        noteText.Enabled = canEdit;
        favoriteCheck.Enabled = canEdit;
        revertButton.Enabled = canEdit;
        accountList.Enabled = canEdit;
        nameText.Enabled = canEdit;
        usernameText.Enabled = canEdit;
        passwordText.Enabled = canEdit;
        titleText.Enabled = !value;
        showPasswordCheck.Enabled = canEdit;
        startPage.Enabled = !value;
        useVisionCheck.Enabled = !value;
        slowTypingCheck.Enabled = !value;
        doubleClickLogin.Enabled = canEdit;
        newButton.Enabled = canEdit;
        saveButton.Enabled = canEdit;
        deleteButton.Enabled = canEdit;
        batchButton.Enabled = canEdit;
        loginButton.Enabled = canEdit;
        detectButton.Enabled = !value;
        foreach (Button button in captureButtons) button.Enabled = !value;
    }

    private void SetStatus(string text, Color color)
    {
        statusLabel.Text = text;
        statusLabel.ForeColor = color;
    }

    private void MainFormClosing(object sender, FormClosingEventArgs e)
    {
        if (busy || captureTimer.Enabled)
        {
            e.Cancel = true;
            SetStatus("请先等待当前操作结束，或按 Esc 中止自动登录。", Color.DarkOrange);
            return;
        }
        if (e.CloseReason == CloseReason.UserClosing && !CanDiscardEdits())
        {
            e.Cancel = true;
            return;
        }
        try
        {
            SaveConfigFromInterface();
        }
        catch
        {
        }
    }
}

