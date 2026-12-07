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
    private readonly List<Account> accounts;
    private readonly ConfigData config;
    private readonly ListBox accountList = new ListBox();
    private readonly TextBox nameText = new TextBox();
    private readonly TextBox usernameText = new TextBox();
    private readonly TextBox passwordText = new TextBox();
    private readonly CheckBox showPasswordCheck = new CheckBox();
    private readonly CheckBox skipOpeningCheck = new CheckBox();
    private readonly CheckBox useVisionCheck = new CheckBox();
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
        ClientSize = new Size(790, 690);
        MinimumSize = new Size(760, 720);
        StartPosition = FormStartPosition.CenterScreen;

        try
        {
            accounts = Storage.LoadAccounts();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "账号文件读取失败。请先备份 %LOCALAPPDATA%\\PSSAutoLogin 后再处理。\n\n" + ex.Message,
                "读取失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            accounts = new List<Account>();
        }
        config = Storage.LoadConfig();
        BuildInterface();
        BindEvents();
        RefreshAccountList(null);
        LoadConfigIntoInterface();
    }

    private void BuildInterface()
    {
        TableLayoutPanel root = CreateTable(1, 6);
        root.Padding = new Padding(12);
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 230));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 220));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        Controls.Add(root);

        Label heading = new Label
        {
            Text = "选择已保存的账号，一键操作 PSS 登录窗口",
            Dock = DockStyle.Fill,
            Font = new Font(Font.FontFamily, 12F, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };
        root.Controls.Add(heading, 0, 0);

        GroupBox accountGroup = new GroupBox { Text = "账号管理", Dock = DockStyle.Fill };
        TableLayoutPanel accountLayout = CreateTable(2, 1);
        accountLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220));
        accountLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        accountGroup.Controls.Add(accountLayout);
        root.Controls.Add(accountGroup, 0, 1);

        accountList.Dock = DockStyle.Fill;
        accountList.Margin = new Padding(9);
        accountLayout.Controls.Add(accountList, 0, 0);

        TableLayoutPanel editor = CreateTable(4, 5);
        editor.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 72));
        editor.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        editor.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 82));
        editor.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 82));
        for (int i = 0; i < 4; i++) editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 39));
        editor.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        accountLayout.Controls.Add(editor, 1, 0);

        nameText.Dock = DockStyle.Fill;
        usernameText.Dock = DockStyle.Fill;
        passwordText.Dock = DockStyle.Fill;
        passwordText.UseSystemPasswordChar = true;
        showPasswordCheck.Text = "显示密码";
        showPasswordCheck.AutoSize = true;
        showPasswordCheck.Anchor = AnchorStyles.Left;
        editor.Controls.Add(MakeLabel("显示名称"), 0, 0);
        editor.Controls.Add(nameText, 1, 0);
        editor.SetColumnSpan(nameText, 3);
        editor.Controls.Add(MakeLabel("游戏账号"), 0, 1);
        editor.Controls.Add(usernameText, 1, 1);
        editor.SetColumnSpan(usernameText, 3);
        editor.Controls.Add(MakeLabel("游戏密码"), 0, 2);
        editor.Controls.Add(passwordText, 1, 2);
        editor.Controls.Add(showPasswordCheck, 2, 2);
        editor.SetColumnSpan(showPasswordCheck, 2);

        newButton.Text = "新建账号";
        saveButton.Text = "保存账号";
        deleteButton.Text = "删除账号";
        FlowLayoutPanel accountButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false
        };
        foreach (Button button in new[] { newButton, saveButton, deleteButton })
        {
            button.AutoSize = true;
            button.Margin = new Padding(3, 5, 3, 3);
            accountButtons.Controls.Add(button);
        }
        editor.Controls.Add(accountButtons, 1, 3);
        editor.SetColumnSpan(accountButtons, 3);

        GroupBox configGroup = new GroupBox { Text = "游戏窗口与位置校准", Dock = DockStyle.Fill };
        TableLayoutPanel configLayout = CreateTable(3, 6);
        configLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 122));
        configLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        configLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 126));
        for (int i = 0; i < 5; i++) configLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 35));
        configLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        configGroup.Controls.Add(configLayout);
        root.Controls.Add(configGroup, 0, 2);

        titleText.Dock = DockStyle.Fill;
        detectButton.Text = "测试查找窗口";
        detectButton.Dock = DockStyle.Fill;
        configLayout.Controls.Add(MakeLabel("窗口标题包含"), 0, 0);
        configLayout.Controls.Add(titleText, 1, 0);
        configLayout.Controls.Add(detectButton, 2, 0);
        AddPointRow(configLayout, 1, "主界面锤子图标", settingsPointText, "settings");
        AddPointRow(configLayout, 2, "设置页“登录为”", loginAsPointText, "loginAs");
        AddPointRow(configLayout, 3, "账号输入框", accountPointText, "account");
        TextBox tabHint = new TextBox
        {
            ReadOnly = true,
            Dock = DockStyle.Fill,
            Text = "Tab 切换密码框，输入后按 Enter 登录"
        };
        Label noCalibration = new Label
        {
            Text = "无需校准",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = Color.DimGray
        };
        configLayout.Controls.Add(MakeLabel("密码与登录确认"), 0, 4);
        configLayout.Controls.Add(tabHint, 1, 4);
        configLayout.Controls.Add(noCalibration, 2, 4);
        Label calibrationHelp = new Label
        {
            Text = "点击“捕获位置”后，在 3 秒内将鼠标移到游戏内目标中心；无需点击。",
            Dock = DockStyle.Fill,
            ForeColor = Color.DimGray,
            TextAlign = ContentAlignment.MiddleLeft
        };
        configLayout.Controls.Add(calibrationHelp, 1, 5);
        configLayout.SetColumnSpan(calibrationHelp, 2);

        FlowLayoutPanel actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false
        };
        loginButton.Text = "一键登录";
        loginButton.Font = new Font(Font, FontStyle.Bold);
        loginButton.Size = new Size(160, 38);
        loginButton.Margin = new Padding(3, 8, 3, 3);
        actions.Controls.Add(loginButton);
        skipOpeningCheck.Text = "已打开登录框，跳过前两步";
        skipOpeningCheck.AutoSize = true;
        skipOpeningCheck.Margin = new Padding(16, 15, 3, 3);
        actions.Controls.Add(skipOpeningCheck);
        useVisionCheck.Text = "图像识别（失败时停止）";
        useVisionCheck.AutoSize = true;
        useVisionCheck.Margin = new Padding(16, 15, 3, 3);
        actions.Controls.Add(useVisionCheck);
        root.Controls.Add(actions, 0, 3);

        statusLabel.Text = "默认使用图像识别；也可关闭识别，使用手动校准坐标。";
        statusLabel.Dock = DockStyle.Fill;
        statusLabel.TextAlign = ContentAlignment.MiddleLeft;
        root.Controls.Add(statusLabel, 0, 4);

        Label safetyHelp = new Label
        {
            Text = "默认从 PSS 主界面开始；已在登录框时可勾选“跳过前两步”。操作期间按 Esc 可中止。\n账号和密码使用当前 Windows 用户的 DPAPI 加密，保存在本机 %LOCALAPPDATA%\\PSSAutoLogin。",
            Dock = DockStyle.Fill,
            ForeColor = Color.DimGray
        };
        root.Controls.Add(safetyHelp, 0, 5);
        captureTimer.Interval = 1000;
    }

    private void AddPointRow(TableLayoutPanel table, int row, string label, TextBox output, string target)
    {
        output.ReadOnly = true;
        output.Dock = DockStyle.Fill;
        output.Text = "未校准";
        Button capture = new Button { Text = "捕获位置", Dock = DockStyle.Fill, Tag = target };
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

    private static Label MakeLabel(string text)
    {
        return new Label { Text = text, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
    }

    private void LoadConfigIntoInterface()
    {
        titleText.Text = config.WindowTitle;
        useVisionCheck.Checked = config.UseImageRecognition == true;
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

    private Account SaveCurrentAccount()
    {
        string name = nameText.Text.Trim();
        string username = usernameText.Text.Trim();
        if (name.Length == 0) name = username;
        if (name.Length == 0 || username.Length == 0)
        {
            MessageBox.Show(this, "显示名称和游戏账号不能为空。", "无法保存", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return null;
        }

        Account account = SelectedAccount();
        if (account == null)
        {
            account = new Account { Id = Guid.NewGuid().ToString("N") };
            accounts.Add(account);
        }
        account.Name = name;
        account.Username = username;
        account.Password = passwordText.Text;
        try
        {
            Storage.SaveAccounts(accounts);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "账号保存失败：" + ex.Message, "保存失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return null;
        }
        RefreshAccountList(account.Id);
        SetStatus("账号已加密保存。", Color.DarkGreen);
        return account;
    }

    private void DeleteSelectedAccount()
    {
        Account account = SelectedAccount();
        if (account == null) return;
        DialogResult answer = MessageBox.Show(this, "确定删除“" + account.Name + "”及其本机凭据吗？",
            "确认删除", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (answer != DialogResult.Yes) return;
        accounts.Remove(account);
        try
        {
            Storage.SaveAccounts(accounts);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "账号删除后保存失败：" + ex.Message, "保存失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        RefreshAccountList(null);
        SetStatus("账号已删除。", Color.DimGray);
    }

    private void SaveConfigFromInterface()
    {
        config.WindowTitle = titleText.Text.Trim();
        config.UseImageRecognition = useVisionCheck.Checked;
        Storage.SaveConfig(config);
    }

    private void DetectWindow()
    {
        IntPtr window = GameAutomation.FindGameWindow(titleText.Text.Trim());
        if (window == IntPtr.Zero)
        {
            SetStatus("未找到匹配窗口，请确认 PSS 已打开并检查窗口标题。", Color.DarkRed);
            return;
        }
        string actualTitle = NativeMethods.GetWindowTitle(window);
        SetStatus("已找到窗口：" + actualTitle, Color.DarkGreen);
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
            loginButton.Enabled = true;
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
        if (busy || captureTimer.Enabled) return;
        Account account = SaveCurrentAccount();
        if (account == null) return;
        if (String.IsNullOrEmpty(account.Password))
        {
            MessageBox.Show(this, "游戏密码不能为空。", "无法登录", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        bool openLoginDialog = !skipOpeningCheck.Checked;
        if (!useVisionCheck.Checked && (!config.AccountPoint.IsSet ||
            (openLoginDialog && (!config.SettingsPoint.IsSet || !config.LoginAsPoint.IsSet))))
        {
            string calibrationMessage = openLoginDialog
                ? "请先校准主界面锤子图标、设置页“登录为”和账号输入框的位置。"
                : "请先校准账号输入框的位置。";
            MessageBox.Show(this, calibrationMessage, "尚未校准", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (GameAutomation.FindGameWindow(titleText.Text.Trim()) == IntPtr.Zero)
        {
            SetStatus("未找到 PSS 窗口，请先打开游戏并停留在登录界面。", Color.DarkRed);
            return;
        }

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
                GameAutomation.Run(accountCopy, configCopy, openLoginDialog, delegate(string message)
                {
                    BeginInvoke((Action)(delegate { SetStatus(message, Color.DarkBlue); }));
                });
                BeginInvoke((Action)(delegate
                {
                    SetBusy(false);
                    SetStatus("登录操作已发送，请在 PSS 中确认登录结果。", Color.DarkGreen);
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
        accountList.Enabled = !value;
        nameText.Enabled = !value;
        usernameText.Enabled = !value;
        passwordText.Enabled = !value;
        titleText.Enabled = !value;
        showPasswordCheck.Enabled = !value;
        skipOpeningCheck.Enabled = !value;
        useVisionCheck.Enabled = !value;
        newButton.Enabled = !value;
        saveButton.Enabled = !value;
        deleteButton.Enabled = !value;
        loginButton.Enabled = !value;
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

