using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

internal sealed class QuickSwitchForm : Form
{
    // Keep the picker independent of the editor and exclude credentials and notes.
    private sealed class Row
    {
        public string Id, Name, Group;
        public int Number;
        public int Rank;
        public bool Favorite;

        public override string ToString()
        {
            return (Rank >= 0 ? "最近  " : "") + String.Format("{0:00}   {1}{2}   ·   {3}", Number, Favorite ? "★ " : "",
                Name, Group.Length == 0 ? "未分组" : Group);
        }
    }

    private readonly List<Row> rows = new List<Row>();
    private readonly TextBox search = new TextBox();
    private readonly ListBox choices = new ListBox();
    private readonly CheckBox favorites = new CheckBox();
    private readonly ComboBox page = new ComboBox();
    private readonly Button login = new Button();
    private readonly Label hint = new Label();

    internal string SelectedId
    {
        get { return choices.SelectedItem == null ? null : ((Row)choices.SelectedItem).Id; }
    }

    internal int StartPage { get { return page.SelectedIndex; } }

    private static string DisplayName(Account account)
    {
        // Saving without an alias uses the username as the main list's display name.
        if (!String.Equals(account.Name, account.Username, StringComparison.OrdinalIgnoreCase))
            return account.Name;
        int end = account.Username.IndexOf('@');
        if (end < 0) end = account.Username.Length;
        return end < 4 ? "未命名账号" : account.Username.Substring(0, 1) + "***" + account.Username[end - 1];
    }

    public QuickSwitchForm(List<Account> accounts, string selected, ComboBox startPage, List<string> recent)
    {
        Text = "PSS 快速切换";
        Font = new Font("Microsoft YaHei UI", 9F);
        ClientSize = new Size(422, 354);
        MinimumSize = new Size(420, 340);
        StartPosition = FormStartPosition.CenterScreen;
        MaximizeBox = MinimizeBox = false;
        BackColor = Color.White;
        foreach (Account account in accounts)
            rows.Add(new Row { Id = account.Id, Name = DisplayName(account), Group = account.Details.Group,
                Favorite = account.Details.Favorite, Number = rows.Count + 1, Rank = recent.IndexOf(account.Id) });
        rows.Sort(delegate(Row a, Row b)
        {
            int first = a.Rank < 0 ? recent.Count + a.Number : a.Rank;
            int second = b.Rank < 0 ? recent.Count + b.Number : b.Rank;
            return first.CompareTo(second);
        });

        TableLayoutPanel table = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12),
            ColumnCount = 4, RowCount = 4 };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 62));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 92));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        Controls.Add(table);
        search.AccessibleName = "搜索名称或分组";
        search.Dock = DockStyle.Fill;
        search.TabIndex = 0;
        table.Controls.Add(new Label { Text = "搜索", Anchor = AnchorStyles.Left, AutoSize = true }, 0, 0);
        table.Controls.Add(search, 1, 0);
        table.SetColumnSpan(search, 2);
        favorites.Text = "仅收藏";
        favorites.Anchor = AnchorStyles.Left;
        favorites.AutoSize = true;
        favorites.TabIndex = 1;
        table.Controls.Add(favorites, 3, 0);
        choices.Dock = DockStyle.Fill;
        choices.AccessibleName = "快速选择账号";
        choices.HorizontalScrollbar = true;
        choices.IntegralHeight = false;
        choices.TabIndex = 2;
        table.Controls.Add(choices, 0, 1);
        table.SetColumnSpan(choices, 4);
        hint.Dock = DockStyle.Fill;
        hint.TextAlign = ContentAlignment.MiddleLeft;
        hint.ForeColor = Color.FromArgb(71, 84, 103);
        table.Controls.Add(hint, 0, 2);
        table.SetColumnSpan(hint, 4);
        table.Controls.Add(new Label { Text = "起始页", Anchor = AnchorStyles.Left, AutoSize = true }, 0, 3);
        page.DropDownStyle = ComboBoxStyle.DropDownList;
        page.AccessibleName = "起始页";
        page.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        page.TabIndex = 3;
        foreach (object item in startPage.Items) page.Items.Add(item);
        page.SelectedIndex = startPage.SelectedIndex;
        table.Controls.Add(page, 1, 3);
        Button cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel,
            Dock = DockStyle.Fill, TabIndex = 5 };
        table.Controls.Add(cancel, 2, 3);
        login.Text = "登录";
        login.DialogResult = DialogResult.OK;
        login.Dock = DockStyle.Fill;
        login.FlatStyle = FlatStyle.Flat;
        login.BackColor = Color.FromArgb(37, 99, 235);
        login.ForeColor = Color.White;
        login.TabIndex = 4;
        table.Controls.Add(login, 3, 3);
        AcceptButton = login;
        CancelButton = cancel;
        search.TextChanged += delegate { Filter(SelectedId); };
        favorites.CheckedChanged += delegate { Filter(SelectedId); };
        search.KeyDown += delegate(object sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Up && e.KeyCode != Keys.Down) return;
            e.SuppressKeyPress = true;
            int index = choices.SelectedIndex + (e.KeyCode == Keys.Up ? -1 : 1);
            if (index >= 0 && index < choices.Items.Count) choices.SelectedIndex = index;
        };
        Shown += delegate { Activate(); search.Focus(); };
        Filter(selected);
    }

    private void Filter(string selected)
    {
        string q = search.Text.Trim();
        choices.BeginUpdate();
        try
        {
            choices.Items.Clear();
            foreach (Row row in rows)
            {
                if (favorites.Checked && !row.Favorite) continue;
                if (row.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0 &&
                    row.Group.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0) continue;
                int index = choices.Items.Add(row);
                if (row.Id == selected) choices.SelectedIndex = index;
            }
            if (choices.SelectedIndex < 0 && choices.Items.Count > 0) choices.SelectedIndex = 0;
        }
        finally { choices.EndUpdate(); }
        login.Enabled = SelectedId != null;
        hint.Text = login.Enabled ? "搜索名称或分组  ·  ↑ ↓ 选择  ·  Enter 登录  ·  Esc 取消" :
            "没有匹配的账号，请更改搜索内容或筛选条件。";
    }
}
