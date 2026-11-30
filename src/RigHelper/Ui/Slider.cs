namespace RigHelper.Ui;

/// <summary>Flat slider with a filled track and round thumb. Arrow keys and mouse wheel step by 1.</summary>
internal sealed class Slider : UiControl
{
    private int _value, _min, _max = 100;
    private bool _dragging;

    public Slider() { Height = 26; }

    public int Minimum { get => _min; set { _min = value; Value = _value; } }
    public int Maximum { get => _max; set { _max = value; Value = _value; } }

    public int Value
    {
        get => _value;
        set
        {
            var v = Math.Clamp(value, _min, _max);
            if (v == _value) return;
            _value = v;
            Invalidate();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Raised on every change (while dragging too).</summary>
    public event EventHandler? ValueChanged;

    /// <summary>Raised once when the user lets go (or presses a key) — use this for applying settings.</summary>
    public event EventHandler? ValueCommitted;

    private float Pad => S(9);
    private float Fraction => _max == _min ? 0 : (float)(_value - _min) / (_max - _min);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        var cy = Height / 2f;
        var left = Pad;
        var width = Width - Pad * 2;
        var track = S(4);
        using (var bg = new SolidBrush(Theme.SurfaceHover))
        using (var path = Rounded(new RectangleF(left, cy - track / 2, width, track), track / 2))
            g.FillPath(bg, path);
        var x = left + width * Fraction;
        using (var fill = new SolidBrush(Enabled ? Theme.Accent : Theme.TextDisabled))
        using (var path = Rounded(new RectangleF(left, cy - track / 2, Math.Max(track, x - left), track), track / 2))
            g.FillPath(fill, path);
        var r = S(_dragging || Hover ? 8 : 7);
        using var thumb = new SolidBrush(Enabled ? Theme.Text : Theme.TextDisabled);
        g.FillEllipse(thumb, x - r, cy - r, r * 2, r * 2);
        using var ring = new Pen(Enabled ? Theme.Accent : Theme.TextDisabled, S(2));
        g.DrawEllipse(ring, x - r, cy - r, r * 2, r * 2);
    }

    private void SetFromX(int x) =>
        Value = _min + (int)Math.Round((Math.Clamp(x - Pad, 0, Width - Pad * 2) / (Width - Pad * 2)) * (_max - _min));

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left || !Enabled) return;
        Focus();
        _dragging = true;
        Capture = true;
        SetFromX(e.X);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragging) SetFromX(e.X);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (!_dragging) return;
        _dragging = false;
        Capture = false;
        Invalidate();
        ValueCommitted?.Invoke(this, EventArgs.Empty);
    }

    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        var step = e.KeyCode switch { Keys.Left or Keys.Down => -1, Keys.Right or Keys.Up => 1, _ => 0 };
        if (step == 0) return;
        Value += step;
        ValueCommitted?.Invoke(this, EventArgs.Empty);
    }
}
