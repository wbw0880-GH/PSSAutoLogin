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

internal sealed class MainForm : Form
{
    private List<Account> accounts;
    private readonly bool accountsReadOnly;
    private readonly ConfigData config;
    private readonly ListBox accountList = new ListBox();
    private readonly TextBox nameText = new TextBox();
    private readonly TextBox usernameText = new TextBox();
    private readonly TextBox passwordText = new TextBox();
    private readonly CheckBox showPasswordCheck = new CheckBox();
    private readonly ComboBox startPage = new ComboBox();
    private readonly CheckBox useVisionCheck = new CheckBox();
    private readonly CheckBox slowTypingCheck = new CheckBox();
    private readonly TextBox titleText = new TextBox();
    private readonly TextBox settingsPointText = new TextBox();
    private readonly TextBox loginAsPointText = new TextBox();
    private readonly TextBox accountPointText = new TextBox();
    private readonly Button newButton = new Button();
    private readonly Button saveButton = new Button();
    private readonly Button deleteButton = new Button();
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
        Text = "PSS 自动登录器 v" + Application.ProductVersion;
        Font = new Font("Microsoft YaHei UI", 9F);
        BackColor = Color.FromArgb(245, 247, 250);
        ClientSize = new Size(560, 560);
        MinimumSize = new Size(550, 570);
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
        RefreshAccountList(null);
        LoadConfigIntoInterface();
        if (accountsReadOnly)
        {
            SetBusy(false);
            SetStatus("账号文件无法读取，已锁定账号编辑和登录。原文件未改动。", Color.DarkRed);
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

        TableLayoutPanel header = CreateTable(2, 1);
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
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
        header.Controls.Add(version, 1, 0);
        root.Controls.Add(header, 0, 0);

        TabControl tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(14, 6) };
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

