namespace RigHelper.Ui;

/// <summary>"[icon] Title: value ............ right text" row above each section.</summary>
internal sealed class SectionHeader : UiControl
{
    private string _value = "", _detail = "";
    private Color? _detailColor;

    public SectionHeader(string glyph, string title)
    {
        Glyph = glyph;
        Title = title;
        Height = 30;
        Cursor = Cursors.Default;
        SetStyle(ControlStyles.Selectable, false);
    }

    public string Glyph { get; }
    public string Title { get; }
    public string Value { get => _value; set { if (_value != value) { _value = value; Invalidate(); } } }
    public string Detail { get => _detail; set { if (_detail != value) { _detail = value; Invalidate(); } } }

    /// <summary>When set, the right text is drawn in this color and acts as a link.</summary>
    public Color? DetailColor { get => _detailColor; set { _detailColor = value; Cursor = value is null ? Cursors.Default : Cursors.Hand; Invalidate(); } }

    public event EventHandler? DetailClicked;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        var h = Height;
        DrawText(g, Glyph, Glyphs.Font(11f), new Rectangle(0, 0, (int)S(22), h), Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        var x = (int)S(26);
        var titleText = _value.Length > 0 ? $"{Title}:" : Title;
        var titleSize = TextRenderer.MeasureText(g, titleText, Theme.Strong, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        DrawText(g, titleText, Theme.Strong, new Rectangle(x, 0, titleSize.Width + 2, h), Theme.Text, TextFormatFlags.VerticalCenter);
        if (_value.Length > 0)
            DrawText(g, _value, Theme.Strong, new Rectangle(x + titleSize.Width + (int)S(4), 0, Width / 2, h), Theme.Accent, TextFormatFlags.VerticalCenter);
        if (_detail.Length > 0)
            DrawText(g, _detail, Font, new Rectangle(Width / 3, 0, Width - Width / 3, h), _detailColor ?? Theme.TextDim, TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (_detailColor is not null && e.X > Width / 2) DetailClicked?.Invoke(this, EventArgs.Empty);
    }
}
