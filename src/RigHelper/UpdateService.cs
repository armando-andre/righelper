using RigHelper.Core;
using RigHelper.Updates;

namespace RigHelper;

/// <summary>Runs driver update checks (daily and on demand) on the UI thread's schedule and remembers what was announced.</summary>
internal sealed class UpdateService : IDisposable
{
    private static readonly TimeSpan CheckEvery = TimeSpan.FromHours(24);

    private readonly AppSettings _settings;
    private readonly HttpClient _http;
    private readonly UpdateChecker _checker;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = (int)TimeSpan.FromMinutes(2).TotalMilliseconds };

    private UpdateReport? _raw;

    /// <summary>The last check, with the user's "mark as latest" confirmations applied.</summary>
    public UpdateReport? Latest { get; private set; }
    public bool IsChecking { get; private set; }

    /// <summary>Shared client for RigHelper's outbound HTTPS (version checks, WinUtil download).</summary>
    public HttpClient Http => _http;

    /// <summary>Raised (on the UI thread) when a check starts or finishes.</summary>
    public event Action? Changed;

    /// <summary>Raised with updates that were not announced before.</summary>
    public event Action<IReadOnlyList<UpdateStatus>>? NewUpdatesFound;

    public UpdateService(AppSettings settings)
    {
        _settings = settings;
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd($"RigHelper/{Application.ProductVersion}");
        _checker = new UpdateChecker(
            [new NvidiaProvider(_http, settings.Updates), new WindowsUpdateProvider(), new ManualLinksProvider(), new AdataFirmwareProvider(_http, settings.Updates)],
            WindowsInventory.Read);

        // First tick 2 minutes after start (keeps startup light), then every 30 minutes see if a day has passed.
        _timer.Tick += async (_, _) =>
        {
            _timer.Interval = (int)TimeSpan.FromMinutes(30).TotalMilliseconds;
            if (_settings.Updates.CheckDaily && (_settings.Updates.LastCheck is null || DateTimeOffset.Now - _settings.Updates.LastCheck > CheckEvery))
                await CheckNowAsync();
        };
        _timer.Start();
    }

    public async Task CheckNowAsync()
    {
        if (IsChecking) return;
        IsChecking = true;
        Changed?.Invoke();
        try
        {
            _raw = await _checker.CheckAsync();
            _settings.Updates.LastCheck = _raw.CheckedAt;
            ApplyConfirmations();
            Announce(Latest!);
            SettingsStore.Save(_settings);
        }
        catch (Exception ex)
        {
            Log.Error("Update check failed", ex);
            _raw = new UpdateReport(DateTimeOffset.Now, _raw?.Items ?? [], [ex.Message]);
            ApplyConfirmations();
        }
        finally
        {
            IsChecking = false;
            Changed?.Invoke();
        }
    }

    /// <summary>The user checked the official page: remember the installed version as the latest.</summary>
    public void Confirm(UpdateStatus item)
    {
        _settings.Updates.Confirmed[item.Key] = new ConfirmedVersion { Version = item.Installed, At = DateTimeOffset.Now };
        Log.Info($"User confirmed latest: {item.Key} = {item.Installed}");
        SaveAndRefresh();
    }

    public void Forget(UpdateStatus item)
    {
        if (_settings.Updates.Confirmed.Remove(item.Key)) SaveAndRefresh();
    }

    public void SetIgnored(UpdateStatus item, bool ignored)
    {
        _settings.Updates.Ignored.Remove(item.Key);
        if (ignored) _settings.Updates.Ignored.Add(item.Key);
        Log.Info($"{(ignored ? "Ignoring" : "Tracking again")}: {item.Key}");
        SaveAndRefresh();
    }

    private void SaveAndRefresh()
    {
        try { SettingsStore.Save(_settings); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Error("Saving settings failed", ex); }
        ApplyConfirmations();
        Changed?.Invoke();
    }

    private void ApplyConfirmations()
    {
        if (_raw is null) return;
        Latest = _raw with { Items = Confirmations.Apply(_raw.Items, _settings.Updates.Confirmed, DateTimeOffset.Now, _settings.Updates.Ignored) };
    }

    private void Announce(UpdateReport report)
    {
        var current = report.Available.ToDictionary(u => $"{u.Key}|{u.Latest}");
        var fresh = current.Where(kv => !_settings.Updates.Notified.Contains(kv.Key)).Select(kv => kv.Value).ToList();
        _settings.Updates.Notified = [.. current.Keys];
        if (fresh.Count > 0) NewUpdatesFound?.Invoke(fresh);
    }

    public void Dispose()
    {
        _timer.Dispose();
        _http.Dispose();
    }
}
