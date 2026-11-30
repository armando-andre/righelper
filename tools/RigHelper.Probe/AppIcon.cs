using System.Drawing;
using System.Drawing.Drawing2D;

/// <summary>RigHelper's icon: a blue rounded square with a white three-blade fan.</summary>
internal static class AppIcon
{
    public static void Draw(Graphics g, int size)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.Clear(Color.Transparent);
        float s = size;
        var pad = s * 0.04f;
        var rect = new RectangleF(pad, pad, s - pad * 2, s - pad * 2);
        using (var path = Rounded(rect, s * 0.22f))
        using (var bg = new LinearGradientBrush(rect, Color.FromArgb(0x60, 0xA5, 0xFA), Color.FromArgb(0x1D, 0x4E, 0xD8), 45f))
            g.FillPath(bg, path);

        // Fan: ring + three curved blades + hub, white.
        var cx = s / 2; var cy = s / 2;
        var r = s * (size <= 24 ? 0.36f : 0.32f);
        using var white = new SolidBrush(Color.White);
        using (var ring = new Pen(Color.White, Math.Max(1.2f, s * 0.055f)))
            g.DrawEllipse(ring, cx - r, cy - r, r * 2, r * 2);
        var state = g.Save();
        g.TranslateTransform(cx, cy);
        var br = r * 0.86f;
        for (var i = 0; i < 3; i++)
        {
            using var blade = new GraphicsPath();
            blade.AddBezier(0, 0, br * 0.10f, -br * 0.62f, br * 0.70f, -br * 0.62f, br * 0.66f, -br * 0.10f);
            blade.AddBezier(br * 0.66f, -br * 0.10f, br * 0.42f, -br * 0.02f, br * 0.22f, br * 0.04f, 0, 0);
            g.FillPath(white, blade);
            g.RotateTransform(120);
        }
        g.Restore(state);
        var hub = r * 0.30f;
        g.FillEllipse(white, cx - hub, cy - hub, hub * 2, hub * 2);
        using var dot = new SolidBrush(Color.FromArgb(0x25, 0x63, 0xEB));
        var inner = hub * 0.45f;
        g.FillEllipse(dot, cx - inner, cy - inner, inner * 2, inner * 2);
    }

    private static GraphicsPath Rounded(RectangleF r, float radius)
    {
        var d = radius * 2;
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}
