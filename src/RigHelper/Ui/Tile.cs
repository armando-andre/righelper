namespace RigHelper.Ui;

/// <summary>Icon-over-label toggle tile (like G-Helper's mode buttons). Selected tiles get the accent ring.</summary>
internal sealed class Tile : UiControl
{
    private bool _selected;
    private string _glyph = "";
    private Action<Graphics, RectangleF, Color>? _iconPainter;

    public Tile(string glyph, string text)
    {
        _glyph = glyph;
        base.Text = text;
        Height = 66;
        Dock = DockStyle.Fill;
    }

    /// <summary>For icons the font doesn't have (e.g. a fan): draw into the given square.</summary>
    public Tile(Action<Graphics, RectangleF, Color> iconPainter, string text) : this("", text) => _iconPainter = iconPainter;

    public bool Selected { get => _selected; set { _selected = value; Invalidate(); } }
    public string Glyph { get => _glyph; set { _glyph = value; Invalidate(); } }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        DrawBox(g, Inner, _selected);
        var iconColor = !Enabled ? Theme.TextDisabled : _selected ? Theme.Accent : Theme.Text;
        var iconBox = new Rectangle(0, (int)S(10), Width, (int)S(24));
        if (_iconPainter is not null)
        {
            var size = S(18);
            _iconPainter(g, new RectangleF((Width - size) / 2, iconBox.Y + (iconBox.Height - size) / 2, size, size), iconColor);
        }
        else
        {
            DrawText(g, _glyph, Glyphs.Font(14f), iconBox, iconColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
        DrawText(g, base.Text, Font, new Rectangle(4, (int)S(38), Width - 8, (int)S(20)), Fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Space or Keys.Enter) OnClick(EventArgs.Empty);
        base.OnKeyDown(e);
    }
}
