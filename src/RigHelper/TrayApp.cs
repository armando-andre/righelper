using RigHelper.Core;

namespace RigHelper;

/// <summary>Owns the tray icon and the (single) main window. The app lives in the tray; closing the window only hides it.</summary>
internal sealed class TrayApp : ApplicationContext
{
    private readonly AppSettings _settings;
    private readonly NotifyIcon _tray;
    private readonly MainForm _form;
    private readonly UpdateService _updates;
    private readonly EventWaitHandle _showSignal;
    private readonly RegisteredWaitHandle _showWait;

    public TrayApp(AppSettings settings)
    {
        _settings = settings;
        _updates = new UpdateService(settings);
        _form = new MainForm(settings, _updates);
        _form.FormClosing += OnFormClosing;

        var menu = new ContextMenuStrip();
        menu.Items.Add("Open RigHelper", null, (_, _) => ShowWindow());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => Exit());
        Theme.Apply(menu);

        _tray = new NotifyIcon
        {
            Icon = IconFactory.AppIcon,
            Text = "RigHelper",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) ToggleWindow(); };
        _tray.BalloonTipClicked += (_, _) => { _form.ShowSection("Updates"); ShowWindow(); };
        _updates.NewUpdatesFound += OnNewUpdates;

        // A second launch signals this event instead of starting another copy.
        _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, Program.ShowEventName);
        _showWait = ThreadPool.RegisterWaitForSingleObject(_showSignal,
            (_, _) => _form.BeginInvoke(ShowWindow), null, Timeout.Infinite, executeOnlyOnce: false);

        if (!settings.StartMinimized) ShowWindow();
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

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            _form.Hide();
        }
    }

    private void Exit()
    {
        SaveSettings();
        _tray.Visible = false;
        ExitThread();
    }

    private void SaveSettings()
    {
        try { SettingsStore.Save(_settings); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Error("Saving settings failed", ex); }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _showWait.Unregister(null);
            _showSignal.Dispose();
            _tray.Dispose();
            _form.Dispose();
            _updates.Dispose();
        }
        base.Dispose(disposing);
    }
}
