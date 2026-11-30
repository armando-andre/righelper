using System.Globalization;
using RigHelper.Core;
using RigHelper.Devices;
using RigHelper.Devices.Sensors;
using RigHelper.Ui;

namespace RigHelper;

/// <summary>The compact main panel (G-Helper style): one column of sections, each with an icon header and controls.</summary>
internal sealed class MainForm : Form
{
    private const int ContentWidth = 452;

    private readonly UpdateService _updates;
    private readonly SectionHeader _cooling = new(Glyphs.GaugeHigh, "Cooling") { Value = "BIOS auto" };
    private readonly SectionHeader _screen = new(Glyphs.Monitor, "Cooler Screen") { Detail = "AW5D" };
    private readonly SectionHeader _lighting = new(Glyphs.Palette, "Lighting");
    private readonly SectionHeader _mouse = new(Glyphs.Mouse, "Mouse");
    private readonly PillButton _updatesButton = new(Glyphs.Download, "Updates");
    private readonly ToolTip _tips = new() { InitialDelay = 300 };

    public event EventHandler? OpenUpdatesRequested;
    public event EventHandler? QuitRequested;
    public event EventHandler? ElevateRequested;

    public MainForm(UpdateService updates)
    {
        _updates = updates;
        Text = "RigHelper";
        Icon = IconFactory.AppIcon;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.Manual;
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = Theme.Background;
        ForeColor = Theme.Text;
        Font = Theme.Body;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        var stack = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(14, 8, 14, 12),
            Margin = new Padding(0),
            BackColor = Theme.Background,
        };
        foreach (var header in new[] { _cooling, _screen, _lighting, _mouse }) header.Width = ContentWidth;

        stack.Controls.AddRange(CoolingSection());
        stack.Controls.Add(UiLayout.Gap(10));
        stack.Controls.AddRange(ScreenSection());
        stack.Controls.Add(UiLayout.Gap(10));
        stack.Controls.AddRange(LightingSection());
        stack.Controls.Add(UiLayout.Gap(10));
        stack.Controls.AddRange(MouseSection());
        stack.Controls.Add(UiLayout.Gap(14));
        stack.Controls.Add(Footer());
        Controls.Add(stack);