        TableLayoutPanel accountLayout = CreateTable(2, 1);
        accountLayout.BackColor = Color.White;
        accountLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 155));
        accountLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        accountPage.Controls.Add(accountLayout);
        accountList.Dock = DockStyle.Fill;
        accountList.Margin = new Padding(0, 0, 10, 0);
        accountList.IntegralHeight = false;
        accountLayout.Controls.Add(accountList, 0, 0);

        TableLayoutPanel editor = CreateTable(3, 5);
        editor.BackColor = Color.White;
        editor.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 66));
        editor.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        editor.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 88));
        for (int i = 0; i < 3; i++) editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        editor.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        accountLayout.Controls.Add(editor, 1, 0);

        foreach (TextBox input in new[] { nameText, usernameText, passwordText })
        {
            input.Dock = DockStyle.Fill;
            input.Margin = new Padding(3, 5, 3, 3);
        }
        passwordText.UseSystemPasswordChar = true;
        showPasswordCheck.Text = "显示密码";
        showPasswordCheck.AutoSize = true;
        showPasswordCheck.Anchor = AnchorStyles.Left;
        editor.Controls.Add(MakeLabel("显示名称"), 0, 0);
        editor.Controls.Add(nameText, 1, 0);
        editor.SetColumnSpan(nameText, 2);
        editor.Controls.Add(MakeLabel("游戏账号"), 0, 1);
        editor.Controls.Add(usernameText, 1, 1);
        editor.SetColumnSpan(usernameText, 2);
        editor.Controls.Add(MakeLabel("游戏密码"), 0, 2);
        editor.Controls.Add(passwordText, 1, 2);
        editor.Controls.Add(showPasswordCheck, 2, 2);

        newButton.Text = "新建";
        saveButton.Text = "保存";
        deleteButton.Text = "删除";
        FlowLayoutPanel accountButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false
        };
        foreach (Button button in new[] { newButton, saveButton, deleteButton })
        {
            StyleSecondaryButton(button);
            button.Size = new Size(64, 30);
            button.Margin = new Padding(0, 6, 6, 0);
            accountButtons.Controls.Add(button);
        }
        editor.Controls.Add(accountButtons, 0, 3);
        editor.SetColumnSpan(accountButtons, 3);
        Label localOnly = new Label
        {
            Text = accountsReadOnly
                ? "账号库只读。请用原 Windows 用户检查 %LOCALAPPDATA%\\PSSAutoLogin 下的 accounts.dat 和 accounts.dat.bak，恢复后重启。"
                : "保存时使用 Windows DPAPI 加密名称和凭据，本机保留上一版加密备份。",
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(102, 112, 133),
            TextAlign = ContentAlignment.MiddleLeft
        };
        editor.Controls.Add(localOnly, 0, 4);
        editor.SetColumnSpan(localOnly, 3);

        TableLayoutPanel configLayout = CreateTable(3, 6);
        configLayout.BackColor = Color.White;
        configLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 116));
        configLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        configLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 94));
        for (int i = 0; i < 5; i++) configLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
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
        Label calibrationHelp = new Label
        {
            Text = "捕获后 3 秒内将鼠标悬停到目标中心，无需点击。",
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(102, 112, 133),
            TextAlign = ContentAlignment.MiddleLeft
        };
        configLayout.Controls.Add(calibrationHelp, 0, 5);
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
        accountList.SelectedIndexChanged += delegate { LoadSelectedAccount(); };
        newButton.Click += delegate { StartNewAccount(); };
        saveButton.Click += delegate { SaveCurrentAccount(); };
        deleteButton.Click += delegate { DeleteSelectedAccount(); };
        showPasswordCheck.CheckedChanged += delegate { passwordText.UseSystemPasswordChar = !showPasswordCheck.Checked; };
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
        UpdatePointText(settingsPointText, config.SettingsPoint);
        UpdatePointText(loginAsPointText, config.LoginAsPoint);
        UpdatePointText(accountPointText, config.AccountPoint);
    }

    private static void UpdatePointText(TextBox textBox, PointSetting point)
    {
        textBox.Text = point.IsSet ? String.Format("横向 {0:P1}，纵向 {1:P1}", point.X, point.Y) : "未校准";
    }

    private void RefreshAccountList(string selectId)
    {
        loading = true;
        accountList.Items.Clear();
        int selectedIndex = -1;
        for (int i = 0; i < accounts.Count; i++)
        {
            accountList.Items.Add(accounts[i]);
            if (selectId != null && accounts[i].Id == selectId) selectedIndex = i;
        }
        loading = false;
        if (selectedIndex >= 0) accountList.SelectedIndex = selectedIndex;
        else if (accountList.Items.Count > 0) accountList.SelectedIndex = 0;
        else ClearEditor();
    }

    private Account SelectedAccount()
    {
        return accountList.SelectedItem as Account;
    }

    private void LoadSelectedAccount()
    {
        if (loading) return;
        Account account = SelectedAccount();
        if (account == null)
        {
            ClearEditor();
            return;
        }
        nameText.Text = account.Name;
        usernameText.Text = account.Username;
        passwordText.Text = account.Password;
        SetStatus("已选择“" + account.Name + "”。", Color.DimGray);
    }

    private void ClearEditor()
    {
        nameText.Clear();
        usernameText.Clear();
        passwordText.Clear();
    }

    private void StartNewAccount()
    {
        accountList.ClearSelected();
        ClearEditor();
        nameText.Focus();
        SetStatus("输入新账号信息，然后点击“保存账号”。", Color.DimGray);
    }

    private Account SaveCurrentAccount(bool forLogin = false)
    {
        if (accountsReadOnly) return null;
        string name = nameText.Text.Trim();
        string username = usernameText.Text.Trim();
        if (name.Length == 0) name = username;
        if (name.Length == 0 || username.Length == 0)
        {
            MessageBox.Show(this, "显示名称和游戏账号不能为空。", "无法保存", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return null;
        }

        Account selected = SelectedAccount();
        if (forLogin && selected != null &&
            (selected.Name != name || selected.Username != username || selected.Password != passwordText.Text))
        {
            DialogResult answer = MessageBox.Show(this,
                "当前账号有未保存的修改。是否保存修改并继续登录？\n选择“否”会保留编辑内容并取消本次登录。",
                "确认账号修改", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (answer != DialogResult.Yes)
            {
                SetStatus("登录已取消，修改尚未保存。", Color.DimGray);
                return null;
            }
        }
        Account account = new Account
        {
            Id = selected == null ? Guid.NewGuid().ToString("N") : selected.Id,
            Name = name,
            Username = username,
            Password = passwordText.Text,
            Details = selected == null ? new AccountDetails() : selected.Details
        };
        List<Account> updated = new List<Account>(accounts);
        if (selected == null) updated.Add(account);
        else updated[updated.IndexOf(selected)] = account;
        if (!TrySaveAccounts(updated, account.Id)) return null;
        SetStatus("账号已加密保存。", Color.DarkGreen);
        return account;
    }

    private void DeleteSelectedAccount()
    {
        if (accountsReadOnly) return;
        Account account = SelectedAccount();
        if (account == null) return;
        DialogResult answer = MessageBox.Show(this, "确定从列表删除“" + account.Name + "”吗？\n上一版加密备份会保留此账号，直到下次修改账号库。",
            "确认删除", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (answer != DialogResult.Yes) return;
        List<Account> updated = new List<Account>(accounts);
        updated.Remove(account);
        if (TrySaveAccounts(updated, null)) SetStatus("账号已删除。", Color.DimGray);
    }

    private bool TrySaveAccounts(List<Account> updated, string selectId)
    {
        if (accountsReadOnly) return false;
        try
        {
            Storage.SaveAccounts(updated);
        }
        catch (InvalidOperationException)
        {
            SetStatus("账号文件状态已变化，未保存。请重启登录器后重试。", Color.DarkRed);
            return false;
        }
        catch (Exception)
        {
            SetStatus("保存失败，账号列表未更新。请检查文件权限和磁盘空间。", Color.DarkRed);
            return false;
        }
        accounts = updated;
        RefreshAccountList(selectId);
        return true;
    }

    private void SaveConfigFromInterface()
    {
        config.WindowTitle = titleText.Text.Trim();
        config.UseImageRecognition = useVisionCheck.Checked;
        config.UseSlowTyping = slowTypingCheck.Checked;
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

    private void StartLogin()
    {
        if (busy || captureTimer.Enabled || accountsReadOnly) return;
        footer.Text = SafetyHelp;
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
        if (window == IntPtr.Zero)
        {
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
                    SetStatus(String.Format("登录操作已发送，用时 {0:F2} 秒。请在 PSS 中确认登录结果。",
                        timing.TotalMs / 1000.0), Color.DarkGreen);
                    footer.Text = String.Format("窗口激活 {0} ms  ·  界面定位 {1} ms  ·  输入与提交 {2} ms",
                        timing.ActivationMs, timing.NavigationMs, timing.InputMs);
                }));
            }
            catch (OperationCanceledException)
            {
                BeginInvoke((Action)(delegate
                {
                    SetBusy(false);
                    SetStatus("已按 Esc 中止自动操作。", Color.DarkOrange);
                }));
            }
            catch (Exception ex)
            {
                BeginInvoke((Action)(delegate
                {
                    SetBusy(false);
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
        bool canEdit = !value && !accountsReadOnly;
        accountList.Enabled = canEdit;
        nameText.Enabled = canEdit;
        usernameText.Enabled = canEdit;
        passwordText.Enabled = canEdit;
        titleText.Enabled = !value;
        showPasswordCheck.Enabled = canEdit;
        startPage.Enabled = !value;
        useVisionCheck.Enabled = !value;
        slowTypingCheck.Enabled = !value;
        newButton.Enabled = canEdit;
        saveButton.Enabled = canEdit;
        deleteButton.Enabled = canEdit;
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
        try
        {
            SaveConfigFromInterface();
        }
        catch
        {
        }
    }
}

