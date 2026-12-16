using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

internal sealed partial class MainForm
{
    private enum BackupAction { Create, Delete, RestorePrevious, RestoreManual, SelectPrevious, SelectManual }

    private static Storage.BackupInfo GetBackupInfo(bool manual)
    {
        try { return Storage.InspectBackup(manual); }
        catch (Exception) { return null; }
    }

    private static string DescribeBackup(Storage.BackupInfo info)
    {
        if (info == null) return "无法读取，请检查文件和 Windows 用户";
        if (info.Revision == null) return "暂无备份";
        return String.Format("{0:yyyy-MM-dd HH:mm:ss}  ·  {1} 个账号", info.Modified, info.Count);
    }

    private static Button BackupCommand(Form dialog, string text, BackupAction action, bool enabled)
    {
        Button button = new Button { Text = text, Enabled = enabled, Dock = DockStyle.Fill,
            Margin = new Padding(4, 6, 0, 6) };
        StyleSecondaryButton(button);
        if (!enabled)
        {
            button.BackColor = Color.FromArgb(242, 244, 247);
            button.FlatAppearance.BorderColor = Color.FromArgb(234, 236, 240);
            button.Cursor = Cursors.Default;
        }
        button.Click += delegate
        {
            dialog.Tag = action;
            dialog.DialogResult = DialogResult.OK;
        };
        return button;
    }

