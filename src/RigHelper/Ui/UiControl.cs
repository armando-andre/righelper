using System.Drawing.Drawing2D;

namespace RigHelper.Ui;

/// <summary>Base for RigHelper's owner-drawn controls: double buffered, hover/press tracking, rounded shapes.</summary>
internal abstract class UiControl : Control
{
    protected bool Hover { get; private set; }
    protected bool Pressed { get; private set; }

    protected UiControl()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        BackColor = Theme.Background;
        ForeColor = Theme.Text;
        Font = Theme.Body;
        Cursor = Cursors.Hand;
        Margin = new Padding(3);
    }

    /// <summary>Scales a 96-DPI length to this control's DPI.</summary>
    protected float S(float v) => v * DeviceDpi / 96f;

    protected override void OnMouseEnter(EventArgs e) { Hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { Hover = false; Pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { Pressed = true; Invalidate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { Pressed = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected Graphics Begin(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Background);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        return g;
    }

    protected Color Fg => Enabled ? Theme.Text : Theme.TextDisabled;
    protected Color FgDim => Enabled ? Theme.TextDim : Theme.TextDisabled;

    /// <summary>The standard "card" look: surface fill, 1px border, hover lightening.</summary>
    protected void DrawBox(Graphics g, RectangleF r, bool selected = false, Color? fill = null)
    {
        var radius = S(7);
        using var path = Rounded(r, radius);
        using var brush = new SolidBrush(fill ?? (Enabled && (Hover || Pressed) ? Theme.SurfaceHover : Theme.Surface));
        g.FillPath(brush, path);
        using var pen = new Pen(selected && Enabled ? Theme.Accent : Theme.Border, selected ? S(2) : S(1));
        g.DrawPath(pen, path);
        if (Focused && ShowFocusCues && !selected)
        {
            using var focus = new Pen(Color.FromArgb(120, Theme.Accent), S(1.5f));
            g.DrawPath(focus, path);
        }
    }

    public static GraphicsPath Rounded(RectangleF r, float radius)
    {
        var d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    protected RectangleF Inner => new(S(1), S(1), Width - S(2) - 1, Height - S(2) - 1);

    protected static void DrawText(Graphics g, string text, Font font, Rectangle r, Color color, TextFormatFlags flags) =>
        TextRenderer.DrawText(g, text, font, r, color, flags | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
}
