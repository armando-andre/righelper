using System.ComponentModel;
using System.Diagnostics;
using RigHelper.Core;
using RigHelper.Devices.Sensors;

namespace RigHelper;

/// <summary>Owns the tray icon, the windows and the background services. Closing a window only hides it.</summary>
internal sealed class TrayApp : ApplicationContext
{
    private readonly AppSettings _settings;
    private readonly NotifyIcon _tray;
    private readonly MainForm _form;
    private readonly UpdateService _updates;
    private readonly SensorHub _sensors;
    private readonly EventWaitHandle _showSignal;
    private readonly RegisteredWaitHandle _showWait;
    private UpdatesForm? _updatesForm;

    public TrayApp(AppSettings settings, string? screenshotDir)
    {
        _settings = settings;
        _updates = new UpdateService(settings);
        _sensors = new SensorHub(Environment.IsPrivilegedProcess);
        _form = new MainForm(_updates);
        _form.FormClosing += OnFormClosing;
        _form.OpenUpdatesRequested += (_, _) => ShowUpdates();
        _form.QuitRequested += (_, _) => Exit();
        _form.ElevateRequested += (_, _) => RestartElevated();
        _sensors.Updated += _form.ShowSensors;

        var menu = new ContextMenuStrip();
        menu.Items.Add("Open RigHelper", null, (_, _) => ShowWindow());
        menu.Items.Add("Drivers && updates", null, (_, _) => ShowUpdates());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Quit", null, (_, _) => Exit());
        Theme.Apply(menu);

        _tray = new NotifyIcon { Icon = IconFactory.AppIcon, Text = "RigHelper", ContextMenuStrip = menu, Visible = true };
        _tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) ToggleWindow(); };
        _tray.BalloonTipClicked += (_, _) => ShowUpdates();
        _updates.NewUpdatesFound += OnNewUpdates;

        // A second launch signals this event instead of starting another copy.
        _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, Program.ShowEventName);
        _showWait = ThreadPool.RegisterWaitForSingleObject(_showSignal,
            (_, _) => _form.BeginInvoke(ShowWindow), null, Timeout.Infinite, executeOnlyOnce: false);

        _sensors.Start(TimeSpan.FromSeconds(2));

        if (screenshotDir is not null) _ = RunScreenshotsAsync(screenshotDir);
        else if (!settings.StartMinimized) ShowWindow();
    }

    private void OnNewUpdates(IReadOnlyList<Updates.UpdateStatus> fresh)
    {
        var names = string.Join(", ", fresh.Take(3).Select(u => u.Name));
        if (fresh.Count > 3) names += $" and {fresh.Count - 3} more";
        _tray.ShowBalloonTip(10_000, fresh.Count == 1 ? "Update available" : $"{fresh.Count} updates available", names, ToolTipIcon.Info);
    }

    private void ToggleWindow()
    {
        if (_form.Visible && _form.WindowState != FormWindowState.Minimized) _form.Hide();
        else ShowWindow();
    }

    private void ShowWindow()
    {
        _form.PlaceNearTray();
        _form.Show();
        _form.WindowState = FormWindowState.Normal;
        _form.Activate();
    }

    private void ShowUpdates()
    {
        _updatesForm ??= new UpdatesForm(_updates);
        _updatesForm.Show();
        _updatesForm.WindowState = FormWindowState.Normal;
        _updatesForm.Activate();
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; _form.Hide(); }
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
        try { SettingsStore.Save(_settings); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Error("Saving settings failed", ex); }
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
        await Task.Delay(3500);
        Capture(_form, Path.Combine(dir, "main.png"));
        _form.TopMost = false;

        ShowUpdates();
        _updatesForm!.TopMost = true;
        await Task.Delay(500);
        if (_updates.Latest is null && !_updates.IsChecking) await _updates.CheckNowAsync();
        while (_updates.IsChecking || _updates.Latest is null) await Task.Delay(250);
        await Task.Delay(600);
        Capture(_updatesForm, Path.Combine(dir, "updates.png"));
        Exit();
    }

    private static void Capture(Form form, string path)
    {
        using var bmp = new Bitmap(form.Width, form.Height);
        using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(form.Location, Point.Empty, form.Size);
        bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        Log.Info($"Screenshot saved: {path}");
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _sensors.Dispose();
            _showWait.Unregister(null);
            _showSignal.Dispose();
            _tray.Dispose();
            _updatesForm?.Dispose();
            _form.Dispose();
            _updates.Dispose();
        }
        base.Dispose(disposing);
    }
}
