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

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        NativeMethods.SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainForm());
    }
}

internal sealed class Account
{
    public string Id { get; set; }
    public string Name { get; set; }
    public string Username { get; set; }
    public string Password { get; set; }

    public override string ToString()
    {
        return Name;
    }
}

[DataContract]
internal sealed class AccountRecord
{
    [DataMember] public string Id { get; set; }
    [DataMember] public string Name { get; set; }
    [DataMember] public string UsernameCipher { get; set; }
    [DataMember] public string PasswordCipher { get; set; }
}

[DataContract]
internal sealed class AccountFile
{
    [DataMember] public List<AccountRecord> Accounts { get; set; }
}

[DataContract]
internal sealed class PointSetting
{
    [DataMember] public bool IsSet { get; set; }
    [DataMember] public double X { get; set; }
    [DataMember] public double Y { get; set; }

    public PointSetting Clone()
    {
        return new PointSetting { IsSet = IsSet, X = X, Y = Y };
    }
}

[DataContract]
internal sealed class ConfigData
{
    [DataMember] public string WindowTitle { get; set; }
    [DataMember] public PointSetting SettingsPoint { get; set; }
    [DataMember] public PointSetting LoginAsPoint { get; set; }
    [DataMember] public PointSetting AccountPoint { get; set; }

    public ConfigData Clone()
    {
        return new ConfigData
        {
            WindowTitle = WindowTitle,
            SettingsPoint = SettingsPoint.Clone(),
            LoginAsPoint = LoginAsPoint.Clone(),
            AccountPoint = AccountPoint.Clone()
        };
    }
}

internal static class Storage
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("PSSAutoLogin.CurrentUser.v1");
    private static readonly string DataDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PSSAutoLogin");
    private static readonly string AccountPath = Path.Combine(DataDirectory, "accounts.dat");
    private static readonly string ConfigPath = Path.Combine(DataDirectory, "settings.json");

    public static List<Account> LoadAccounts()
    {
        List<Account> result = new List<Account>();
        if (!File.Exists(AccountPath)) return result;

        AccountFile file = Deserialize<AccountFile>(AccountPath);
        if (file == null || file.Accounts == null) return result;
        foreach (AccountRecord record in file.Accounts)
        {
            result.Add(new Account
            {
                Id = record.Id,
                Name = record.Name,
                Username = Unprotect(record.UsernameCipher),
                Password = Unprotect(record.PasswordCipher)
            });
        }
        return result;
    }

    public static void SaveAccounts(List<Account> accounts)
    {
        Directory.CreateDirectory(DataDirectory);
        AccountFile file = new AccountFile { Accounts = new List<AccountRecord>() };
        foreach (Account account in accounts)
        {
            file.Accounts.Add(new AccountRecord
            {
                Id = account.Id,
                Name = account.Name,
                UsernameCipher = Protect(account.Username),
                PasswordCipher = Protect(account.Password)
            });
        }
        Serialize(AccountPath, file);
    }

    public static ConfigData LoadConfig()
    {
        if (File.Exists(ConfigPath))
        {
            try
            {
                ConfigData loaded = Deserialize<ConfigData>(ConfigPath);
                if (loaded != null) return NormalizeConfig(loaded);
            }
            catch
            {
            }
        }
        return NormalizeConfig(new ConfigData());
    }

    public static void SaveConfig(ConfigData config)
    {
        Directory.CreateDirectory(DataDirectory);
        Serialize(ConfigPath, config);
    }

    private static ConfigData NormalizeConfig(ConfigData config)
    {
        if (String.IsNullOrWhiteSpace(config.WindowTitle)) config.WindowTitle = "Pixel Starships";
        if (config.SettingsPoint == null) config.SettingsPoint = new PointSetting();
        if (config.LoginAsPoint == null) config.LoginAsPoint = new PointSetting();
        if (config.AccountPoint == null) config.AccountPoint = new PointSetting();
        return config;
    }

    private static string Protect(string value)
    {
        byte[] clear = Encoding.UTF8.GetBytes(value ?? String.Empty);
        byte[] encrypted = ProtectedData.Protect(clear, Entropy, DataProtectionScope.CurrentUser);
        return Convert.ToBase64String(encrypted);
    }

    private static string Unprotect(string value)
    {
        byte[] encrypted = Convert.FromBase64String(value);
        byte[] clear = ProtectedData.Unprotect(encrypted, Entropy, DataProtectionScope.CurrentUser);
        return Encoding.UTF8.GetString(clear);
    }

    private static void Serialize<T>(string path, T value)
    {
        string temporaryPath = path + ".tmp";
        DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(T));
        using (FileStream stream = File.Create(temporaryPath))
        {
            serializer.WriteObject(stream, value);
        }
        File.Copy(temporaryPath, path, true);
        File.Delete(temporaryPath);
    }

    private static T Deserialize<T>(string path)
    {
        DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(T));
        using (FileStream stream = File.OpenRead(path))
        {
            return (T)serializer.ReadObject(stream);
        }
    }
}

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
        Text = "PSS 自动登录器";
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
        root.Controls.Add(actions, 0, 3);

        statusLabel.Text = "请先添加账号，并校准锤子图标、“登录为”和账号框三个位置。";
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
        if (!config.AccountPoint.IsSet || (openLoginDialog && (!config.SettingsPoint.IsSet || !config.LoginAsPoint.IsSet)))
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

