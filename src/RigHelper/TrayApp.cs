using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using RigHelper.Core;
using RigHelper.Devices;
using RigHelper.Devices.Lighting;
using RigHelper.Devices.Sensors;
using RigHelper.Updates.WinUtil;

namespace RigHelper;

/// <summary>Owns the tray icon, the windows and the background services. Closing a window only hides it.</summary>
internal sealed partial class TrayApp : ApplicationContext
{
    private readonly AppSettings _settings;
    private readonly NotifyIcon _tray;
    private readonly MainForm _form;
    private readonly UpdateService _updates;
    private readonly SensorHub _sensors;
    private readonly LightingEngine _lighting;
    private readonly CoolerScreenService _screen;
    private readonly FanControlService _fans;
    private FanForm? _fanForm;
    private readonly EventWaitHandle? _showSignal, _quitSignal;
    private readonly RegisteredWaitHandle? _showWait, _quitWait;
    private UpdatesForm? _updatesForm;
    private bool _optimizing;

    public TrayApp(AppSettings settings, string? screenshotDir)
    {
        _settings = settings;
        _updates = new UpdateService(settings);
        _sensors = new SensorHub(Environment.IsPrivilegedProcess);
        _form = new MainForm(_updates, settings);
        // Create the (hidden) window now: background threads post to it even when RigHelper starts in the tray.
        _ = _form.Handle;
        _lighting = new LightingEngine(_form.CurrentLighting());
        _screen = new CoolerScreenService(
            Enum.TryParse<ScreenSource>(settings.CoolerScreen, out var source) ? source : ScreenSource.Cpu,
            () => _sensors.Latest);
        _form.LightingChanged += state => { _lighting.Apply(state); SaveSettings(); };
        _form.ScreenSourceChanged += src => { _screen.Source = src; SaveSettings(); };
        _lighting.PresenceChanged += () => { var p = _lighting.Present; _form.ShowLightingDevices(p.Keyboard, p.Mouse, p.Board); };
        SystemEvents.PowerModeChanged += OnPowerModeChanged;

        _fans = new FanControlService(_sensors,
            Enum.TryParse<FanMode>(settings.Fans.Mode, out var fanMode) ? fanMode : FanMode.Auto,
            settings.Fans.CustomCurve, FanChannels());
        _fans.Problem += msg => _form.BeginInvoke(() => _tray?.ShowBalloonTip(10_000, "Fan handed back to BIOS", msg, ToolTipIcon.Warning));
        _form.SetFanControlAvailable(Environment.IsPrivilegedProcess);
        _form.FanModeChanged += mode => { ReconfigureFans(); SaveSettings(); if (mode == FanMode.Auto) _form.ShowAutoProfile(_fans.AutoCurrent); };
        _fans.AutoProfileChanged += profile => _form.ShowAutoProfile(profile);
        _form.OpenFansRequested += (_, _) => ShowFans();
        Program.EmergencyRestore = () => _sensors.RestoreAllFans();
        _form.FormClosing += OnFormClosing;
        _form.OpenUpdatesRequested += (_, _) => ShowUpdates();
        _form.OptimizeRequested += async (_, _) => await OptimizeAsync();
        _form.QuitRequested += (_, _) => Exit();
        _form.ElevateRequested += (_, _) => RestartElevated();
        _sensors.Updated += snapshot =>
        {
            NameFanHeadersOnce(snapshot);
            _form.ShowSensors(snapshot);
            _fanForm?.ShowSensors(snapshot);
            _form.ShowScreen(_screen.Showing, snapshot.Elevated, _screen.Source);
        };

        var menu = new ContextMenuStrip();
        menu.Items.Add("Open RigHelper", null, (_, _) => ShowWindow());
        menu.Items.Add("Drivers && apps", null, (_, _) => ShowUpdates());
        menu.Items.Add("Optimize Windows…", null, async (_, _) => await OptimizeAsync());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Quit", null, (_, _) => Exit());
        Theme.Apply(menu);

        _tray = new NotifyIcon { Icon = IconFactory.TrayIcon, Text = "RigHelper", ContextMenuStrip = menu, Visible = true };
        _tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) ToggleWindow(); };
        _tray.BalloonTipClicked += (_, _) => ShowUpdates();
        _updates.NewUpdatesFound += OnNewUpdates;
        // An update check (Windows Update, WMI, winget) leaves a lot of garbage behind.
        _updates.Changed += () => { if (!_updates.IsChecking) Memory.TrimSoon(); };

        // A second launch signals this event instead of starting another copy.
        _showSignal = Signals.TryCreate(Signals.Show);
        if (_showSignal is not null)
            _showWait = ThreadPool.RegisterWaitForSingleObject(_showSignal,
                (_, _) => _form.BeginInvoke(ShowWindow), null, Timeout.Infinite, executeOnlyOnce: false);
        // The installer asks for a clean exit (fans back to BIOS, KM10s back to their own effect) before updating.
        _quitSignal = Signals.TryCreate(Signals.Quit);
        if (_quitSignal is not null)
            _quitWait = ThreadPool.RegisterWaitForSingleObject(_quitSignal,
                (_, _) => _form.BeginInvoke(Exit), null, Timeout.Infinite, executeOnlyOnce: true);

        _sensors.Start(TimeSpan.FromSeconds(2));

        if (screenshotDir is not null) _ = RunScreenshotsAsync(screenshotDir);
        else if (!settings.StartMinimized) ShowWindow();
        else Memory.TrimSoon(); // started in the tray: let go of start-up memory
    }

    private void OnNewUpdates(IReadOnlyList<Updates.UpdateStatus> fresh)
    {
        var names = string.Join(", ", fresh.Take(3).Select(u => u.Name));
        if (fresh.Count > 3) names += $" and {fresh.Count - 3} more";
        _tray.ShowBalloonTip(10_000, fresh.Count == 1 ? "Update available" : $"{fresh.Count} updates available", names, ToolTipIcon.Info);
    }

    /// <summary>No USB writes across sleep: a write while Windows tears USB down can lock up the cooler screen.</summary>
    private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Suspend)
        {
            Log.Info("Sleeping: device writes paused");
            _screen.Pause();
            _lighting.Pause();
        }
        else if (e.Mode == PowerModes.Resume)
        {
            Log.Info("Woke up: device writes resume");
            _screen.Resume();
            _lighting.Resume();
        }
    }

    /// <summary>Fan header settings → configs. Pumps keep BIOS control.</summary>
    private List<FanChannelConfig> FanChannels() =>
        _settings.Fans.Channels.Select(kv => new FanChannelConfig(
            int.Parse(kv.Key, System.Globalization.CultureInfo.InvariantCulture), kv.Value.Name,
            kv.Value.Role == "Pump" ? FanRole.Pump : FanRole.Fan,
            kv.Value.Source == "CpuGpu" ? TempSource.CpuGpu : TempSource.Cpu)).ToList();

    private void ReconfigureFans() =>
        _fans.Configure(Enum.TryParse<FanMode>(_settings.Fans.Mode, out var m) ? m : FanMode.Auto, _settings.Fans.CustomCurve, FanChannels());

    /// <summary>
    /// First time fan headers are seen: name them and mark the pump. On this PC (2026-11-30 test) header #3 idles at
    /// ~2200 RPM, which is a pump, so anything idling above 1900 RPM is treated as a pump (never slowed).
    /// </summary>
    private void NameFanHeadersOnce(SensorSnapshot s)
    {
        if (s.Channels.Count == 0 || s.Channels.All(c => _settings.Fans.Channels.ContainsKey(c.Index.ToString(System.Globalization.CultureInfo.InvariantCulture)))) return;
        _form.BeginInvoke(() =>
        {
            foreach (var c in s.Channels)
            {
                var key = c.Index.ToString(System.Globalization.CultureInfo.InvariantCulture);
                if (_settings.Fans.Channels.ContainsKey(key)) continue;
                var pump = c.Rpm > 1900;
                _settings.Fans.Channels[key] = new FanChannelSetting
                {
                    Name = pump ? "Pump" : c.Index == 1 ? "CPU fan" : $"System fan {c.Index - 1}",
                    Role = pump ? "Pump" : "Fan",
                    Source = c.Index == 1 ? "Cpu" : "CpuGpu",
                };
                Log.Info($"Fan header #{c.Index}: {_settings.Fans.Channels[key].Name} ({c.Rpm:0} RPM)");
            }
            ReconfigureFans();
            SaveSettings();
        });
    }

    private void ShowFans()
    {
        if (_fanForm is null)
        {
            _fanForm = new FanForm(_settings);
            _fanForm.Applied += (_, _) => { _form.SelectFanMode(FanMode.Custom); ReconfigureFans(); SaveSettings(); };
            _fanForm.BiosRequested += (_, _) => _form.SelectFanMode(FanMode.Bios);
            // Closed windows are released, not kept hidden: RigHelper mostly lives in the tray.
            _fanForm.FormClosed += (_, _) => { _fanForm = null; Memory.TrimSoon(); }; // Close() disposes it
        }
        _fanForm.Show();
        _fanForm.Activate();
        if (_sensors.Latest is { } latest) _fanForm.ShowSensors(latest);
    }

    private void SaveSettings()
    {
        try { SettingsStore.Save(_settings); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Error("Saving settings failed", ex); }
    }

    /// <summary>Tray click: hide only if the window was in front; if it's open but behind other windows, bring it forward.</summary>
    private void ToggleWindow()
    {
        if (_form.Visible && _form.WindowState != FormWindowState.Minimized && _form.WasActiveJustNow) { _form.Hide(); Memory.TrimSoon(); }
        else ShowWindow();
    }

    private void ShowWindow()
    {
        _form.PlaceNearTray();
        _form.Show();
        _form.WindowState = FormWindowState.Normal;
        _form.Activate();
        // Readouts aren't drawn while hidden; show the latest straight away.
        if (_sensors.Latest is { } latest)
        {
            _form.ShowSensors(latest);
            _form.ShowScreen(_screen.Showing, latest.Elevated, _screen.Source);
        }
    }

    private void ShowUpdates()
    {
        if (_updatesForm is null)
        {
            _updatesForm = new UpdatesForm(_updates);
            _updatesForm.FormClosed += (_, _) => { _updatesForm = null; Memory.TrimSoon(); }; // Close() disposes it
        }
        _updatesForm.Show();
        _updatesForm.WindowState = FormWindowState.Normal;
        _updatesForm.Activate();
    }

    // ---------------------------------------------------------------- Optimize (WinUtil)

    /// <summary>
    /// Downloads the latest WinUtil, shows what the Optimize profile will do and, if confirmed, runs it in an admin
    /// console: WinUtil's headless run, its Recommended Windows Update profile, then the toggles to switch off.
    /// </summary>
    private async Task OptimizeAsync()
    {
        if (_optimizing) return;
        _optimizing = true;
        _form.SetOptimizeBusy("Loading…");
        try
        {
            WinUtilDownload winutil;
            try { winutil = await WinUtilScript.GetAsync(_updates.Http, TimeSpan.Zero); }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or FormatException or System.Text.Json.JsonException)
            {
                Log.Warn($"Optimize: WinUtil download failed: {ex.Message}");
                ShowDialog(new TaskDialogPage
                {
                    Caption = "RigHelper", Icon = TaskDialogIcon.Error, Heading = "Couldn't get WinUtil",
                    Text = $"{WinUtilScript.Url}\n{ex.Message}",
                });
                return;
            }

            var plan = OptimizeProfile.Build(winutil.Catalog, OptimizeProfile.NotNeededHere());
            var choice = ConfirmOptimize(plan);
            if (choice == OptimizeChoice.Cancel) return;

            Process? p;
            try
            {
                p = WinUtilRunner.Start(choice == OptimizeChoice.Preview ? "Optimize preview" : "Optimize", winutil.Text, plan.Selections,
                    plan.TogglesOn.Select(t => t.Key).ToList(), plan.TogglesOff.Select(t => t.Key).ToList(), updatesRecommended: true, checkOnly: choice == OptimizeChoice.Preview);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log.Error("Optimize: could not start WinUtil", ex);
                _tray.ShowBalloonTip(10_000, "Optimize didn't start", ex.Message, ToolTipIcon.Error);
                return;
            }
            if (p is null) return;

            _form.SetOptimizeBusy(choice == OptimizeChoice.Preview ? "Previewing…" : "Optimizing…");
            using (p)
            {
                await p.WaitForExitAsync();
                var code = p.ExitCode;
                Log.Info($"Optimize {(choice == OptimizeChoice.Preview ? "preview " : "")}finished with exit code {code}");
                if (choice == OptimizeChoice.Run)
                    _tray.ShowBalloonTip(10_000, code == 0 ? "Optimize finished" : "Optimize finished with problems",
                        code == 0 ? "Restart Windows to finish applying everything." : $"See the log in {AppPaths.LogDir}", code == 0 ? ToolTipIcon.Info : ToolTipIcon.Warning);
            }
        }
        finally
        {
            _optimizing = false;
            _form.SetOptimizeBusy(null);
        }
    }

    private enum OptimizeChoice { Cancel, Run, Preview }

    private OptimizeChoice ConfirmOptimize(OptimizePlan plan)
    {
        static string List(IEnumerable<WinUtilEntry> items) => string.Join("\n", items.Select(i => $"  • {i.Name}"));
        var details = $"Tweaks:\n{List(plan.Tweaks)}\n\nSwitch on:\n{List(plan.TogglesOn)}\n\nSwitch off:\n{List(plan.TogglesOff)}\n\n" +
                      $"Remove these Microsoft apps if present:\n{List(plan.AppxRemove)}\n\nWindows Update: Recommended profile";
        if (plan.NotNeeded.Count > 0) details += "\n\nSkipped this time: " + string.Join("; ", plan.NotNeeded.Select(n => $"{n.Tweak.Name} ({n.Reason})"));
        if (plan.Missing.Count > 0) details += $"\n\nNot in this WinUtil version (skipped): {string.Join(", ", plan.Missing)}";

        var run = new TaskDialogButton("Optimize");
        var preview = new TaskDialogButton("Preview");
        var cancel = TaskDialogButton.Cancel;
        var page = new TaskDialogPage
        {
            Caption = "RigHelper — Optimize",
            Icon = TaskDialogIcon.ShieldBlueBar,
            Heading = $"Optimize Windows with WinUtil {plan.WinUtilVersion}?",
            Text = $"Makes a restore point, then applies {plan.Tweaks.Count - 1} tweaks, sets {plan.TogglesOn.Count + plan.TogglesOff.Count} " +
                   $"toggles, removes leftover Microsoft apps and sets Windows Update to Recommended.\n\n" +
                   "It runs in an admin console you can watch. Explorer restarts once, and Disk Cleanup can take several minutes. " +
                   "Run it again after big Windows updates, which bring some of this back.",
            Expander = new TaskDialogExpander(details) { CollapsedButtonText = "Show everything it changes", ExpandedButtonText = "Hide details" },
            Footnote = new TaskDialogFootnote("Preview shows the plan and the current settings without changing anything."),
            Buttons = { run, preview, cancel },
            DefaultButton = cancel,
        };
        var result = ShowDialog(page);
        return result == run ? OptimizeChoice.Run : result == preview ? OptimizeChoice.Preview : OptimizeChoice.Cancel;
    }

    /// <summary>Over the main window when it's open; centered on screen when RigHelper is only in the tray.</summary>
    private TaskDialogButton ShowDialog(TaskDialogPage page) =>
        _form.Visible ? TaskDialog.ShowDialog(_form, page) : TaskDialog.ShowDialog(page, TaskDialogStartupLocation.CenterScreen);

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; _form.Hide(); Memory.TrimSoon(); }
    }

    /// <summary>Starts an elevated copy (UAC prompt) and quits this one. Sensors for CPU/fans/SSD need admin.</summary>
    private void RestartElevated()
    {
        try
        {
            Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--restart") { UseShellExecute = true, Verb = "runas" });
            Exit();
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            Log.Info("Admin restart cancelled at the UAC prompt");
        }
    }

    private void Exit()
    {
        SaveSettings();
        _tray.Visible = false;
        ExitThread();
    }

    // ---------------------------------------------------------------- developer screenshots

    /// <summary>--screenshot DIR: shows both windows, saves PNGs of them and quits (used to review the design).</summary>
    private async Task RunScreenshotsAsync(string dir)
    {
        Directory.CreateDirectory(dir);
        ShowWindow();
        _form.TopMost = true;
        await Task.Delay(7000); // the cooler screen's first frame lands ~3 s after start
        Capture(_form, Path.Combine(dir, "main.png"));
        _form.TopMost = false;

        ShowUpdates();
        _updatesForm!.TopMost = true;
        await Task.Delay(500);
        if (_updates.Latest is null && !_updates.IsChecking) await _updates.CheckNowAsync();
        while (_updates.IsChecking || _updates.Latest is null) await Task.Delay(250);
        await Task.Delay(600);
        Capture(_updatesForm, Path.Combine(dir, "updates.png"));
        _updatesForm.ShowApps();
        while (!_updatesForm.AppsReady) await Task.Delay(250);
        await Task.Delay(400);
        Capture(_updatesForm, Path.Combine(dir, "apps.png"));
        _updatesForm.ShowDrivers(); // the window must keep its size when switching back
        await Task.Delay(400);
        Capture(_updatesForm, Path.Combine(dir, "drivers-again.png"));
        _updatesForm.TopMost = false;
        _updatesForm.Hide();

        ShowFans();
        _fanForm!.TopMost = true;
        await Task.Delay(5000);
        Capture(_fanForm, Path.Combine(dir, "fans.png"));
        Exit();
    }

    private static void Capture(Form form, string path)
    {
        // The visible frame (Windows 11 windows have invisible resize borders around it).
        var r = DwmGetWindowAttribute(form.Handle, DwmwaExtendedFrameBounds, out var b, Marshal.SizeOf<NativeRect>()) == 0
            ? Rectangle.FromLTRB(b.Left, b.Top, b.Right, b.Bottom)
            : form.Bounds;
        using var bmp = new Bitmap(r.Width, r.Height);
        using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(r.Location, Point.Empty, r.Size);
        bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        Log.Info($"Screenshot saved: {path}");
    }

    private const int DwmwaExtendedFrameBounds = 9;

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }

    [DllImport("dwmapi.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out NativeRect value, int size);

    private bool _disposed;

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            _fans.Stop();
            _fanForm?.Dispose();
            _screen.Dispose();
            _lighting.Dispose();
            _sensors.Dispose();
            _showWait?.Unregister(null);
            _quitWait?.Unregister(null);
            _showSignal?.Dispose();
            _quitSignal?.Dispose();
            _tray.Dispose();
            _updatesForm?.Dispose();
            _form.Dispose();
            _updates.Dispose();
        }
        base.Dispose(disposing);
    }
}
