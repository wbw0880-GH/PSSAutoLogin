using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

internal sealed partial class MainForm
{
    private readonly ListBox accountList = new ListBox();
    private readonly TextBox nameText = new TextBox();
    private readonly TextBox usernameText = new TextBox();
    private readonly TextBox passwordText = new TextBox();
    private readonly CheckBox showPasswordCheck = new CheckBox();
    private readonly Button newButton = new Button();
    private readonly Button saveButton = new Button();
    private readonly Button deleteButton = new Button();

    private void BindAccountEvents()
    {
        accountList.SelectedIndexChanged += delegate { LoadSelectedAccount(); };
        newButton.Click += delegate { StartNewAccount(); };
        saveButton.Click += delegate { SaveCurrentAccount(); };
        deleteButton.Click += delegate { DeleteSelectedAccount(); };
        showPasswordCheck.CheckedChanged += delegate { passwordText.UseSystemPasswordChar = !showPasswordCheck.Checked; };
    }

    private void BuildAccountPage(TabPage accountPage)
    {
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
}
