using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

internal sealed partial class MainForm
{
    private readonly Button exportButton = new Button();
    private readonly Button importButton = new Button();
    private readonly Button quickButton = new Button();

    private void BuildManagementPage()
    {
        TabPage page = new TabPage("应用与迁移") { BackColor = Color.White, Padding = new Padding(14) };
        tabs.Controls.Add(page);
        TableLayoutPanel table = CreateTable(2, 7);
        page.Controls.Add(table);
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        foreach (int height in new[] { 32, 48, 46, 40, 60, 46 })
            table.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        Label heading = MakeLabel("启动与更新");
        Label transfer = MakeLabel("跨电脑迁移");
        foreach (Label title in new[] { heading, transfer })
        {
            title.Font = new Font(Font.FontFamily, 11, FontStyle.Bold);
            title.ForeColor = Color.FromArgb(16, 36, 64);
        }
        table.Controls.Add(heading, 0, 0);
        table.SetColumnSpan(heading, 2);
        AddLaunchControls(table);
        AddUpdateControls(table);
        table.Controls.Add(transfer, 0, 3);
        table.SetColumnSpan(transfer, 2);
        Label help = MakeLabel("使用独立口令导出全部账号、分组、收藏和备注。导入时只添加新账号，跳过重复项。迁移文件不包含登录设置和本地使用记录。");
        table.Controls.Add(help, 0, 4);
        table.SetColumnSpan(help, 2);
        exportButton.Text = "加密导出";
        importButton.Text = "导入迁移文件";
        foreach (Button b in new[] { exportButton, importButton })
        {
            StyleSecondaryButton(b);
            b.Dock = DockStyle.Fill;
            b.Margin = new Padding(3, 4, 8, 4);
        }
        table.Controls.Add(exportButton, 0, 5);
        table.Controls.Add(importButton, 1, 5);
        Label retention = MakeLabel("仅在本机回退时，请使用右上角的“备份与恢复”。迁移口令无法找回。");
        table.Controls.Add(retention, 0, 6);
        table.SetColumnSpan(retention, 2);
        exportButton.Click += delegate { TransferAccounts(true); };
        importButton.Click += delegate { TransferAccounts(false); };
    }

    private string AskPhrase(bool export)
    {
        using (Form dialog = new Form { Text = export ? "设置迁移口令" : "输入迁移口令", Icon = this.Icon, Font = Font,
            ClientSize = new Size(448, 240), StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog, BackColor = Color.White, MaximizeBox = false, MinimizeBox = false })
        {
            Label hint = MakeLabel(export ? "请输入 12 至 256 个字符的独立口令，请勿使用游戏密码。口令不会保存，遗失后无法恢复迁移文件。" :
                "输入导出时设置的迁移口令。导入前会显示新增和跳过的账号数量。");
            hint.Dock = DockStyle.None;
            hint.SetBounds(16, 10, 416, 54);
            TextBox first = new TextBox { UseSystemPasswordChar = true, MaxLength = 256, AccessibleName = "迁移口令" };
            TextBox second = new TextBox { UseSystemPasswordChar = true, MaxLength = 256, Visible = export, AccessibleName = "再次输入" };
            first.SetBounds(124, 72, 304, 26);
            second.SetBounds(124, 115, 304, 26);
            Button ok = new Button { Text = "继续", Enabled = false, DialogResult = DialogResult.OK };
            Button cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel };
            ok.SetBounds(326, 188, 102, 34);
            cancel.SetBounds(210, 188, 102, 34);
            StylePrimaryButton(ok);
            StyleSecondaryButton(cancel);
            Label error = new Label { ForeColor = Color.DarkRed };
            error.SetBounds(16, 152, 412, 28);
            EventHandler validate = delegate
            {
                bool valid = first.TextLength >= 12 && !String.IsNullOrWhiteSpace(first.Text);
                ok.Enabled = valid && (!export || first.Text == second.Text);
                ok.BackColor = ok.Enabled ? Color.FromArgb(37, 99, 235) : Color.FromArgb(234, 236, 240);
                error.Text = !valid ? "口令至少需要 12 个字符。" : ok.Enabled ? "" : "两次输入的口令不一致。";
            };
            first.TextChanged += validate;
            second.TextChanged += validate;
            ok.BackColor = Color.FromArgb(234, 236, 240);
            dialog.Controls.AddRange(new Control[] { hint, first, second,
                new Label { Text = "迁移口令", Location = new Point(18, 75) },
                new Label { Text = "再次输入", Location = new Point(18, 118), Visible = export },
                error, cancel, ok });
            dialog.AcceptButton = ok;
            dialog.CancelButton = cancel;
            return dialog.ShowDialog(this) == DialogResult.OK ? first.Text : null;
        }
    }

    private void TransferAccounts(bool export)
    {
        if (busy || captureTimer.Enabled || accountsReadOnly) return;
        if (HasEdits()) { SetStatus("请先保存或撤销编辑，再迁移账号。", Color.DarkOrange); return; }
        if (export && accounts.Count == 0) { SetStatus("没有可导出的账号。", Color.DimGray); return; }
        showPasswordCheck.Checked = false;
        using (FileDialog file = export ? (FileDialog)new SaveFileDialog
            { FileName = "PSS-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".pssx" } : new OpenFileDialog())
        {
            file.Filter = "加密迁移文件 (*.pssx)|*.pssx";
            file.DefaultExt = "pssx";
            file.RestoreDirectory = true;
            if (file.ShowDialog(this) != DialogResult.OK) return;
            if (!String.Equals(Path.GetExtension(file.FileName), ".pssx", StringComparison.OrdinalIgnoreCase) ||
                (export && File.Exists(file.FileName)))
            {
                SetStatus("请选择 .pssx 文件。导出时请使用新文件名。", Color.DarkOrange);
                return;
            }
            string phrase = AskPhrase(export);
            if (phrase == null) return;
            UseWaitCursor = true;
            try
            {
                if (export)
                {
                    if (accounts.Exists(delegate(Account item) { return item.Password == phrase; }))
                    {
                        SetStatus("迁移口令请与游戏密码分开设置。", Color.DarkOrange);
                        return;
                    }
                    byte[] data = AccountTransfer.Export(accounts, phrase);
                    Storage.WriteAtomic(file.FileName, data, false);
                    SetStatus("已加密导出 " + accounts.Count + " 个账号。请将迁移文件和口令分开保管。", Color.DarkGreen);
                    return;
                }
                if (new FileInfo(file.FileName).Length > 16777216) throw new InvalidDataException();
                List<Account> incoming = AccountTransfer.Import(File.ReadAllBytes(file.FileName), phrase);
                List<Account> merged = AccountTransfer.Merge(accounts, incoming);
                int count = merged.Count - accounts.Count;
                if (count == 0) { SetStatus("所有账号均已存在，未修改账号库。", Color.DimGray); return; }
                UseWaitCursor = false;
                if (MessageBox.Show(this, String.Format("将新增 {0} 个账号，跳过 {1} 个重复项。确认导入吗？",
                    count, incoming.Count - count), "确认迁移", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                if (TrySaveAccounts(merged, merged[accounts.Count].Id))
                    SetStatus("已导入 " + count + " 个账号，原有账号未更改。", Color.DarkGreen);
            }
            catch (Exception)
            {
                SetStatus(export ? "导出失败，请检查可用空间和文件权限。" :
                    "无法导入，请检查迁移口令、文件完整性和权限。", Color.DarkRed);
            }
            finally { UseWaitCursor = false; }
        }
    }
}
