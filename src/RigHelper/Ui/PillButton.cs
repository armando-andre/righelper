namespace RigHelper.Ui;

internal enum ButtonStyle { Outline, Ghost, Primary }

/// <summary>Icon + short label button, with an optional count badge.</summary>
internal sealed class PillButton : UiControl
{
    private string? _badge;

    public PillButton(string glyph, string text, ButtonStyle style = ButtonStyle.Outline)
    {
        Glyph = glyph;
        base.Text = text;
        Style = style;
        Height = 32;
        Dock = DockStyle.Fill;
    }

    public string Glyph { get; set; }
    public ButtonStyle Style { get; }
    public string? Badge { get => _badge; set { _badge = value; Invalidate(); } }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        switch (Style)
        {
            case ButtonStyle.Primary:
                using (var path = Rounded(Inner, S(7)))
                using (var b = new SolidBrush(!Enabled ? Theme.SurfaceHover : Hover ? ControlPaint.Light(Theme.Accent, 0.15f) : Theme.Accent))
                    g.FillPath(b, path);
                break;
            case ButtonStyle.Ghost:
                if (Hover && Enabled) DrawBox(g, Inner, fill: Theme.SurfaceHover);
                break;
            default:
                DrawBox(g, Inner);
                break;
        }

        var fg = Style == ButtonStyle.Primary && Enabled ? Color.White : Fg;
        var iconFont = Glyphs.Font(10f);
        var gap = (int)S(7);
        var iconW = string.IsNullOrEmpty(Glyph) ? 0 : TextRenderer.MeasureText(g, Glyph, iconFont, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
        var textW = TextRenderer.MeasureText(g, base.Text, Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
        var total = iconW + (iconW > 0 && textW > 0 ? gap : 0) + textW;
        var x = (Width - total) / 2;
        if (iconW > 0) DrawText(g, Glyph, iconFont, new Rectangle(x, 0, iconW + 2, Height), fg, TextFormatFlags.VerticalCenter);
        DrawText(g, base.Text, Font, new Rectangle(x + iconW + (iconW > 0 ? gap : 0), 0, textW + 4, Height), fg, TextFormatFlags.VerticalCenter);

        if (!string.IsNullOrEmpty(_badge))
        {
            var d = S(16);
            var bx = Width - d - S(4);
            using var b = new SolidBrush(Theme.Warn);
            g.FillEllipse(b, bx, S(2), d, d);
            DrawText(g, _badge, Theme.Small, new Rectangle((int)bx, (int)S(2), (int)d, (int)d), Color.Black, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Space or Keys.Enter) OnClick(EventArgs.Empty);
        base.OnKeyDown(e);
    }
}
