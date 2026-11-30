using System.Globalization;
using RigHelper.Core;
using RigHelper.Devices.Sensors;
using RigHelper.Ui;

namespace RigHelper;

/// <summary>Custom fan curve + per-header role (Fan / Pump) and temperature source.</summary>
internal sealed class FanForm : Form
{
    private const int ContentWidth = 470;

    private readonly AppSettings _settings;
    private readonly CurveEditor _editor = new() { Width = ContentWidth };
    private readonly SectionHeader _header = new(Glyphs.Sliders, "Custom fan curve") { Width = ContentWidth };
    private readonly SectionHeader _headersTitle = new(Glyphs.Board, "Fan headers") { Width = ContentWidth };
    private readonly FlowLayoutPanel _rows = new() { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Margin = new Padding(0), BackColor = Theme.Background };
    private readonly Dictionary<int, (Label Rpm, Select Role, Select Source)> _rowControls = [];
    private readonly ToolTip _tips = new() { InitialDelay = 300 };

    /// <summary>Raised when the user presses Apply (settings already updated).</summary>
    public event EventHandler? Applied;

    /// <summary>Raised when the user hands the fans back to the BIOS.</summary>
    public event EventHandler? BiosRequested;

    public FanForm(AppSettings settings)
    {
        _settings = settings;
        Text = "RigHelper — Fans";
        Icon = IconFactory.AppIcon;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = Theme.Background;
        ForeColor = Theme.Text;
        Font = Theme.Body;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        _editor.Points = settings.Fans.CustomCurve.Length == FanCurves.Temps.Length ? settings.Fans.CustomCurve : FanCurves.Balanced;
        _tips.SetToolTip(_editor, "Drag a point up or down. The shaded band is the 30 % minimum.");

        var preset = new Select("Start from…", "Silent", "Balanced", "Turbo");
        preset.SelectedIndexChanged += (_, _) =>
        {
            _editor.Points = preset.SelectedItem switch { "Silent" => FanCurves.Silent, "Turbo" => FanCurves.Turbo, "Balanced" => FanCurves.Balanced, _ => _editor.Points };
        };
        var apply = new PillButton(Glyphs.Check, "Apply", ButtonStyle.Primary);
        var bios = new PillButton(Glyphs.Board, "BIOS control");
        _tips.SetToolTip(bios, "Hand all fans back to the motherboard's own (BIOS) control");
        apply.Click += (_, _) => Apply();
        bios.Click += (_, _) => { BiosRequested?.Invoke(this, EventArgs.Empty); Hide(); };

        var stack = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Padding = new Padding(14, 8, 14, 12), BackColor = Theme.Background,
        };
        stack.Controls.Add(_header);
        stack.Controls.Add(_editor);
        stack.Controls.Add(UiLayout.Gap(8));
        stack.Controls.Add(_headersTitle);
        stack.Controls.Add(_rows);
        stack.Controls.Add(UiLayout.Gap(10));
        stack.Controls.Add(UiLayout.Row(ContentWidth, preset, bios, apply));
        Controls.Add(stack);
        _tips.SetToolTip(_headersTitle, "Pump: never slowed down by RigHelper (stays on BIOS control).");
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.StyleWindow(Handle);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); }
        base.OnFormClosing(e);
    }

    /// <summary>Live temperatures and fan speeds (called from the sensor thread).</summary>
    public void ShowSensors(SensorSnapshot s)
    {
        if (IsDisposed || !IsHandleCreated) return;
        BeginInvoke(() =>
        {
            _editor.LiveTemp = s.CpuTemp;
            _header.Detail = s.CpuTemp is { } c ? $"CPU {c.ToString("0", CultureInfo.InvariantCulture)}°C   GPU {s.GpuTemp?.ToString("0", CultureInfo.InvariantCulture) ?? "–"}°C" : "Needs admin";
            foreach (var ch in s.Channels)
            {
                if (!_rowControls.ContainsKey(ch.Index)) AddRow(ch.Index);
                var duty = ch.Duty is { } d ? $" · {d:0}%" : "";
                _rowControls[ch.Index].Rpm.Text = $"{ch.Rpm:0} RPM{duty}";
            }
        });
    }

    private void AddRow(int index)
    {
        var key = index.ToString(CultureInfo.InvariantCulture);
        var cfg = _settings.Fans.Channels.GetValueOrDefault(key) ?? new FanChannelSetting { Name = $"Fan #{index}" };
        var name = new Label { Text = cfg.Name, AutoSize = false, Width = 130, Height = 30, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Text, Font = Theme.Strong };
        var rpm = new Label { Text = "–", AutoSize = false, Width = 110, Height = 30, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.TextDim };
        var role = new Select("Fan", "Pump") { Width = 100, Dock = DockStyle.None, SelectedIndex = cfg.Role == "Pump" ? 1 : 0 };
        var source = new Select("CPU temp", "CPU+GPU") { Width = 110, Dock = DockStyle.None, SelectedIndex = cfg.Source == "CpuGpu" ? 1 : 0 };
        _tips.SetToolTip(role, "Pump = never slowed down");
        _tips.SetToolTip(source, "Which temperature this fan follows (CPU+GPU = the hotter of the two)");
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 2, 0, 2), BackColor = Theme.Background };
        row.Controls.AddRange([name, rpm, role, source]);
        _rows.Controls.Add(row);
        _rowControls[index] = (rpm, role, source);
    }

    private void Apply()
    {
        _settings.Fans.CustomCurve = _editor.Points;
        foreach (var (index, c) in _rowControls)
        {
            var key = index.ToString(CultureInfo.InvariantCulture);
            var cfg = _settings.Fans.Channels.GetValueOrDefault(key) ?? new FanChannelSetting { Name = $"Fan #{index}" };
            cfg.Role = c.Role.SelectedItem == "Pump" ? "Pump" : "Fan";
            cfg.Source = c.Source.SelectedIndex == 1 ? "CpuGpu" : "Cpu";
            _settings.Fans.Channels[key] = cfg;
        }
        _settings.Fans.Mode = "Custom";
        Log.Info($"Custom fan curve applied: {string.Join(",", _settings.Fans.CustomCurve)}");
        Applied?.Invoke(this, EventArgs.Empty);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _tips.Dispose();
        base.Dispose(disposing);
    }
}
