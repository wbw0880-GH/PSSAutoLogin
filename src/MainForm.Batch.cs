using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

internal sealed partial class MainForm
{
    private Button batchButton;

    internal static List<Account> ApplyBatch(List<Account> source, HashSet<string> selected, int action, string group)
    {
        if (action < 0 || action > 3 || selected.Count == 0) throw new InvalidOperationException();
        List<Account> result = new List<Account>();
        int found = 0;
        foreach (Account item in source)
        {
            if (!selected.Contains(item.Id)) { result.Add(item); continue; }
            found++;
            if (action == 3) continue;
            result.Add(new Account { Id = item.Id, Name = item.Name, Username = item.Username, Password = item.Password,
                Details = new AccountDetails { Note = item.Details.Note,
                    Group = action == 0 ? group.Trim() : item.Details.Group,
                    Favorite = action == 0 ? item.Details.Favorite : action == 1 } });
        }
        if (found != selected.Count) throw new InvalidOperationException();
        return result;
    }

    private void ManageSelection(Storage.BackupInfo backup)
    {
        if (busy || accountsReadOnly || captureTimer.Enabled || dragging) return;
        if (HasEdits()) { SetStatus("请先保存或撤销当前修改。", Color.DarkOrange); return; }
        showPasswordCheck.Checked = false;
        bool restore = backup != null;
        List<Account> options = new List<Account>();
        if (restore)
        {
            try { options = Storage.PreviewAccounts(backup); }
            catch { SetStatus("备份已变化或无法读取，请重新打开备份。", Color.DarkRed); return; }
        }
        else foreach (Account item in accountList.Items) options.Add(item);
        if (options.Count == 0) { SetStatus("当前筛选下没有账号。", Color.DimGray); return; }
        using (Form dialog = new Form { Text = restore ? "选择性恢复" : "批量管理", Icon = this.Icon, Font = Font, BackColor = Color.White,
            StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false, MinimizeBox = false, ClientSize = new Size(468, 403) })
        {
            CheckBox all = new CheckBox { Text = restore ? "全选这份备份中的账号" : "全选当前筛选结果", AutoSize = true };
            CheckedListBox list = new CheckedListBox { CheckOnClick = true, IntegralHeight = false,
                HorizontalScrollbar = true, AccessibleName = "勾选需要操作的账号" };
            foreach (Account item in options)
            {
                bool replace = restore && accounts.Exists(delegate(Account a) { return a.Id == item.Id; });
                list.Items.Add((list.Items.Count + 1) + "   " + (restore ? (replace ? "[替换] " : "[新增] ") : "")
                    + item.ToString() + "   ·   " + (item.Details.Group.Length == 0 ? "未分组" : item.Details.Group));
            }
            ComboBox op = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Visible = !restore };
            op.Items.AddRange(new object[] { "修改分组", "加入收藏", "取消收藏", "删除账号" });
            ComboBox group = new ComboBox { Visible = !restore, AccessibleName = "输入目标分组" };
            foreach (object name in groupText.Items) group.Items.Add(name);
            Label note = MakeLabel(restore ? "仅恢复勾选项。相同记录会被替换，其他账号保留。" :
                "可选择已有分组或输入新分组，留空表示移至未分组。");
            Button apply = new Button { Text = restore ? "恢复所选" : "应用", Enabled = false };
            Button cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel };
            StylePrimaryButton(apply);
            StyleSecondaryButton(cancel);
            dialog.Controls.AddRange(new Control[] { all, list, op, group, note, apply, cancel });
            all.Location = new Point(16, 14);
            list.SetBounds(16, 46, 436, restore ? 250 : 209);
            op.SetBounds(16, 268, 156, 28);
            group.SetBounds(184, 268, 268, 28);
            note.Dock = DockStyle.None;
            note.SetBounds(16, 302, 436, 40);
            cancel.SetBounds(230, 352, 104, 34);
            apply.SetBounds(346, 352, 106, 34);
            dialog.CancelButton = cancel;
            all.CheckedChanged += delegate { for (int i = 0; i < options.Count; i++) list.SetItemChecked(i, all.Checked); };
            list.ItemCheck += delegate(object sender, ItemCheckEventArgs e)
            {
                int count = list.CheckedItems.Count + (e.NewValue == CheckState.Checked ? 1 : -1);
                apply.Enabled = count > 0;
                apply.Text = (restore ? "恢复" : "应用") + " (" + count + ")";
            };
            op.SelectedIndexChanged += delegate
            {
                group.Enabled = op.SelectedIndex == 0;
                note.Text = group.Enabled ? "可选择已有分组或输入新分组，留空表示移至未分组。" :
                    op.SelectedIndex == 3 ? "删除只影响所选账号，手动备份不受影响。" : "只修改所选账号的收藏状态。";
            };
            op.SelectedIndex = 0;
            apply.Click += delegate { dialog.DialogResult = DialogResult.OK; };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            HashSet<string> ids = new HashSet<string>();
            foreach (int i in list.CheckedIndices) ids.Add(options[i].Id);
            if (ids.Count == 0) return;
            string action = restore ? "从" + (backup.Manual ? "手动" : "自动") + "备份恢复所选账号，替换同一记录的全部资料" :
                op.SelectedIndex == 0 ? (group.Text.Trim().Length == 0 ? "移至未分组" : "移至分组“" + group.Text.Trim() + "”") : op.Text;
            if (MessageBox.Show(this, "本次涉及 " + ids.Count + " 个账号。确认" + action + "吗？", "确认操作",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            string id = editingAccount == null ? null : editingAccount.Id;
            if (restore)
            {
                try { accounts = Storage.RestoreSelected(backup, ids); }
                catch (InvalidDataException) { SetStatus("存在重复的游戏账号或备份异常，未恢复。", Color.DarkRed); return; }
                catch { SetStatus("无法恢复，请检查文件状态并重新打开登录器。", Color.DarkRed); return; }
                RefreshAccountList(id);
            }
            else if (!TrySaveAccounts(ApplyBatch(accounts, ids, op.SelectedIndex, group.Text), id)) return;
            SetStatus("已处理 " + ids.Count + " 个账号。", Color.DarkGreen);
        }
    }
}
