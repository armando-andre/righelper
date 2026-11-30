namespace RigHelper.Ui;

/// <summary>On/off switch with a label to its right.</summary>
internal sealed class Switch : UiControl
{
    private bool _checked;

    public Switch(string text)
    {
        base.Text = text;
        Height = 28;
    }

    public bool Checked
    {
        get => _checked;
        set { if (_checked == value) return; _checked = value; Invalidate(); CheckedChanged?.Invoke(this, EventArgs.Empty); }
    }

    public event EventHandler? CheckedChanged;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        float w = S(34), h = S(18), y = (Height - h) / 2, x = S(2);
        using (var track = new SolidBrush(!Enabled ? Theme.Surface : _checked ? Theme.Accent : Theme.SurfaceHover))
        using (var path = Rounded(new RectangleF(x, y, w, h), h / 2))
            g.FillPath(track, path);
        var knob = h - S(4);
        var kx = _checked ? x + w - knob - S(2) : x + S(2);
        using (var k = new SolidBrush(Enabled ? Color.White : Theme.TextDisabled))
            g.FillEllipse(k, kx, y + S(2), knob, knob);
        DrawText(g, base.Text, Font, new Rectangle((int)(x + w + S(10)), 0, Width, Height), Fg, TextFormatFlags.VerticalCenter);
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        if (Enabled) Checked = !Checked;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Space) Checked = !Checked;
        base.OnKeyDown(e);
    }
}