        _cooling.DetailClicked += (_, _) => ElevateRequested?.Invoke(this, EventArgs.Empty);
        _updates.Changed += OnUpdatesChanged;
        OnUpdatesChanged();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.StyleWindow(Handle);
    }

    /// <summary>Bottom-right corner of the screen, above the taskbar (where the tray is).</summary>
    public void PlaceNearTray()
    {
        var area = Screen.PrimaryScreen?.WorkingArea ?? Screen.FromControl(this).WorkingArea;
        Location = new Point(area.Right - Width - 12, area.Bottom - Height - 12);
    }

    // ---------------------------------------------------------------- sections

    private Control[] CoolingSection()
    {
        var tiles = new[]
        {
            new Tile(Glyphs.Leaf, "Silent"),
            new Tile(Glyphs.GaugeMid, "Balanced"),
            new Tile(Glyphs.Flame, "Turbo"),
            new Tile(Icons.Fan, "Fans"),
        };
        foreach (var t in tiles) { t.Enabled = false; _tips.SetToolTip(t, "Fan control: coming soon"); }
        return [_cooling, UiLayout.Row(ContentWidth, tiles)];
    }

    private Control[] ScreenSection()
    {
        var tiles = new[]
        {
            new Tile(Glyphs.Chip, "CPU temp"),
            new Tile(Glyphs.Gamepad, "GPU temp"),
            new Tile(Glyphs.Block, "Off"),
        };
        foreach (var t in tiles) { t.Enabled = false; _tips.SetToolTip(t, "Needs the USB setup step"); }
        return [_screen, UiLayout.Row(ContentWidth, tiles)];
    }

    private Control[] LightingSection()
    {
        var effect = new Select("Static", "Breathing", "Rainbow", "Off");
        var color = new SwatchButton(Color.FromArgb(0x3B, 0x82, 0xF6));
        var sync = new PillButton(Glyphs.Sync, "Sync all");
        var brightness = new Slider { Minimum = 0, Maximum = 100, Value = 100, Width = ContentWidth };
        var devices = new[]
        {
            new Tile(Glyphs.Keyboard, "Keyboard") { Selected = true },
            new Tile(Glyphs.Mouse, "Mouse") { Selected = true },
            new Tile(Icons.Fan, "Cooler") { Selected = true },
            new Tile(Glyphs.Board, "Board") { Selected = true },
        };
        Control[] all = [effect, color, sync, brightness, .. devices];
        foreach (var c in all) { c.Enabled = false; _tips.SetToolTip(c, "Needs the USB setup step"); }
        _lighting.Detail = "100%";
        return [_lighting, UiLayout.Row(ContentWidth, effect, color, sync), brightness, UiLayout.Row(ContentWidth, devices)];
    }

    private Control[] MouseSection()
    {
        var speed = new Slider { Minimum = 1, Maximum = 20, Width = ContentWidth };
        var precision = new Switch("Enhance pointer precision") { Width = ContentWidth };
        try
        {
            speed.Value = WindowsMouse.Speed;
            precision.Checked = WindowsMouse.EnhancePrecision;
        }
        catch (System.ComponentModel.Win32Exception ex) { Log.Warn($"Reading mouse settings failed: {ex.Message}"); }

        void ShowSpeed() => _mouse.Detail = $"Speed {speed.Value}/20";
        ShowSpeed();
        speed.ValueChanged += (_, _) => ShowSpeed();
        speed.ValueCommitted += (_, _) => Apply(() => WindowsMouse.Speed = speed.Value, $"pointer speed {speed.Value}");
        precision.CheckedChanged += (_, _) => Apply(() => WindowsMouse.EnhancePrecision = precision.Checked, $"pointer precision {precision.Checked}");
        _tips.SetToolTip(speed, "Windows pointer speed (default 10)");
        _tips.SetToolTip(precision, "Mouse acceleration. Most gamers keep it off.");
        return [_mouse, speed, precision];
    }

    private TableLayoutPanel Footer()
    {
        var version = new Label
        {
            Text = $"v{Application.ProductVersion.Split('+')[0]}",
            ForeColor = Theme.TextDim,
            Font = Theme.Small,
            TextAlign = ContentAlignment.MiddleLeft,
            Dock = DockStyle.Fill,
            Height = 32,
        };
        var quit = new PillButton(Glyphs.Power, "Quit");
        _updatesButton.Click += (_, _) => OpenUpdatesRequested?.Invoke(this, EventArgs.Empty);
        quit.Click += (_, _) => QuitRequested?.Invoke(this, EventArgs.Empty);

        var row = UiLayout.Row(ContentWidth, version, _updatesButton, quit);
        row.ColumnStyles[0].Width = 40;
        row.ColumnStyles[1].Width = 30;
        row.ColumnStyles[2].Width = 30;
        return row;
    }

    // ---------------------------------------------------------------- live data

    public void ShowSensors(SensorSnapshot s)
    {
        if (IsDisposed || !IsHandleCreated) return;
        BeginInvoke(() =>
        {
            static string T(float? v) => v is null ? "–" : $"{v.Value.ToString("0", CultureInfo.InvariantCulture)}°C";
            if (s.Elevated)
            {
                _cooling.Detail = $"CPU {T(s.CpuTemp)}   GPU {T(s.GpuTemp)}";
                _cooling.DetailColor = null;
                var fans = string.Join("\n", s.Fans.Select(f => $"{f.Name}: {f.Rpm:0} RPM"));
                _tips.SetToolTip(_cooling, $"SSD {T(s.SsdTemp)}\n{fans}");
            }
            else
            {
                _cooling.Detail = $"GPU {T(s.GpuTemp)}  ·  Enable all sensors";
                _cooling.DetailColor = Theme.Accent;
                _tips.SetToolTip(_cooling, "CPU, fan and SSD sensors need admin rights. Click to restart RigHelper as admin.");
            }
        });
    }

    private void OnUpdatesChanged()
    {
        var count = _updates.Latest?.Available.Count() ?? 0;
        _updatesButton.Badge = count > 0 ? count.ToString(CultureInfo.InvariantCulture) : null;
    }

    private static void Apply(Action action, string what)
    {
        try { action(); Log.Info($"Set {what}"); }
        catch (System.ComponentModel.Win32Exception ex) { Log.Warn($"Could not set {what}: {ex.Message}"); }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _updates.Changed -= OnUpdatesChanged; _tips.Dispose(); }
        base.Dispose(disposing);
    }
}
