using System.Globalization;
using RigHelper.Core;
using RigHelper.Devices;
using RigHelper.Devices.Lighting;
using RigHelper.Devices.Sensors;
using RigHelper.Ui;

namespace RigHelper;

/// <summary>The compact main panel (G-Helper style): one column of sections, each with an icon header and controls.</summary>
internal sealed class MainForm : Form
{
    private const int ContentWidth = 452;

    private readonly UpdateService _updates;
    private readonly AppSettings _settings;
    private readonly SectionHeader _cooling = new(Glyphs.GaugeHigh, "Cooling");
    private readonly SectionHeader _screen = new(Glyphs.Monitor, "Cooler Screen");
    private readonly SectionHeader _lighting = new(Glyphs.Palette, "Lighting");
    private readonly SectionHeader _mouse = new(Glyphs.Mouse, "Mouse");
    private readonly SectionHeader _ssd = new(Glyphs.Save, "SSD");
    private readonly PillButton _updatesButton = new(Glyphs.Download, "Updates");
    private readonly ToolTip _tips = new() { InitialDelay = 300 };

    private readonly Dictionary<ScreenSource, Tile> _screenTiles = [];
    private readonly Dictionary<FanMode, Tile> _fanTiles = [];
    private string _dpiText = "";
    private Action? _showSpeed;
    private long _lastDeactivated;

    /// <summary>True if this window was in front until a moment ago (a tray click takes focus first).</summary>
    public bool WasActiveJustNow => ActiveForm == this || Environment.TickCount64 - _lastDeactivated < 500;

    protected override void OnDeactivate(EventArgs e)
    {
        _lastDeactivated = Environment.TickCount64;
        base.OnDeactivate(e);
    }

    /// <summary>Shows the mouse's DPI level (reported by the mouse when its DPI buttons are pressed).</summary>
    public void ShowDpi(int level, int value)
    {
        if (IsDisposed || !IsHandleCreated) return;
        BeginInvoke(() =>
        {
            _dpiText = $"DPI {level}/5 (~{value * 100})";
            _tips.SetToolTip(_mouse, $"Mouse DPI level {level} of 5. The mouse reports {value}, which looks like {value * 100} DPI.");
            _showSpeed?.Invoke();
        });
    }
    private readonly Select _effect = new("Default", "Static", "Breathing", "Rainbow", "Off");
    private readonly SwatchButton _color = new(Theme.Accent);
    private readonly Slider _brightness = new() { Minimum = 5, Maximum = 100 };
    private readonly Tile _kbTile = new(Glyphs.Keyboard, "Keyboard"), _mouseTile = new(Glyphs.Mouse, "Mouse"), _boardTile = new(Glyphs.Board, "Motherboard");

    public event EventHandler? OpenUpdatesRequested;
    public event Action<LightingState>? LightingChanged;
    public event Action<ScreenSource>? ScreenSourceChanged;
    public event Action<FanMode>? FanModeChanged;
    public event EventHandler? OpenFansRequested;
    public event EventHandler? QuitRequested;
    public event EventHandler? ElevateRequested;

    public MainForm(UpdateService updates, AppSettings settings)
    {
        _updates = updates;
        _settings = settings;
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
        foreach (var header in new[] { _cooling, _screen, _lighting, _mouse, _ssd }) header.Width = ContentWidth;

        stack.Controls.AddRange(CoolingSection());
        stack.Controls.Add(UiLayout.Gap(10));
        stack.Controls.AddRange(ScreenSection());
        stack.Controls.Add(UiLayout.Gap(10));
        stack.Controls.AddRange(LightingSection());
        stack.Controls.Add(UiLayout.Gap(10));
        stack.Controls.AddRange(MouseSection());
        stack.Controls.Add(UiLayout.Gap(6));
        stack.Controls.Add(_ssd);
        _tips.SetToolTip(_ssd, "From the SSD's own health log. Firmware updates are checked in Drivers & Updates.");
        stack.Controls.Add(UiLayout.Gap(10));
        stack.Controls.Add(Footer());
        Controls.Add(stack);

        _cooling.DetailClicked += (_, _) => ElevateRequested?.Invoke(this, EventArgs.Empty);
        _screen.DetailClicked += (_, _) => ElevateRequested?.Invoke(this, EventArgs.Empty);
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
        (FanMode Mode, Tile Tile, string Tip)[] options =
        [
            (FanMode.Auto, new Tile(Icons.Fan, "Auto"), "Picks Silent, Balanced or Turbo by itself (Turbo only when the CPU or GPU gets hot)"),
            (FanMode.Silent, new Tile(Glyphs.Leaf, "Silent"), "Quiet: fans speed up only when it gets warm"),
            (FanMode.Balanced, new Tile(Glyphs.GaugeMid, "Balanced"), "Balanced noise and cooling"),
            (FanMode.Turbo, new Tile(Glyphs.Flame, "Turbo"), "Maximum cooling"),
            (FanMode.Custom, new Tile(Glyphs.Sliders, "Custom"), "Your own curve: opens the fan curve editor"),
        ];
        var current = Enum.TryParse<FanMode>(_settings.Fans.Mode, out var m) ? m : FanMode.Auto;
        foreach (var (mode, tile, tip) in options)
        {
            _fanTiles[mode] = tile;
            tile.Selected = mode == current;
            _tips.SetToolTip(tile, tip);
            tile.Click += (_, _) =>
            {
                if (mode == FanMode.Custom) OpenFansRequested?.Invoke(this, EventArgs.Empty);
                SelectFanMode(mode);
            };
        }
        _cooling.Value = ModeLabel(current, FanMode.Balanced);
        return [_cooling, UiLayout.Row(ContentWidth, options.Select(o => (Control)o.Tile).ToArray())];
    }