    private Form BuildBackupDialog(Storage.BackupInfo previous, Storage.BackupInfo manual)
    {
        Form dialog = new Form
        {
            Text = "备份与恢复", Icon = this.Icon, Font = Font, BackColor = Color.White,
            ClientSize = new Size(520, 330), StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false,
            ShowInTaskbar = false
        };
        TableLayoutPanel table = CreateTable(3, 6);
        table.Padding = new Padding(18, 12, 18, 12);
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 84));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 106));
        foreach (int height in new[] { 40, 44, 44, 44, 90, 44 })
            table.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
        dialog.Controls.Add(table);

        Label summary = MakeLabel(accountsReadOnly
            ? (Storage.CanRestoreAccounts ? "账号主文件缺失，可从下方备份恢复。" : "账号主文件无法读取，已禁止覆盖。")
            : String.Format("当前账号库共 {0} 个账号，备份包含全部分组。", accounts.Count));
        summary.ForeColor = accountsReadOnly ? Color.DarkRed : Color.FromArgb(16, 36, 64);
        table.Controls.Add(summary, 0, 0);
        table.SetColumnSpan(summary, 3);
        table.Controls.Add(MakeLabel("自动备份"), 0, 1);
        table.Controls.Add(MakeLabel(DescribeBackup(previous)), 1, 1);
        table.Controls.Add(BackupCommand(dialog, "恢复上一版", BackupAction.RestorePrevious,
            Storage.CanRestoreAccounts && previous != null && previous.Count > 0), 2, 1);
        table.Controls.Add(MakeLabel("手动备份"), 0, 2);
        table.Controls.Add(MakeLabel(DescribeBackup(manual)), 1, 2);
        table.Controls.Add(BackupCommand(dialog, "恢复手动备份", BackupAction.RestoreManual,
            Storage.CanRestoreAccounts && manual != null && manual.Count > 0), 2, 2);

        bool pinned = manual != null && manual.Revision != null;
        Button create = BackupCommand(dialog, pinned ? "更新手动备份" : "创建手动备份",
            BackupAction.Create, !accountsReadOnly && manual != null && accounts.Count > 0);
        create.Dock = DockStyle.None;
        create.Anchor = AnchorStyles.Left;
        create.Size = new Size(138, 32);
        create.Margin = Padding.Empty;
        if (create.Enabled) StylePrimaryButton(create);
        table.Controls.Add(create, 0, 3);
        table.SetColumnSpan(create, 2);
        table.Controls.Add(BackupCommand(dialog, "删除手动备份", BackupAction.Delete,
            !accountsReadOnly && pinned), 2, 3);

        string help = "自动备份保留上次修改前的账号库。手动备份只保留一份，日常修改不会替换它。\n备份仅供本机当前 Windows 用户恢复，不含登录设置。恢复会替换整个账号库。";
        if (previous != null && previous.Revision != null && previous.Count == 0)
            help += "\n上一版没有账号，不能用它恢复。";
        if (!Storage.CanRestoreAccounts)
            help = "请先确认正在使用原 Windows 用户和兼容的登录器版本。如需从备份恢复，请退出程序，将 %LOCALAPPDATA%\\PSSAutoLogin 下的 accounts.dat 移到安全位置保留，再重新打开登录器。请勿删除原文件。";
        else if (manual == null || previous == null)
            help = "无法读取的备份不可用于恢复。请用原 Windows 用户检查 %LOCALAPPDATA%\\PSSAutoLogin 下的 accounts.dat.manual（手动）或 accounts.dat.bak（自动）。恢复将替换整个账号库。";
        Label note = MakeLabel(help);
        table.Controls.Add(note, 0, 4);
        table.SetColumnSpan(note, 3);
        Button close = new Button { Text = "关闭", DialogResult = DialogResult.Cancel,
            Dock = DockStyle.Fill, Margin = new Padding(4, 6, 0, 6) };
        StyleSecondaryButton(close);
        FlowLayoutPanel select = new FlowLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        Button partialAuto = BackupCommand(dialog, "从自动备份选取", BackupAction.SelectPrevious,
            !accountsReadOnly && previous != null && previous.Count > 0);
        Button partialManual = BackupCommand(dialog, "从手动备份选取", BackupAction.SelectManual,
            !accountsReadOnly && manual != null && manual.Count > 0);
        foreach (Button b in new[] { partialAuto, partialManual })
        {
            b.Dock = DockStyle.None;
            b.Size = new Size(148, 32);
            select.Controls.Add(b);
        }
        table.Controls.Add(select, 0, 5);
        table.SetColumnSpan(select, 2);
        table.Controls.Add(close, 2, 5);
        dialog.CancelButton = close;
        return dialog;
    }

    private void OpenBackups()
    {
        if (busy || loading || dragging || captureTimer.Enabled) return;
        if (HasEdits())
        {
            SetStatus("请先保存或撤销修改，再打开备份与恢复。", Color.DarkOrange);
            return;
        }
        showPasswordCheck.Checked = false;
        Storage.BackupInfo previous = GetBackupInfo(false);
        Storage.BackupInfo manual = GetBackupInfo(true);
        BackupAction action;
        using (Form dialog = BuildBackupDialog(previous, manual))
        {
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            action = (BackupAction)dialog.Tag;
        }
        if (action == BackupAction.SelectPrevious || action == BackupAction.SelectManual)
        {
            ManageSelection(action == BackupAction.SelectPrevious ? previous : manual);
            return;
        }
        Storage.BackupInfo info = action == BackupAction.RestorePrevious ? previous : manual;
        string question;
        if (action == BackupAction.Create)
            question = String.Format("将全部 {0} 个账号保存为本机加密备份。", accounts.Count)
                + (info.Revision == null ? "\n确认创建吗？" : "\n确认覆盖现有手动备份吗？\n" + DescribeBackup(info));
        else if (action == BackupAction.Delete)
            question = "确认永久删除这份手动备份吗？\n" + DescribeBackup(info) + "\n当前账号库和自动备份不受影响。";
        else
            question = "确认从" + (info.Manual ? "手动备份" : "自动备份") + "恢复吗？\n" + DescribeBackup(info)
                + (accountsReadOnly ? "\n将重建缺失的账号主文件。" :
                    String.Format("\n将替换当前全部 {0} 个账号，不会合并。\n若内容有变化，当前账号库将成为新的自动备份。", accounts.Count));
        if (MessageBox.Show(this, question, "确认备份操作", MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;

        List<Account> restored = null;
        try
        {
            if (action == BackupAction.Create) Storage.CreateManualBackup(info);
            else if (action == BackupAction.Delete) Storage.DeleteManualBackup(info);
            else restored = Storage.RestoreAccounts(info);
        }
        catch (InvalidOperationException)
        {
            SetStatus("账号库或备份发生变化，操作已取消。请重启登录器后重试。", Color.DarkRed);
            return;
        }
        catch (Exception)
        {
            SetStatus("备份操作未完成，请检查文件权限、磁盘空间和 Windows 用户。", Color.DarkRed);
            return;
        }
        if (restored == null)
        {
            SetStatus(action == BackupAction.Create ? "已在本机加密备份全部账号。" : "已删除手动备份。", Color.DarkGreen);
            return;
        }
        string selected = editingAccount == null ? null : editingAccount.Id;
        accounts = restored;
        accountsReadOnly = false;
        UpdateAccountHelp();
        loading = true;
        searchText.Clear();
        groupFilter.SelectedIndex = 0;
        favoritesOnly.Checked = false;
        loading = false;
        RefreshAccountList(selected);
        SetBusy(false);
        SetStatus(String.Format("已恢复 {0} 个账号。登录前请确认所选账号。", accounts.Count), Color.DarkGreen);
    }
}
