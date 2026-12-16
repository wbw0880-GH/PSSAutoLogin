using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

internal sealed partial class MainForm
{
    private readonly CheckBox autoCheck = new CheckBox { Text = "启动时检查 GitHub 新版本", Dock = DockStyle.Fill };
    private readonly Button update = new Button { Text = "检查更新", Dock = DockStyle.Fill };
    private ReleaseUpdate available;
    private bool checking;

    private void AddUpdateControls(TableLayoutPanel table)
    {
        StyleSecondaryButton(update);
        update.Margin = new Padding(3, 4, 8, 4);
        autoCheck.Checked = config.AutoCheck;
        autoCheck.CheckedChanged += delegate { config.AutoCheck = autoCheck.Checked; };
        table.Controls.Add(autoCheck, 1, 1);
        table.Controls.Add(update, 1, 2);
        update.Click += delegate { CheckRelease(false); };
        Shown += delegate { if (autoCheck.Checked) CheckRelease(true); };
    }

    private void CheckRelease(bool automatic)
    {
        if (checking || busy || captureTimer.Enabled) return;
        ReleaseUpdate release = available;
        string target = null;
        if (release != null)
        {
            using (SaveFileDialog save = new SaveFileDialog { FileName = release.Package().Name,
                RestoreDirectory = true, Filter = "ZIP 压缩包|*.zip", DefaultExt = "zip" })
            {
                if (save.ShowDialog(this) != DialogResult.OK) return;
                target = save.FileName;
                if (File.Exists(target) || !String.Equals(Path.GetExtension(target), ".zip", StringComparison.OrdinalIgnoreCase))
                {
                    SetStatus("请使用新的 ZIP 文件名，保留原有文件。", Color.DarkOrange);
                    return;
                }
            }
        }
        checking = true;
        update.Enabled = false;
        update.Text = release == null ? "正在检查…" : "正在下载并校验…";
        string version = Application.ProductVersion;
        ThreadPool.QueueUserWorkItem(delegate
        {
            bool failed = false;
            ReleaseUpdate found = null;
            try
            {
                if (release == null)
                {
                    ReleaseUpdate candidate = ReleaseUpdate.Latest();
                    if (candidate.NewerThan(version)) found = candidate;
                }
                else release.Download(target);
            }
            catch { failed = true; }
            try
            {
                BeginInvoke((Action)delegate
                {
                    checking = false;
                    available = found ?? release;
                    update.Enabled = !busy;
                    update.Text = available == null ? "检查更新" : "下载 " + available.Tag + " 并校验";
                    if (busy || accountsReadOnly || captureTimer.Enabled) return;
                    if (failed)
                    {
                        if (!automatic) SetStatus(release == null ? "无法检查正式版，请检查网络后重试。" :
                            "下载或校验失败，未安装更新。请检查网络和文件权限。", Color.DarkOrange);
                        else update.Text = "检查失败，点击重试";
                    }
                    else if (found != null)
                        SetStatus("发现新版本 " + found.Tag + "，可在“应用与迁移”页下载。", Color.DarkGreen);
                    else if (release != null)
                        SetStatus("ZIP 已下载并通过 SHA-256 校验。退出后请完整解压到新目录。", Color.DarkGreen);
                    else if (!automatic) SetStatus("GitHub 暂无更新的正式版。", Color.DimGray);
                });
            }
            catch (InvalidOperationException) { } // The window closed during the check.
        });
    }
}