    /// <summary>Highlights a fan mode tile, saves it and tells the app.</summary>
    public void SelectFanMode(FanMode mode)
    {
        foreach (var (k, t) in _fanTiles) t.Selected = k == mode;
        _settings.Fans.Mode = mode.ToString();
        _cooling.Value = ModeLabel(mode, FanMode.Balanced);
        FanModeChanged?.Invoke(mode);
    }

    private static string ModeLabel(FanMode mode, FanMode autoProfile) => mode switch
    {
        FanMode.Auto => $"Auto · {autoProfile}",
        FanMode.Bios => "BIOS",
        _ => mode.ToString(),
    };

    /// <summary>Auto switched profile (called from the sensor thread).</summary>
    public void ShowAutoProfile(FanMode profile)
    {
        if (IsDisposed || !IsHandleCreated) return;
        BeginInvoke(() => { if (_settings.Fans.Mode == nameof(FanMode.Auto)) _cooling.Value = ModeLabel(FanMode.Auto, profile); });
    }

    /// <summary>Fan control needs admin rights; without them the tiles are disabled.</summary>
    public void SetFanControlAvailable(bool available)
    {
        foreach (var t in _fanTiles.Values)
        {
            t.Enabled = available;
            if (!available) _tips.SetToolTip(t, "Fan control needs admin: click \"Enable all sensors\" above");
        }
    }

    private Control[] ScreenSection()
    {
        (ScreenSource Source, Tile Tile, string Tip)[] options =
        [
            (ScreenSource.Cpu, new Tile(Glyphs.Chip, "CPU"), "CPU temperature, load and clock"),
            (ScreenSource.Gpu, new Tile(Glyphs.Gamepad, "GPU"), "Graphics card temperature, load and clock"),
            (ScreenSource.Hottest, new Tile(Glyphs.Thermometer, "Hottest"), "Whichever of CPU and GPU is warmer right now"),
        ];
        var current = Enum.TryParse<ScreenSource>(_settings.CoolerScreen, out var parsed) ? parsed : ScreenSource.Cpu;
        foreach (var (source, tile, tip) in options)
        {
            _screenTiles[source] = tile;
            tile.Selected = source == current;
            _tips.SetToolTip(tile, tip);
            tile.Click += (_, _) =>
            {
                foreach (var (k, t) in _screenTiles) t.Selected = k == source;
                _settings.CoolerScreen = source.ToString();
                _screen.Value = TileName(source);
                ScreenSourceChanged?.Invoke(source);
            };
        }
        _screen.Value = TileName(current);
        return [_screen, UiLayout.Row(ContentWidth, options.Select(o => (Control)o.Tile).ToArray())];

        static string TileName(ScreenSource s) => s switch { ScreenSource.Cpu => "CPU", ScreenSource.Gpu => "GPU", _ => "Hottest" };
    }

    private Control[] LightingSection()
    {
        var l = _settings.Lighting;
        _effect.SelectedIndex = Math.Max(0, Array.IndexOf(["Default", "Static", "Breathing", "Rainbow", "Off"], l.Effect));
        try { _color.Color = ColorTranslator.FromHtml(l.Color); } catch (Exception ex) when (ex is ArgumentException or FormatException) { }
        _brightness.Width = ContentWidth;
        _brightness.Value = l.Brightness;
        _kbTile.Selected = l.Keyboard;
        _mouseTile.Selected = l.Mouse;
        _boardTile.Selected = l.Board;

        _tips.SetToolTip(_effect, "Default keeps each device's own lighting");
        _tips.SetToolTip(_brightness, "Brightness");
        foreach (var tile in new[] { _kbTile, _mouseTile, _boardTile })
        {
            _tips.SetToolTip(tile, "Include in lighting (click to toggle)");
            tile.Click += (_, _) => { tile.Selected = !tile.Selected; LightingEdited(); };
        }
        _effect.SelectedIndexChanged += (_, _) => LightingEdited();
        _color.ColorChanged += (_, _) => LightingEdited();
        _brightness.ValueChanged += (_, _) => _lighting.Detail = $"{_brightness.Value}%";
        _brightness.ValueCommitted += (_, _) => LightingEdited();
        RefreshLightingControls();
        return [_lighting, UiLayout.Row(ContentWidth, _effect, _color), _brightness, UiLayout.Row(ContentWidth, _kbTile, _mouseTile, _boardTile)];
    }

