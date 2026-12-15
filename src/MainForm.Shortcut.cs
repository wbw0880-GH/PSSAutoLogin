using System;
using System.Drawing;
using System.Windows.Forms;

internal sealed partial class MainForm
{
    private readonly ComboBox shortcut = new ComboBox();
    private readonly Label shortcutStatus = MakeLabel("未启用");
    private int shortcutId;
    private int activeChoice;
    private bool shortcutReady;

    private string ShortcutHelp
    {
        get { return SafetyHelp + (shortcutId == 0 ? "" : "  ·  " + shortcut.Items[activeChoice] + " 快速切换"); }
    }

    private void InitializeShortcut()
    {
        shortcut.AccessibleName = "快速切换全局快捷键";
        shortcut.DropDownStyle = ComboBoxStyle.DropDownList;
        shortcut.Dock = DockStyle.Fill;
        shortcut.MaxDropDownItems = 10;
        shortcut.Items.Add("关闭");
        foreach (string prefix in new[] { "Ctrl + Alt + ", "Ctrl + Shift + " })
            foreach (char key in "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789")
                shortcut.Items.Add(prefix + key);
        int index = shortcut.Items.IndexOf(config.SwitchShortcut ?? "Ctrl + Alt + P");
        shortcut.SelectedIndex = Math.Max(0, index);
        shortcut.SelectionChangeCommitted += delegate { ApplyShortcut(); };
        Shown += delegate
        {
            shortcutReady = true;
            ApplyShortcut();
        };
    }

    private void ApplyShortcut()
    {
        int requested = shortcut.SelectedIndex;
        if (requested == activeChoice && shortcutId != 0) return;
        int next = 0;
        if (requested > 0)
        {
            string choice = (string)shortcut.Items[requested];
            const uint control = 2, alt = 1, shift = 4, noRepeat = 0x4000;
            uint modifiers = control | noRepeat | (choice.Contains("Alt") ? alt : shift);
            // Keep the old binding until Windows accepts the replacement.
            next = shortcutId == 1 ? 2 : 1;
            if (!NativeMethods.RegisterHotKey(Handle, next, modifiers, choice[choice.Length - 1]))
            {
                if (shortcutId != 0) shortcut.SelectedIndex = activeChoice;
                else
                {
                    shortcutStatus.Text = "不可用";
                    shortcutStatus.ForeColor = Color.DarkRed;
                }
                SetStatus(choice + " 注册失败，可能已被占用。请在登录设置中换一个热键。", Color.DarkOrange);
                return;
            }
        }
        ReleaseShortcut();
        activeChoice = requested;
        shortcutId = next;
        shortcutStatus.Text = next == 0 ? "已关闭" : "已启用";
        shortcutStatus.ForeColor = next == 0 ? Color.DimGray : Color.DarkGreen;
        string key = (string)shortcut.SelectedItem;
        trayMenu.Items[0].Text = "快速切换账号" + (next == 0 ? "" : "    " + key);
        tray.Text = "PSS 自动登录器" + (next == 0 ? "" : "  ·  " + key + " 快速切换");
        footer.Text = ShortcutHelp;
        if (Visible && shortcut.Focused)
            SetStatus(next == 0 ? "已关闭全局热键，仍可从托盘快速切换。" : "按 " + key + " 打开快速切换窗口。", Color.DimGray);
    }

    private void ReleaseShortcut()
    {
        if (shortcutId != 0) NativeMethods.UnregisterHotKey(Handle, shortcutId);
        shortcutId = 0;
        activeChoice = 0;
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        ReleaseShortcut();
        base.OnHandleDestroyed(e);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (shortcutReady) ApplyShortcut();
    }

    protected override void WndProc(ref Message message)
    {
        const int hotKeyMessage = 0x0312;
        if (message.Msg == hotKeyMessage && shortcutId != 0 && message.WParam == new IntPtr(shortcutId))
        {
            if (!picking && !busy && !captureTimer.Enabled && NativeMethods.IsWindowEnabled(Handle))
                BeginInvoke(new Action(OpenQuickSwitch));
            return;
        }
        base.WndProc(ref message);
    }
}
