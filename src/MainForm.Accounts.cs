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
    private readonly Button revertButton = new Button();
    private readonly ComboBox groupText = new ComboBox();
    private readonly TextBox noteText = new TextBox();
    private readonly CheckBox favoriteCheck = new CheckBox();
    private readonly TableLayoutPanel accountTools = CreateTable(1, 4);
    private readonly TextBox searchText = new TextBox();
    private readonly ComboBox groupFilter = new ComboBox();
    private readonly CheckBox favoritesOnly = new CheckBox();
    private readonly Label accountCount = new Label();
    private Account editingAccount;
    private string lastSearch = String.Empty;
    private int lastGroup;
    private bool lastFavorites;

    private void BindAccountEvents()
    {
        accountList.SelectedIndexChanged += delegate { LoadSelectedAccount(); };
        newButton.Click += delegate { StartNewAccount(); };
        saveButton.Click += delegate { SaveCurrentAccount(); };
        deleteButton.Click += delegate { DeleteSelectedAccount(); };
        revertButton.Click += delegate { DisplayAccount(SelectedAccount()); };
        searchText.TextChanged += FilterChanged;
        favoritesOnly.CheckedChanged += FilterChanged;
        groupFilter.SelectedIndexChanged += FilterChanged;
        showPasswordCheck.CheckedChanged += delegate { passwordText.UseSystemPasswordChar = !showPasswordCheck.Checked; };
    }

    private void BuildAccountPage(TabPage accountPage)
    {
        TableLayoutPanel accountLayout = CreateTable(2, 1);
        accountLayout.BackColor = Color.White;
        accountLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 222));
        accountLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        accountPage.Controls.Add(accountLayout);
        accountTools.Margin = new Padding(0, 0, 14, 0);
        accountTools.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        accountTools.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        accountTools.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        accountTools.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        accountLayout.Controls.Add(accountTools, 0, 0);
        TableLayoutPanel search = CreateTable(2, 1);
        search.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 42));
        search.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        search.Controls.Add(MakeLabel("搜索"), 0, 0);
        searchText.AccessibleName = "搜索名称、分组或备注";
        searchText.Dock = DockStyle.Fill;
        search.Controls.Add(searchText, 1, 0);
        accountTools.Controls.Add(search, 0, 0);
        TableLayoutPanel filters = CreateTable(2, 1);
        filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        filters.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 78));
        groupFilter.DropDownStyle = ComboBoxStyle.DropDownList;
        groupFilter.AccessibleName = "筛选分组";
        groupFilter.Dock = DockStyle.Fill;
        favoritesOnly.Text = "仅收藏";
        favoritesOnly.AutoSize = true;
        favoritesOnly.Anchor = AnchorStyles.Left;
        filters.Controls.Add(groupFilter, 0, 0);
        filters.Controls.Add(favoritesOnly, 1, 0);
        accountTools.Controls.Add(filters, 0, 1);
        accountList.AccessibleName = "账号列表";
        accountList.Dock = DockStyle.Fill;
        accountList.HorizontalScrollbar = true;
        accountList.IntegralHeight = false;
        accountTools.Controls.Add(accountList, 0, 2);
        accountCount.Dock = DockStyle.Fill;
        accountCount.TextAlign = ContentAlignment.MiddleLeft;
        accountCount.ForeColor = Color.FromArgb(71, 84, 103);
        accountTools.Controls.Add(accountCount, 0, 3);

        TableLayoutPanel editor = CreateTable(3, 7);
        editor.BackColor = Color.White;
        editor.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 66));
        editor.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        editor.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 88));
        for (int i = 0; i < 5; i++) editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        editor.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        accountLayout.Controls.Add(editor, 1, 0);

        foreach (Control input in new Control[] { nameText, usernameText, passwordText, groupText, noteText })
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
        groupText.DropDownStyle = ComboBoxStyle.DropDown;
        groupText.AccessibleName = "选择或输入分组，留空表示未分组";
        favoriteCheck.Text = "收藏";
        favoriteCheck.AutoSize = true;
        favoriteCheck.Anchor = AnchorStyles.Left;
        editor.Controls.Add(MakeLabel("分组"), 0, 3);
        editor.Controls.Add(groupText, 1, 3);
        editor.Controls.Add(favoriteCheck, 2, 3);
        editor.Controls.Add(MakeLabel("备注"), 0, 4);
        editor.Controls.Add(noteText, 1, 4);
        editor.SetColumnSpan(noteText, 2);

        newButton.Text = "新建";
        saveButton.Text = "保存";
        deleteButton.Text = "删除";
        revertButton.Text = "撤销";
        FlowLayoutPanel accountButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false
        };
        foreach (Button button in new[] { newButton, saveButton, revertButton, deleteButton })
        {
            StyleSecondaryButton(button);
            button.Size = new Size(64, 30);
            button.Margin = new Padding(0, 6, 6, 0);
            accountButtons.Controls.Add(button);
        }
        editor.Controls.Add(accountButtons, 0, 5);
        editor.SetColumnSpan(accountButtons, 3);
        Label localOnly = new Label
        {
            Text = accountsReadOnly
                ? "账号库只读。请用原 Windows 用户检查 %LOCALAPPDATA%\\PSSAutoLogin 下的 accounts.dat 和 accounts.dat.bak，恢复后重启。"
                : "分组可直接输入，留空表示未分组。搜索支持名称、分组和备注。账号资料在本机加密保存。",
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(102, 112, 133),
            TextAlign = ContentAlignment.MiddleLeft
        };
        editor.Controls.Add(localOnly, 0, 6);
        editor.SetColumnSpan(localOnly, 3);
    }

    private string CurrentGroup()
    {
        if (groupFilter.SelectedIndex < 1) return null;
        return groupFilter.SelectedIndex == 1 ? String.Empty : (string)groupText.Items[groupFilter.SelectedIndex - 2];
    }

    private void RebuildGroups()
    {
        string previous = CurrentGroup();
        SortedSet<string> groups = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (Account account in accounts)
            if (account.Details.Group.Length != 0) groups.Add(account.Details.Group);

        groupText.Items.Clear();
        groupFilter.Items.Clear();
        groupFilter.Items.AddRange(new object[] { "全部分组", "未分组" });
        groupFilter.SelectedIndex = previous == String.Empty ? 1 : 0;
        foreach (string group in groups)
        {
            groupText.Items.Add(group);
            int index = groupFilter.Items.Add("分组 · " + group);
            if (String.Equals(previous, group, StringComparison.OrdinalIgnoreCase))
                groupFilter.SelectedIndex = index;
        }
    }

    private bool MatchesFilter(Account account)
    {
        string group = CurrentGroup();
        if (group != null && !String.Equals(group, account.Details.Group, StringComparison.OrdinalIgnoreCase))
            return false;
        if (favoritesOnly.Checked && !account.Details.Favorite) return false;
        string q = searchText.Text.Trim();
        return q.Length == 0 || account.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
            || account.Details.Group.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
            || account.Details.Note.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private void FilterChanged(object sender, EventArgs e)
    {
        if (loading) return;
        if (HasEdits() && (editingAccount == null || !MatchesFilter(editingAccount)))
        {
            loading = true;
            searchText.Text = lastSearch;
            groupFilter.SelectedIndex = lastGroup;
            favoritesOnly.Checked = lastFavorites;
            loading = false;
            SetStatus("筛选会隐藏正在编辑的账号，请先保存或撤销修改。", Color.DarkOrange);
            return;
        }
        RefreshAccountList(editingAccount == null ? null : editingAccount.Id, true);
    }

    private void RefreshAccountList(string selectId, bool filtering = false)
    {
        loading = true;
        accountList.BeginUpdate();
        try
        {
            if (!filtering)
            {
                RebuildGroups();
                // A newly saved account may no longer belong to the current view.
                Account saved = accounts.Find(delegate(Account a) { return a.Id == selectId; });
                if (saved != null && !MatchesFilter(saved))
                {
                    searchText.Clear();
                    groupFilter.SelectedIndex = 0;
                    favoritesOnly.Checked = false;
                }
            }
            lastSearch = searchText.Text;
            lastGroup = groupFilter.SelectedIndex;
            lastFavorites = favoritesOnly.Checked;
            accountList.Items.Clear();
            int selectedIndex = -1;
            foreach (Account account in accounts)
            {
                if (!MatchesFilter(account)) continue;
                int index = accountList.Items.Add(account);
                if (account.Id == selectId) selectedIndex = index;
            }
            if (selectedIndex < 0 && accountList.Items.Count != 0) selectedIndex = 0;
            accountList.SelectedIndex = selectedIndex;
            accountCount.Text = String.Format("{0} / {1} 个账号", accountList.Items.Count, accounts.Count);
        }
        finally
        {
            accountList.EndUpdate();
            loading = false;
        }
        if (!filtering || SelectedAccount() != editingAccount) DisplayAccount(SelectedAccount());
        if (filtering && accountList.Items.Count == 0)
            SetStatus("没有匹配的账号，请更改搜索内容或筛选条件。", Color.DimGray);
    }

    private Account SelectedAccount()
    {
        return accountList.SelectedItem as Account;
    }

    private bool HasEdits()
    {
        if (editingAccount == null)
            return nameText.TextLength + usernameText.TextLength + passwordText.TextLength +
                groupText.Text.Length + noteText.TextLength > 0 || favoriteCheck.Checked;
        return !editingAccount.HasSameContent(ReadEditor());
    }

    private bool CanDiscardEdits()
    {
        return !HasEdits() || MessageBox.Show(this, "当前修改尚未保存，确定放弃吗？",
            "放弃修改", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2) == DialogResult.Yes;
    }

    private void LoadSelectedAccount()
    {
        if (loading || editingAccount == SelectedAccount()) return;
        if (!CanDiscardEdits())
        {
            loading = true;
            accountList.SelectedItem = editingAccount;
            loading = false;
            return;
        }
        DisplayAccount(SelectedAccount());
    }

    private void DisplayAccount(Account account)
    {
        editingAccount = account;
        showPasswordCheck.Checked = false;
        nameText.Text = account == null ? String.Empty : account.Name;
        usernameText.Text = account == null ? String.Empty : account.Username;
        passwordText.Text = account == null ? String.Empty : account.Password;
        groupText.Text = account == null ? String.Empty : account.Details.Group;
        noteText.Text = account == null ? String.Empty : account.Details.Note;
        favoriteCheck.Checked = account != null && account.Details.Favorite;
        if (account != null) SetStatus("已选择“" + account.Name + "”。", Color.DimGray);
    }

    private void StartNewAccount()
    {
        if (!CanDiscardEdits()) return;
        loading = true;
        accountList.ClearSelected();
        loading = false;
        DisplayAccount(null);
        nameText.Focus();
        SetStatus("输入新账号信息，然后点击“保存”。", Color.DimGray);
    }

    private Account ReadEditor()
    {
        string username = usernameText.Text.Trim();
        string name = nameText.Text.Trim();
        return new Account
        {
            Id = editingAccount == null ? null : editingAccount.Id,
            Name = name.Length == 0 ? username : name,
            Username = username,
            Password = passwordText.Text,
            Details = new AccountDetails
            {
                Group = groupText.Text.Trim(),
                Note = noteText.Text.Trim(),
                Favorite = favoriteCheck.Checked
            }
        };
    }

    private Account SaveCurrentAccount(bool forLogin = false)
    {
        if (accountsReadOnly || editingAccount != SelectedAccount()) return null;
        Account account = ReadEditor();
        if (account.Username.Length == 0)
        {
            MessageBox.Show(this, "游戏账号不能为空。", "无法保存", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return null;
        }
        if (forLogin && editingAccount != null && !editingAccount.HasSameContent(account))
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
        List<Account> updated = new List<Account>(accounts);
        if (editingAccount == null)
        {
            account.Id = Guid.NewGuid().ToString("N");
            updated.Add(account);
        }
        else updated[updated.IndexOf(editingAccount)] = account;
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
