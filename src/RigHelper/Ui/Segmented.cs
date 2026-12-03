namespace RigHelper.Ui;

/// <summary>A row of tabs drawn as one rounded box; the selected one is filled with the accent color.</summary>
internal sealed class Segmented : UiControl
{
    private readonly (string Glyph, string Text)[] _items;
    private int _selected;
    private int _hoverIndex = -1;

    public Segmented(params (string Glyph, string Text)[] items)
    {
        _items = items;
        Height = 34;
    }

    public int SelectedIndex
    {
        get => _selected;
        set { if (_selected == value) return; _selected = value; Invalidate(); SelectedIndexChanged?.Invoke(this, EventArgs.Empty); }
    }

    public event EventHandler? SelectedIndexChanged;

    private float SegmentWidth => (Width - S(2)) / (float)_items.Length;
    private int IndexAt(int x) => Math.Clamp((int)((x - S(1)) / SegmentWidth), 0, _items.Length - 1);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        DrawBox(g, Inner, fill: Theme.Surface);
        var w = SegmentWidth;
        for (var i = 0; i < _items.Length; i++)
        {
            var r = new RectangleF(S(1) + i * w + S(3), S(4), w - S(6), Height - S(9));
            if (i == _selected)
                using (var path = Rounded(r, S(5)))
                using (var b = new SolidBrush(Theme.Accent))
                    g.FillPath(b, path);
            else if (i == _hoverIndex)
                using (var path = Rounded(r, S(5)))
                using (var b = new SolidBrush(Theme.SurfaceHover))
                    g.FillPath(b, path);

            var fg = i == _selected ? Color.White : Fg;
            var (glyph, text) = _items[i];
            var iconFont = Glyphs.Font(10f);
            var iconW = TextRenderer.MeasureText(g, glyph, iconFont, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
            var textW = TextRenderer.MeasureText(g, text, Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
            var x = (int)(r.X + (r.Width - iconW - S(7) - textW) / 2);
            DrawText(g, glyph, iconFont, new Rectangle(x, 0, iconW + 2, Height), fg, TextFormatFlags.VerticalCenter);
            DrawText(g, text, Font, new Rectangle(x + iconW + (int)S(7), 0, textW + 4, Height), fg, TextFormatFlags.VerticalCenter);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var i = IndexAt(e.X);
        if (i != _hoverIndex) { _hoverIndex = i; Invalidate(); }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hoverIndex = -1;
        base.OnMouseLeave(e);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button == MouseButtons.Left) SelectedIndex = IndexAt(e.X);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Left) SelectedIndex = Math.Max(0, _selected - 1);
        if (e.KeyCode == Keys.Right) SelectedIndex = Math.Min(_items.Length - 1, _selected + 1);
        base.OnKeyDown(e);
    }

    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Left or Keys.Right || base.IsInputKey(keyData);
}
