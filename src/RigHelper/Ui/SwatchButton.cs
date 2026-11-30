namespace RigHelper.Ui;

/// <summary>"Color ■" button that opens the color picker.</summary>
internal sealed class SwatchButton : UiControl
{
    private Color _color;

    public SwatchButton(Color color)
    {
        _color = color;
        base.Text = "Color";
        Height = 30;
        Dock = DockStyle.Fill;
    }

    public Color Color { get => _color; set { _color = value; Invalidate(); ColorChanged?.Invoke(this, EventArgs.Empty); } }
    public event EventHandler? ColorChanged;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        DrawBox(g, Inner);
        var size = S(12);
        var textW = TextRenderer.MeasureText(g, base.Text, Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
        var x = (Width - textW - size - S(8)) / 2;
        DrawText(g, base.Text, Font, new Rectangle((int)x, 0, textW + 2, Height), Fg, TextFormatFlags.VerticalCenter);
        using var b = new SolidBrush(Enabled ? _color : Theme.TextDisabled);
        using var path = Rounded(new RectangleF(x + textW + S(8), (Height - size) / 2, size, size), S(3));
        g.FillPath(b, path);
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        if (!Enabled) return;
        using var dialog = new ColorDialog { Color = _color, FullOpen = true, AnyColor = true };
        if (dialog.ShowDialog(FindForm()) == DialogResult.OK) Color = dialog.Color;
    }
}