internal static class NativeMethods
{
    internal const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
    internal const uint MOUSEEVENTF_LEFTUP = 0x0004;
    internal const uint KEYEVENTF_KEYUP = 0x0002;
    internal const uint WM_CHAR = 0x0102;

    [StructLayout(LayoutKind.Sequential)]
    internal struct POINT
    {
        internal int X;
        internal int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct RECT
    {
        internal int Left;
        internal int Top;
        internal int Right;
        internal int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct INPUT
    {
        internal uint type;
        internal InputUnion Data;
    }

    [StructLayout(LayoutKind.Explicit)]
    internal struct InputUnion
    {
        [FieldOffset(0)] internal MOUSEINPUT Mouse;
        [FieldOffset(0)] internal KEYBDINPUT Keyboard;
        [FieldOffset(0)] internal HARDWAREINPUT Hardware;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct MOUSEINPUT
    {
        internal int dx;
        internal int dy;
        internal uint mouseData;
        internal uint dwFlags;
        internal uint time;
        internal UIntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct KEYBDINPUT
    {
        internal ushort wVk;
        internal ushort wScan;
        internal uint dwFlags;
        internal uint time;
        internal UIntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct HARDWAREINPUT
    {
        internal uint uMsg;
        internal ushort wParamL;
        internal ushort wParamH;
    }

    internal delegate bool EnumWindowsProc(IntPtr window, IntPtr parameter);

    internal static INPUT KeyboardInput(ushort virtualKey, char character, uint flags)
    {
        INPUT input = new INPUT { type = 1 };
        input.Data.Keyboard = new KEYBDINPUT
        {
            wVk = virtualKey,
            wScan = character,
            dwFlags = flags,
            time = 0,
            dwExtraInfo = UIntPtr.Zero
        };
        return input;
    }

    internal static string GetWindowTitle(IntPtr window)
    {
        StringBuilder title = new StringBuilder(512);
        GetWindowText(window, title, title.Capacity);
        return title.ToString();
    }

    [DllImport("user32.dll")]
    internal static extern bool SetProcessDPIAware();

    [DllImport("user32.dll")]
    internal static extern bool EnumWindows(EnumWindowsProc callback, IntPtr parameter);

    [DllImport("user32.dll")]
    internal static extern bool IsWindowVisible(IntPtr window);

    [DllImport("user32.dll")]
    internal static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [DllImport("kernel32.dll")]
    internal static extern uint GetCurrentProcessId();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr window, StringBuilder text, int maximumCount);

    [DllImport("user32.dll")]
    internal static extern bool IsIconic(IntPtr window);

    [DllImport("user32.dll")]
    internal static extern bool ShowWindowAsync(IntPtr window, int command);

    [DllImport("user32.dll")]
    internal static extern bool BringWindowToTop(IntPtr window);

    [DllImport("user32.dll")]
    internal static extern bool SetForegroundWindow(IntPtr window);

    [DllImport("user32.dll")]
    internal static extern bool GetCursorPos(out POINT point);

    [DllImport("user32.dll")]
    internal static extern bool ScreenToClient(IntPtr window, ref POINT point);

    [DllImport("user32.dll")]
    internal static extern bool ClientToScreen(IntPtr window, ref POINT point);

    [DllImport("user32.dll")]
    internal static extern bool GetClientRect(IntPtr window, out RECT rectangle);

    [DllImport("user32.dll")]
    internal static extern bool SetCursorPos(int x, int y);

    [DllImport("user32.dll")]
    internal static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extraInfo);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern uint SendInput(uint inputCount, INPUT[] inputs, int size);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool PostMessage(IntPtr window, uint message, UIntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    internal static extern short GetAsyncKeyState(int virtualKey);
}
