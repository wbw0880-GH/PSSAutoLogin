using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

internal sealed partial class MainForm
{
    private readonly Button toolsButton = new Button();
    private static readonly string[] TemplateKeys = { "hammer", "login_as", "account", "invalid", "network", "success" };
    private static readonly string[] TemplateLabels = { "锤子", "登录为", "空账号框", "账号或密码错误", "网络异常", "登录成功提示" };

    private void DiagnoseVision()
    {
        IntPtr game = GameAutomation.FindGameWindow(titleText.Text.Trim());
        if (game == IntPtr.Zero) throw new InvalidOperationException("未找到 PSS 主窗口。");
        Win32InputDriver driver = new Win32InputDriver(game, false);
        StringBuilder lines = new StringBuilder();
        try
        {
            driver.Activate(true);
            System.Threading.Thread.Sleep(180);
            Rectangle area = GameVision.VisibleBounds(game);
            lines.AppendFormat("客户区 {0} × {1}，坐标相对客户区左上角。\n\n", area.Width, area.Height);
            using (GameVision vision = new GameVision())
            {
                for (int i = 0; i < TemplateKeys.Length; i++)
                {
                    string key = TemplateKeys[i];
                    bool local = File.Exists(Path.Combine(GameVision.LocalTemplates, key + ".png"));
                    if (!local && i >= 3) continue;
                    driver.CheckReady();
                    Stopwatch sw = Stopwatch.StartNew();
                    double threshold = i >= 3 ? Math.Max(.94, config.MatchThreshold) : config.MatchThreshold;
                    VisionMatch match = vision.FindMatch(game, key, threshold);
                    string point = match.Point == null ? "无位置" : String.Format("({0:F0}, {1:F0})",
                        match.Point.X * area.Width, match.Point.Y * area.Height);
                    lines.AppendFormat("{0}（{1}）  {2:P1}  {3}  {4} ms  {5}\n", TemplateLabels[i],
                        local ? "本地" : "内置", match.Score, point, sw.ElapsedMilliseconds,
                        match.Found ? "匹配" : "低于阈值 " + threshold.ToString("P0"));
                }
            }
        }
        finally { Activate(); }
        MessageBox.Show(this, lines.ToString(), "识别诊断 · 当前画面", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void OpenVisionTools()
    {
        if (busy || captureTimer.Enabled) return;
        showPasswordCheck.Checked = false;
        using (Form dialog = new Form { Text = "识别工具", Icon = this.Icon, Font = Font, BackColor = Color.White,
            ClientSize = new Size(500, 268), StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false })
        {
            ComboBox list = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "模板类型" };
            list.Items.AddRange(TemplateLabels);
            Button diagnose = new Button { Text = "诊断当前游戏画面" };
            Button change = new Button { Text = "导入 PNG" };
            Button reset = new Button { Text = "移除自定义" };
            Label description = MakeLabel("诊断会切到游戏，只读取当前可见画面，不点击或保存截图。");
            Label state = MakeLabel("");
            Label help = MakeLabel("请用约 1920 像素宽的游戏画面，裁剪单个图标、完整空账号框或独有的结果提示。请勿包含账号、密码或其他个人信息。自定义图片保存在本机，替代同名内置模板。");
            foreach (Button b in new[] { diagnose, change, reset }) StyleSecondaryButton(b);
            dialog.Controls.AddRange(new Control[] { description, diagnose, list, state, help, change, reset });
            foreach (Control c in dialog.Controls) c.Dock = DockStyle.None;
            description.SetBounds(18, 10, 464, 32);
            diagnose.SetBounds(18, 46, 464, 34);
            list.SetBounds(18, 100, 218, 28);
            state.SetBounds(246, 98, 235, 28);
            help.SetBounds(18, 132, 464, 76);
            change.SetBounds(18, 214, 222, 34);
            reset.SetBounds(252, 214, 230, 34);
            Action refresh = delegate
            {
                bool custom = File.Exists(Path.Combine(GameVision.LocalTemplates, TemplateKeys[list.SelectedIndex] + ".png"));
                state.Text = custom ? "使用本地模板" : list.SelectedIndex < 3 ? "使用内置模板" : "未配置此提示";
                reset.Enabled = custom;
            };
            list.SelectedIndexChanged += delegate { refresh(); };
            list.SelectedIndex = 0;
            diagnose.Click += delegate { dialog.DialogResult = DialogResult.OK; };
            change.Click += delegate
            {
                try { ImportTemplate(dialog, list.SelectedIndex); refresh(); }
                catch (Exception) { MessageBox.Show(dialog, "无法导入。请使用细节清晰、已裁剪的 PNG，尺寸 16 × 10 至 960 × 400。"); }
            };
            reset.Click += delegate
            {
                if (MessageBox.Show(dialog, "确认移除所选本地模板？内置模板不受影响。", "移除自定义",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                try { File.Delete(Path.Combine(GameVision.LocalTemplates, TemplateKeys[list.SelectedIndex] + ".png")); refresh(); }
                catch { MessageBox.Show(dialog, "无法移除本地模板，请检查文件权限。"); }
            };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
        }
        SetBusy(true);
        try { DiagnoseVision(); }
        catch (OperationCanceledException) { SetStatus("已取消诊断。", Color.DimGray); }
        catch (Exception ex) { SetStatus("诊断停止：" + ex.Message, Color.DarkRed); }
        finally { SetBusy(false); }
    }

    private static void ImportTemplate(Form owner, int index)
    {
        using (OpenFileDialog file = new OpenFileDialog { Filter = "PNG 图片|*.png", RestoreDirectory = true })
        {
            if (file.ShowDialog(owner) != DialogResult.OK) return;
            if (new FileInfo(file.FileName).Length > 4194304) throw new InvalidDataException();
            byte[] data = File.ReadAllBytes(file.FileName);
            if (data.Length < 24 || data[0] != 137 || data[1] != 80 || data[2] != 78 || data[3] != 71 ||
                data[16] + data[17] + data[20] + data[21] != 0 || data[18] * 256 + data[19] > 960 ||
                data[22] * 256 + data[23] > 400) throw new InvalidDataException();
            using (OpenCvSharp.Mat image = OpenCvSharp.Cv2.ImRead(file.FileName, OpenCvSharp.ImreadModes.Color))
            {
                GameVision.ValidateTemplate(image);
                if (MessageBox.Show(owner, "确认将这张不含个人信息的图片设为“" + TemplateLabels[index] +
                    "”模板？将覆盖已有的同类本地模板。", "确认导入", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                Directory.CreateDirectory(GameVision.LocalTemplates);
                string path = Path.Combine(GameVision.LocalTemplates, TemplateKeys[index] + ".png");
                Storage.WriteAtomic(path, image.ToBytes(".png"), File.Exists(path));
            }
        }
    }
}
