using System.Drawing.Drawing2D;

namespace RigHelper.Ui;

/// <summary>Icons drawn in code where the system font has none.</summary>
internal static class Icons
{
    /// <summary>Three-blade fan inside a ring.</summary>
    public static void Fan(Graphics g, RectangleF r, Color color)
    {
        var cx = r.X + r.Width / 2;
        var cy = r.Y + r.Height / 2;
        var radius = r.Width / 2;
        using var pen = new Pen(color, Math.Max(1.2f, r.Width / 13f));
        g.DrawEllipse(pen, r.X + pen.Width / 2, r.Y + pen.Width / 2, r.Width - pen.Width, r.Height - pen.Width);
        using var brush = new SolidBrush(color);
        var state = g.Save();
        g.TranslateTransform(cx, cy);
        for (var i = 0; i < 3; i++)
        {
            using var blade = new GraphicsPath();
            blade.AddBezier(0, 0, radius * 0.15f, -radius * 0.55f, radius * 0.65f, -radius * 0.55f, radius * 0.62f, -radius * 0.12f);
            blade.AddBezier(radius * 0.62f, -radius * 0.12f, radius * 0.4f, -radius * 0.05f, radius * 0.2f, radius * 0.02f, 0, 0);
            g.FillPath(brush, blade);
            g.RotateTransform(120);
        }
        g.Restore(state);
        g.FillEllipse(brush, cx - radius * 0.14f, cy - radius * 0.14f, radius * 0.28f, radius * 0.28f);
    }
}
