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
    private readonly Label accountHelp = new Label();
    private readonly Button moveUp = new Button();
    private readonly Button moveDown = new Button();
    private Account dragSource;
    private Account firstClick;
    private Point dragOrigin;
    private bool dragging;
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
        moveUp.Click += delegate { MoveAccount(SelectedAccount(), accountList.SelectedIndex - 1); };
        moveDown.Click += delegate { MoveAccount(SelectedAccount(), accountList.SelectedIndex + 1); };
        accountList.MouseDown += AccountMouseDown;
        accountList.MouseDoubleClick += AccountDoubleClick;
        accountList.MouseMove += AccountMouseMove;
        accountList.MouseUp += delegate { dragSource = null; };
        accountList.DragOver += AccountDragOver;
        accountList.DragDrop += AccountDrop;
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
        accountList.AllowDrop = true;
        accountList.Dock = DockStyle.Fill;
        accountList.HorizontalScrollbar = true;
        accountList.IntegralHeight = false;
        accountTools.Controls.Add(accountList, 0, 2);
        accountCount.Dock = DockStyle.Fill;
        accountCount.TextAlign = ContentAlignment.MiddleLeft;
        accountCount.ForeColor = Color.FromArgb(71, 84, 103);
        TableLayoutPanel order = CreateTable(3, 1);
        order.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        order.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 55));
        order.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 55));
        order.Controls.Add(accountCount, 0, 0);
        moveUp.Text = "上移";
        moveDown.Text = "下移";
        foreach (Button button in new[] { moveUp, moveDown })
        {
            StyleSecondaryButton(button);
            button.Dock = DockStyle.Fill;
        }
        order.Controls.Add(moveUp, 1, 0);
        order.Controls.Add(moveDown, 2, 0);
        accountTools.Controls.Add(order, 0, 3);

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
        Button batch = new Button { Text = "批量" };
        batch.Click += delegate { ManageSelection(null); };
        batch.Enabled = !accountsReadOnly;
        batchButton = batch;
        foreach (Button button in new[] { newButton, saveButton, revertButton, batch, deleteButton })
        {
            StyleSecondaryButton(button);
            button.Size = new Size(55, 30);
            button.Margin = new Padding(0, 6, 6, 0);
            accountButtons.Controls.Add(button);
        }
        editor.Controls.Add(accountButtons, 0, 5);
        editor.SetColumnSpan(accountButtons, 3);
        UpdateAccountHelp();
        accountHelp.Dock = DockStyle.Fill;
        accountHelp.ForeColor = Color.FromArgb(102, 112, 133);
        accountHelp.TextAlign = ContentAlignment.MiddleLeft;
        editor.Controls.Add(accountHelp, 0, 6);
        editor.SetColumnSpan(accountHelp, 3);
    }

    private void UpdateAccountHelp()
    {
        accountHelp.Text = accountsReadOnly
            ? "账号库只读。请使用原 Windows 用户，点击右上角“备份与恢复”查看可用备份和处理方法。"
            : "搜索名称、分组或备注，拖动账号可排序。输入新分组后保存即可创建，留空为未分组。";
    }

    private string CurrentGroup()
    {
        if (groupFilter.SelectedIndex < 1) return null;
        return groupFilter.SelectedIndex == 1 ? String.Empty : (string)groupText.Items[groupFilter.SelectedIndex - 2];
    }

    private void RebuildGroups(string previous)
    {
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

    private void RefreshAccountList(string selectId, bool filtering = false, ViewSelection restored = null)
    {
        loading = true;
        firstClick = null;
        accountList.BeginUpdate();
        try
        {
            if (!filtering)
            {
                RebuildGroups(restored == null ? CurrentGroup() : restored.Group);
                if (restored != null) favoritesOnly.Checked = restored.FavoritesOnly;
                // A newly saved account may no longer belong to the current view.
                Account saved = accounts.Find(delegate(Account a) { return a.Id == selectId; });
                if ((saved != null && !MatchesFilter(saved)) ||
                    (restored != null && !accounts.Exists(MatchesFilter)))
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
            accountCount.Text = String.Format("{0} / {1}", accountList.Items.Count, accounts.Count);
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

    private int AccountAt(Point point)
    {
        int index = accountList.IndexFromPoint(point);
        return index >= 0 && accountList.GetItemRectangle(index).Contains(point) ? index : -1;
    }

    private void AccountMouseDown(object sender, MouseEventArgs e)
    {
        dragSource = null;
        if (e.Clicks > 1) return;
        firstClick = null;
        int index = AccountAt(e.Location);
        if (e.Button != MouseButtons.Left || e.Clicks != 1 || index < 0 || busy || accountsReadOnly) return;
        dragOrigin = e.Location;
        dragSource = (Account)accountList.Items[index];
        firstClick = dragSource;
    }

    private void AccountDoubleClick(object sender, MouseEventArgs e)
    {
        Account clicked = firstClick;
        firstClick = null;
        if (!doubleClickLogin.Checked || e.Button != MouseButtons.Left || clicked == null ||
            busy || captureTimer.Enabled || accountsReadOnly || dragging || loading) return;
        int index = AccountAt(e.Location);
        if (index < 0 || accountList.Items[index] != clicked || editingAccount != clicked ||
            SelectedAccount() != clicked) return;
        StartLogin();
    }

    private void AccountMouseMove(object sender, MouseEventArgs e)
    {
        if (dragSource == null || dragging || e.Button != MouseButtons.Left || busy || captureTimer.Enabled) return;
        Size size = SystemInformation.DragSize;
        Rectangle threshold = new Rectangle(dragOrigin.X - size.Width / 2, dragOrigin.Y - size.Height / 2,
            size.Width, size.Height);
        if (threshold.Contains(e.Location)) return;
        if (HasEdits())
        {
            dragSource = null;
            SetStatus("请先保存或撤销修改，再拖动排序。", Color.DarkOrange);
            return;
        }
        firstClick = null;
        dragging = true;
        try
        {
            // Keep the account and all its fields inside this form, including during OLE drag.
            accountList.DoDragDrop(new DataObject("PSSAutoLogin.Reorder", "move"), DragDropEffects.Move);
        }
        finally
        {
            dragging = false;
            dragSource = null;
        }
    }

    private void AccountDragOver(object sender, DragEventArgs e)
    {
        e.Effect = DragDropEffects.None;
        if (!dragging || dragSource == null) return;
        Point point = accountList.PointToClient(new Point(e.X, e.Y));
        if (AccountAt(point) < 0) return;
        if (point.Y < 8 && accountList.TopIndex > 0) accountList.TopIndex--;
        if (point.Y > accountList.ClientSize.Height - 8 && accountList.TopIndex < accountList.Items.Count - 1)
            accountList.TopIndex++;
        e.Effect = DragDropEffects.Move;
    }

    private void AccountDrop(object sender, DragEventArgs e)
    {
        if (!dragging || dragSource == null) return;
        int target = AccountAt(accountList.PointToClient(new Point(e.X, e.Y)));
        MoveAccount(dragSource, target);
    }

    private void MoveAccount(Account source, int target)
    {
        if (source == null || busy || accountsReadOnly || captureTimer.Enabled) return;
        int from = accountList.Items.IndexOf(source);
        if (from < 0 || from == target || target < 0 || target >= accountList.Items.Count) return;
        if (HasEdits())
        {
            SetStatus("请先保存或撤销修改，再调整排序。", Color.DarkOrange);
            return;
        }

        // Permute only the visible slots. Hidden accounts retain their absolute positions.
        List<Account> visible = new List<Account>();
        foreach (Account item in accountList.Items) visible.Add(item);
        visible.RemoveAt(from);
        visible.Insert(target, source);
        List<Account> updated = new List<Account>(accounts);
        int next = 0;
        for (int i = 0; i < accounts.Count; i++)
            if (MatchesFilter(accounts[i])) updated[i] = visible[next++];
        if (TrySaveAccounts(updated, source.Id))
            SetStatus("账号顺序已保存。", Color.DarkGreen);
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
        if ((editingAccount == null || !String.Equals(editingAccount.Username, account.Username,
            StringComparison.OrdinalIgnoreCase)) && Account.Duplicate(accounts, account))
        {
            MessageBox.Show(this, "此游戏账号已存在，请编辑原记录。", "重复账号", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
        DialogResult answer = MessageBox.Show(this, "确定从列表删除“" + account.Name + "”吗？\n自动备份会保留此账号，直到下次修改账号库。已有手动备份不受影响。",
            "确认删除", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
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
