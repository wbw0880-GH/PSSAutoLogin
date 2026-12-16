using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using OpenCvSharp;

internal sealed class VisionMatch
{
    public bool Found { get; set; }
    public double Score { get; set; }
    public PointSetting Point { get; set; }
}

internal sealed class StartMatch
{
    public LoginStart Page { get; set; }
    public PointSetting Point { get; set; }
    public double Score { get; set; }
}

internal sealed class GameVision : IDisposable
{
    internal static readonly string LocalTemplates = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PSSAutoLogin", "templates");
    internal static readonly string[] ResultNames = { "invalid", "network", "success" };
    private readonly Dictionary<string, Mat> templates = new Dictionary<string, Mat>(StringComparer.OrdinalIgnoreCase);
    private readonly string templateDirectory;
    private bool disposed;

    public GameVision()
    {
        templateDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "templates");
    }

    public StartMatch WaitForStart(IntPtr window, double threshold, int timeoutMs, Action checkReady)
    {
        Stopwatch timer = Stopwatch.StartNew();
        Action checkStep = delegate
        {
            checkReady();
            if (timer.ElapsedMilliseconds >= timeoutMs) throw StartTimeout();
        };
        while (timer.ElapsedMilliseconds < timeoutMs)
        {
            checkStep();
            Rectangle client = VisibleBounds(window);
            using (Bitmap bitmap = CaptureBitmap(client))
            using (Mat frame = new Mat())
            {
                ConvertToGray(bitmap, frame);
                // A dialog may leave the settings button and hammer visible behind it.
                // Check higher-priority targets across the same frame before clicking anything.
                StartMatch start = MatchStart(frame, client, "account", LoginStart.Dialog, checkStep)
                    ?? MatchStart(frame, client, "login_as", LoginStart.Settings, checkStep)
                    ?? MatchStart(frame, client, "hammer", LoginStart.Main, checkStep);
                checkStep();
                // A stricter user threshold must not turn a likely dialog into a background click.
                if (start != null && start.Score >= threshold) return start;
            }
            long remaining = timeoutMs - timer.ElapsedMilliseconds;
            if (remaining > 0) Thread.Sleep((int)Math.Min(100, remaining));
        }
        throw StartTimeout();
    }

    private static Exception StartTimeout()
    {
        return new InvalidOperationException("无法判断当前页面，已停止。请确认游戏可见，或手动选择起始页。");
    }

    private StartMatch MatchStart(Mat frame, Rectangle client, string name, LoginStart page, Action checkStep)
    {
        Rectangle area = new Rectangle(0, 0, client.Width, client.Height);
        VisionMatch match = FindMatch(frame, GetTemplate(name), 0.88, area, client, checkStep);
        return match.Found ? new StartMatch { Page = page, Point = match.Point, Score = match.Score } : null;
    }

    public VisionMatch WaitForMatch(IntPtr window, string templateName, double threshold, int timeoutMs, Action checkCancelled)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        VisionMatch best = new VisionMatch { Score = 0 };
        // Leave most of the original timeout for layouts outside the expected area.
        int localBudgetMs = Math.Min(350, timeoutMs / 3);
        while (stopwatch.ElapsedMilliseconds < timeoutMs)
        {
            checkCancelled();
            bool local = stopwatch.ElapsedMilliseconds < localBudgetMs;
            VisionMatch current = FindMatch(window, templateName, threshold, local);
            if (current.Score > best.Score) best = current;
            if (current.Found) return current;
            long remaining = (local ? localBudgetMs : timeoutMs) - stopwatch.ElapsedMilliseconds;
            if (remaining > 0) Thread.Sleep((int)Math.Min(local ? 40 : 150, remaining));
        }
        return best;
    }

    private static Rectangle SearchArea(string name, int width, int height)
    {
        if (name == "hammer") return Rectangle.FromLTRB(width * 3 / 4, 0, width, height / 3);
        if (name == "login_as") return Rectangle.FromLTRB(width / 5, height / 5, width * 4 / 5, height * 3 / 5);
        if (name == "account") return Rectangle.FromLTRB(width / 4, height / 4, width * 3 / 4, height * 2 / 3);
        return Rectangle.Empty;
    }

    public VisionMatch FindMatch(IntPtr window, string templateName, double threshold, bool local = false)
    {
        Rectangle client = VisibleBounds(window);
        Rectangle area = local ? SearchArea(templateName, client.Width, client.Height) : Rectangle.Empty;
        if (area.Width <= 0 || area.Height <= 0)
            area = new Rectangle(0, 0, client.Width, client.Height);
        else
            threshold = Math.Max(0.95, threshold);

        Rectangle capture = area;
        capture.Offset(client.Location);
        using (Bitmap bitmap = CaptureBitmap(capture))
        using (Mat grayScreen = new Mat())
        {
            ConvertToGray(bitmap, grayScreen);
            return FindMatch(grayScreen, GetTemplate(templateName), threshold, area, client);
        }
    }

    internal string ReadResult(IntPtr window, double threshold, Action ready)
    {
        Rectangle client = VisibleBounds(window);
        Rectangle area = new Rectangle(0, 0, client.Width, client.Height);
        string detected = null;
        using (Bitmap bitmap = CaptureBitmap(client))
        using (Mat frame = new Mat())
        {
            ConvertToGray(bitmap, frame);
            foreach (string name in ResultNames)
            {
                if (!File.Exists(Path.Combine(LocalTemplates, name + ".png"))) continue;
                if (!FindMatch(frame, GetTemplate(name), Math.Max(.94, threshold), area, client, ready).Found) continue;
                if (detected != null) return "unknown";
                detected = name;
            }
            if (detected != null) return detected;
            if (!LocalMatch(frame, "hammer", client, ready)) return "other";
            if (LocalMatch(frame, "login_as", client, ready) || LocalMatch(frame, "account", client, ready))
                return "other";
            return "main";
        }
    }

    private bool LocalMatch(Mat frame, string name, Rectangle client, Action ready)
    {
        Rectangle area = SearchArea(name, client.Width, client.Height);
        using (Mat crop = new Mat(frame, new Rect(area.X, area.Y, area.Width, area.Height)))
            return FindMatch(crop, GetTemplate(name), name == "hammer" ? .95 : .82, area, client, ready).Found;
    }

    public string SaveMaskedScreenshot(IntPtr window)
    {
        try
        {
            using (Bitmap bitmap = CaptureBitmap(VisibleBounds(window)))
            {
                using (Graphics graphics = Graphics.FromImage(bitmap))
                {
                    Rectangle masked = new Rectangle(
                        (int)(bitmap.Width * 0.24), (int)(bitmap.Height * 0.30),
                        (int)(bitmap.Width * 0.52), (int)(bitmap.Height * 0.46));
                    graphics.FillRectangle(Brushes.Black, masked);
                }
                string directory = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PSSAutoLogin", "logs");
                Directory.CreateDirectory(directory);
                string path = Path.Combine(directory, "login-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".png");
                bitmap.Save(path, ImageFormat.Png);
                return path;
            }
        }
        catch
        {
            return null;
        }
    }

    private static VisionMatch FindMatch(Mat grayScreen, Mat template, double threshold, Rectangle area, Rectangle client,
        Action checkReady = null)
    {
        VisionMatch best = new VisionMatch { Score = 0 };
        // The crop changes the origin, but not the game's scale or mouse coordinate space.
        double baseScale = client.Width / 1920.0;
        double[] factors = { 1.0, 0.925, 1.075, 0.85, 1.15 };
        foreach (double factor in factors)
        {
            if (checkReady != null) checkReady();
            double scale = baseScale * factor;
            int width = Math.Max(8, (int)Math.Round(template.Width * scale));
            int height = Math.Max(8, (int)Math.Round(template.Height * scale));
            if (width >= grayScreen.Width || height >= grayScreen.Height) continue;
            using (Mat resized = new Mat())
            using (Mat grayTemplate = new Mat())
            using (Mat result = new Mat())
            {
                Cv2.Resize(template, resized, new OpenCvSharp.Size(width, height), 0, 0, InterpolationFlags.Area);
                Cv2.CvtColor(resized, grayTemplate, ColorConversionCodes.BGR2GRAY);
                Cv2.MatchTemplate(grayScreen, grayTemplate, result, TemplateMatchModes.CCoeffNormed);
                double minValue;
                double maxValue;
                OpenCvSharp.Point minLocation;
                OpenCvSharp.Point maxLocation;
                Cv2.MinMaxLoc(result, out minValue, out maxValue, out minLocation, out maxLocation);
                if (maxValue <= best.Score) continue;
                best.Score = maxValue;
                best.Point = new PointSetting
                {
                    Scale = scale,
                    IsSet = true,
                    X = (area.X + maxLocation.X + width / 2.0) / client.Width,
                    Y = (area.Y + maxLocation.Y + height / 2.0) / client.Height
                };
                best.Found = maxValue >= threshold;
                // Only skip the other scales for a near-exact match at the expected size.
                if (factor == 1.0 && best.Found && maxValue >= 0.98) return best;
            }
        }
        return best;
    }

    private Mat GetTemplate(string templateName)
    {
        Mat template;
        if (templates.TryGetValue(templateName, out template)) return template;
        string path = Path.Combine(LocalTemplates, templateName + ".png");
        if (!File.Exists(path) && Array.IndexOf(ResultNames, templateName) < 0)
            path = Path.Combine(templateDirectory, templateName + ".png");
        if (!File.Exists(path)) throw new FileNotFoundException("缺少识别模板：" + templateName + ".png", path);
        template = Cv2.ImRead(path, ImreadModes.Color);
        if (template.Empty()) throw new InvalidOperationException("无法读取识别模板：" + templateName + ".png");
        try { ValidateTemplate(template); }
        catch { template.Dispose(); throw; }
        templates.Add(templateName, template);
        return template;
    }

    internal static void ValidateTemplate(Mat template)
    {
        if (template.Empty() || template.Width > 960 || template.Height > 400)
            throw new InvalidDataException("请先裁剪目标，尺寸不超过 960 × 400。");
        using (Mat gray = new Mat())
        {
            Cv2.CvtColor(template, gray, ColorConversionCodes.BGR2GRAY);
            Scalar mean, deviation;
            Cv2.MeanStdDev(gray, out mean, out deviation);
            if (deviation.Val0 < 6 || template.Width < 16 || template.Height < 10)
            {
                throw new InvalidDataException("模板过小或缺少可识别的细节。");
            }
        }
    }

    private static void ConvertToGray(Bitmap bitmap, Mat grayScreen)
    {
        BitmapData data = bitmap.LockBits(
            new Rectangle(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
        try
        {
            using (Mat view = Mat.FromPixelData(bitmap.Height, bitmap.Width, MatType.CV_8UC3, data.Scan0, data.Stride))
            {
                Cv2.CvtColor(view, grayScreen, ColorConversionCodes.BGR2GRAY);
            }
        }
        finally
        {
            bitmap.UnlockBits(data);
        }
    }

    internal static Rectangle VisibleBounds(IntPtr window)
    {
        Rectangle client = GetClientBounds(window);
        if (NativeMethods.GetForegroundWindow() != window || NativeMethods.IsIconic(window))
            throw new InvalidOperationException("游戏窗口不在前台。");
        // Sample across the client, then verify the exact click location separately.
        foreach (int x in new[] { 5, 25, 50, 75, 95 })
            foreach (int y in new[] { 5, 25, 50, 75, 95 })
                NativeMethods.RequireVisiblePoint(window, client.Left + client.Width * x / 100,
                    client.Top + client.Height * y / 100);
        return client;
    }

    internal static Rectangle GetClientBounds(IntPtr window)
    {
        NativeMethods.RECT client;
        if (!NativeMethods.GetClientRect(window, out client)) throw new InvalidOperationException("无法读取游戏窗口大小。");
        int width = client.Right - client.Left;
        int height = client.Bottom - client.Top;
        if (width <= 0 || height <= 0) throw new InvalidOperationException("游戏窗口当前不可见。");
        NativeMethods.POINT origin = new NativeMethods.POINT { X = client.Left, Y = client.Top };
        if (!NativeMethods.ClientToScreen(window, ref origin)) throw new InvalidOperationException("坐标转换失败。");
        return new Rectangle(origin.X, origin.Y, width, height);
    }

    internal static Bitmap CaptureBitmap(Rectangle bounds)
    {
        Bitmap bitmap = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format24bppRgb);
        try
        {
            using (Graphics graphics = Graphics.FromImage(bitmap))
            {
                graphics.CopyFromScreen(bounds.X, bounds.Y, 0, 0, bitmap.Size, CopyPixelOperation.SourceCopy);
            }
            return bitmap;
        }
        catch
        {
            bitmap.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        foreach (Mat template in templates.Values) template.Dispose();
        templates.Clear();
        disposed = true;
    }
}
