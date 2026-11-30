using System.Drawing.Drawing2D;
using RigHelper.Devices.Sensors;

namespace RigHelper.Ui;

/// <summary>
/// Fan curve chart: 8 points at 30…100 °C, drag a point up/down (snaps to 5 %). The curve is kept
/// non-decreasing (a hotter CPU never gets a slower fan). Shows a live temperature marker.
/// </summary>
internal sealed class CurveEditor : UiControl
{
    private int[] _points = (int[])FanCurves.Balanced.Clone();
    private int _drag = -1;
    private float? _liveTemp;

    public CurveEditor() { Height = 240; Cursor = Cursors.Default; }

    public int[] Points
    {
        get => (int[])_points.Clone();
        set { _points = (int[])value.Clone(); Invalidate(); PointsChanged?.Invoke(this, EventArgs.Empty); }
    }

    public event EventHandler? PointsChanged;

    public float? LiveTemp { get => _liveTemp; set { _liveTemp = value; Invalidate(); } }

    private RectangleF Plot => new(S(38), S(10), Width - S(50), Height - S(36));
    private PointF ToScreen(int i) => ToScreen(FanCurves.Temps[i], _points[i]);
    private PointF ToScreen(float temp, float pct)
    {
        var p = Plot;
        return new PointF(p.X + (temp - 30) / 70f * p.Width, p.Bottom - pct / 100f * p.Height);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        var p = Plot;
        using var grid = new Pen(Theme.Border, 1);
        for (var pct = 0; pct <= 100; pct += 20)
        {
            var y = ToScreen(30, pct).Y;
            g.DrawLine(grid, p.Left, y, p.Right, y);
            DrawText(g, $"{pct}%", Theme.Small, new Rectangle(0, (int)(y - S(8)), (int)(p.Left - S(6)), (int)S(16)), Theme.TextDim, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        }
        foreach (var t in FanCurves.Temps)
        {
            var x = ToScreen(t, 0).X;
            g.DrawLine(grid, x, p.Top, x, p.Bottom);
            DrawText(g, $"{t}°", Theme.Small, new Rectangle((int)(x - S(16)), (int)(p.Bottom + S(4)), (int)S(32), (int)S(16)), Theme.TextDim, TextFormatFlags.HorizontalCenter);
        }

        // Floor band: RigHelper never goes below it.
        using (var floor = new SolidBrush(Color.FromArgb(28, Theme.Warn)))
        {
            var fy = ToScreen(30, FanCurves.FloorPercent).Y;
            g.FillRectangle(floor, p.Left, fy, p.Width, p.Bottom - fy);
        }

        if (_liveTemp is { } live && live >= 30)
        {
            var x = ToScreen(Math.Min(live, 100), 0).X;
            using var dash = new Pen(Theme.Warn, S(1.5f)) { DashStyle = DashStyle.Dash };
            g.DrawLine(dash, x, p.Top, x, p.Bottom);
            var duty = FanCurves.Evaluate(_points, live);
            DrawText(g, $"{live:0}°C → {duty:0}%", Theme.Small, new Rectangle((int)(x + S(4)), (int)p.Top, (int)S(90), (int)S(16)), Theme.Warn, TextFormatFlags.Left);
        }

        var pts = Enumerable.Range(0, _points.Length).Select(i => ToScreen(i)).ToArray();
        using (var fill = new GraphicsPath())
        {
            fill.AddLine(pts[0].X, p.Bottom, pts[0].X, pts[0].Y);
            fill.AddLines(pts);
            fill.AddLine(pts[^1].X, pts[^1].Y, pts[^1].X, p.Bottom);
            using var brush = new SolidBrush(Color.FromArgb(40, Theme.Accent));
            g.FillPath(brush, fill);
        }
        using (var line = new Pen(Theme.Accent, S(2)))
            g.DrawLines(line, pts);
        for (var i = 0; i < pts.Length; i++)
        {
            var r = S(i == _drag ? 7 : 5.5f);
            using var dot = new SolidBrush(i == _drag ? Theme.Text : Theme.Accent);
            g.FillEllipse(dot, pts[i].X - r, pts[i].Y - r, r * 2, r * 2);
            if (i == _drag)
                DrawText(g, $"{_points[i]}%", Theme.Small, new Rectangle((int)(pts[i].X - S(20)), (int)(pts[i].Y - S(24)), (int)S(40), (int)S(16)), Theme.Text, TextFormatFlags.HorizontalCenter);
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        var nearest = Enumerable.Range(0, _points.Length).MinBy(i => Math.Abs(ToScreen(i).X - e.X));
        if (Math.Abs(ToScreen(nearest).X - e.X) > S(18)) return;
        _drag = nearest;
        Capture = true;
        Cursor = Cursors.SizeNS;
        MovePoint(e.Y);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_drag >= 0) MovePoint(e.Y);
        else Cursor = Enumerable.Range(0, _points.Length).Any(i => Math.Abs(ToScreen(i).X - e.X) < S(18)) ? Cursors.Hand : Cursors.Default;
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_drag < 0) return;
        _drag = -1;
        Capture = false;
        Invalidate();
        PointsChanged?.Invoke(this, EventArgs.Empty);
    }

    private void MovePoint(int y)
    {
        var p = Plot;
        var pct = (int)(Math.Round(Math.Clamp((p.Bottom - y) / p.Height * 100, 0, 100) / 5) * 5);
        pct = Math.Max(pct, FanCurves.FloorPercent);
        _points[_drag] = pct;
        for (var i = _drag + 1; i < _points.Length; i++) _points[i] = Math.Max(_points[i], pct);
        for (var i = _drag - 1; i >= 0; i--) _points[i] = Math.Min(_points[i], pct);
        Invalidate();
    }
}