    public LightingState CurrentLighting() => new(
        Enum.TryParse<LightEffect>(_effect.SelectedItem, out var e) ? e : LightEffect.Default,
        new Rgb(_color.Color.R, _color.Color.G, _color.Color.B),
        _brightness.Value, _kbTile.Selected, _mouseTile.Selected, _boardTile.Selected);

    private void LightingEdited()
    {
        var state = CurrentLighting();
        var l = _settings.Lighting;
        l.Effect = state.Effect.ToString();
        l.Color = state.Color.ToHex();
        l.Brightness = state.Brightness;
        (l.Keyboard, l.Mouse, l.Board) = (state.Keyboard, state.Mouse, state.Board);
        RefreshLightingControls();
        LightingChanged?.Invoke(state);
    }

    private void RefreshLightingControls()
    {
        var effect = _effect.SelectedItem ?? "Default";
        _lighting.Value = effect;
        _lighting.Detail = effect is "Default" or "Off" ? "" : $"{_brightness.Value}%";
        _color.Enabled = effect is "Static" or "Breathing";
        _brightness.Enabled = effect is "Static" or "Breathing" or "Rainbow";
    }

    /// <summary>Greys out tiles of devices that are not plugged in.</summary>
    public void ShowLightingDevices(bool keyboard, bool mouse, bool board)
    {
        if (IsDisposed || !IsHandleCreated) return;
        BeginInvoke(() =>
        {
            _kbTile.Enabled = keyboard;
            _mouseTile.Enabled = mouse;
            _boardTile.Enabled = board;
        });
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

        void ShowSpeed() => _mouse.Detail = (_dpiText.Length > 0 ? _dpiText + "   " : "") + $"Speed {speed.Value}/20";
        _showSpeed = ShowSpeed;
        ShowSpeed();
        speed.ValueChanged += (_, _) => ShowSpeed();
        speed.ValueCommitted += (_, _) => Apply(() => WindowsMouse.Speed = speed.Value, $"pointer speed {speed.Value}");
        precision.CheckedChanged += (_, _) => Apply(() => WindowsMouse.EnhancePrecision = precision.Checked, $"pointer precision {precision.Checked}");
        _tips.SetToolTip(speed, "Windows pointer speed (default 10)");
        _tips.SetToolTip(precision, "Mouse acceleration. Most gamers keep it off.");
        return [_mouse, speed, precision];
    }

    private Control Footer()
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

        // "Run at startup" only makes sense for the installed copy (it toggles the scheduled task).
        if (!Startup.IsInstalledCopy || !Startup.TaskExists()) return row;
        var startup = new Switch("Run at startup") { Width = ContentWidth, Checked = Startup.IsTaskEnabled() };
        startup.CheckedChanged += (_, _) =>
        {
            if (!Startup.SetTaskEnabled(startup.Checked)) startup.Checked = Startup.IsTaskEnabled();
        };
        _tips.SetToolTip(startup, "Start RigHelper (with admin rights, no prompt) when you sign in");
        var both = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Margin = new Padding(0), BackColor = Theme.Background };
        both.Controls.Add(startup);
        both.Controls.Add(row);
        return both;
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
                var fan = s.Channels.FirstOrDefault(c => c.Index == 1);
                _cooling.Detail = $"CPU {T(s.CpuTemp)}   GPU {T(s.GpuTemp)}" + (fan is null ? "" : $"   Fan {fan.Rpm:0} RPM");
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

    /// <summary>Shows what the cooler screen is displaying right now.</summary>
    public void ShowScreen((int Temp, int Load, int Mhz)? showing, bool elevated, ScreenSource source)
    {
        if (IsDisposed || !IsHandleCreated) return;
        BeginInvoke(() =>
        {
            if (showing is { } r) { _screen.Detail = $"{r.Temp}°C  ·  {r.Load}%  ·  {r.Mhz} MHz"; _screen.DetailColor = null; }
            else if (source == ScreenSource.Cpu && !elevated) { _screen.Detail = "Needs admin  ·  Enable"; _screen.DetailColor = Theme.Accent; }
            else { _screen.Detail = "Waiting for cooler…"; _screen.DetailColor = null; }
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
