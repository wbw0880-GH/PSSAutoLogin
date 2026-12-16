using System;
using System.Drawing;
using System.Diagnostics;
using System.Threading;

internal static class FieldFocus
{
    // In the Chinese client the empty field has a centered, blinking caret, much
    // taller than either placeholder. Only inspect a narrow strip in memory.
    internal static bool CenterCaret(Bitmap strip)
    {
        int longest = 0;
        for (int x = 0; x < strip.Width; x++)
        {
            int run = 0;
            for (int y = 0; y < strip.Height; y++)
            {
                Color c = strip.GetPixel(x, y);
                run = c.R > 145 && c.G > 145 && c.B > 145 ? run + 1 : 0;
                longest = Math.Max(run, longest);
            }
        }
        return longest >= strip.Height * 0.65;
    }

    internal static void Wait(IntPtr window, PointSetting point, bool password, Action ready)
    {
        Stopwatch watch = Stopwatch.StartNew();
        Rectangle client = GameVision.GetClientBounds(window);
        double scale = point.Scale > 0 ? point.Scale : client.Width / 1920.0;
        int x = client.Left + (int)Math.Round(point.X * client.Width);
        int y = client.Top + (int)Math.Round(point.Y * client.Height + (password ? 100 * scale : 0));
        int rx = Math.Max(4, (int)Math.Round(8 * scale));
        int ry = Math.Max(6, (int)Math.Round(21 * scale));
        Rectangle area = new Rectangle(x - rx, y - ry, rx * 2, ry * 2);
        if (!client.Contains(area)) throw new InvalidOperationException("输入框位置异常，已停止。");
        int seen = 0;
        while (watch.ElapsedMilliseconds < 1450)
        {
            ready();
            NativeMethods.RequireVisiblePoint(window, x, y);
            if (GameVision.GetClientBounds(window) != client)
                throw new InvalidOperationException("输入期间窗口发生移动或缩放。");
            using (Bitmap strip = GameVision.CaptureBitmap(area))
                seen = CenterCaret(strip) ? seen + 1 : 0;
            if (seen >= 2) { ready(); return; }
            Thread.Sleep(22);
        }
        throw new InvalidOperationException("未能确认空" + (password ? "密码" : "账号") +
            "框的光标，已停止。请检查输入框、界面比例和遮挡。");
    }
}
