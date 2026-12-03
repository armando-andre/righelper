using System.Diagnostics;
using RigHelper.Core;
using RigHelper.Ui;
using RigHelper.Updates.WinUtil;

namespace RigHelper;

/// <summary>
/// The Apps tab: WinUtil's "Show Installed Apps" (which apps from WinUtil's catalog are installed, and which have an
/// upgrade) and "Install/Upgrade Applications" for the ticked ones, run by WinUtil itself in an admin console.
/// </summary>
internal sealed class AppsView : FlowLayoutPanel
{
    private readonly HttpClient _http;
    private readonly int _width;
    private readonly SectionHeader _header;
    private readonly FlowLayoutPanel _list;
    private readonly PillButton _scan = new(Glyphs.Refresh, "Show installed apps");
    private readonly PillButton _selectAll = new(Glyphs.Check, "Select all", ButtonStyle.Ghost);
    private readonly PillButton _install = new(Glyphs.Download, "Install/Upgrade", ButtonStyle.Primary);
    private readonly ToolTip _tips = new() { InitialDelay = 300 };
    private readonly HashSet<string> _selected = [];

    private WinUtilDownload? _winutil;
    private IReadOnlyList<InstalledApp>? _apps;
    private string? _error;
    private bool _busy;
    private Process? _running;

    public AppsView(HttpClient http, int width, int listHeight)
    {
        _http = http;
        _width = width;
        FlowDirection = FlowDirection.TopDown;
        WrapContents = false;
        AutoSize = true;
        Margin = new Padding(0);
        BackColor = Theme.Background;

        _header = new SectionHeader(Glyphs.Apps, "Apps") { Width = width };
        _list = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true,
            Width = width + SystemInformation.VerticalScrollBarWidth + 4, Height = listHeight, Margin = new Padding(0), BackColor = Theme.Background,
        };
        Theme.DarkScrollbars(_list);

        _scan.Click += async (_, _) => await ScanAsync(fresh: true);
        _selectAll.Click += (_, _) => ToggleAll();
        _install.Click += (_, _) => InstallSelected();
        _tips.SetToolTip(_scan, "Download the latest WinUtil and list the apps from its catalog that are installed here");
        _tips.SetToolTip(_install, "WinUtil installs or upgrades the ticked apps (winget), in an admin console");
        var buttons = UiLayout.Row(width, _scan, _selectAll, _install);
        buttons.ColumnStyles[0].Width = 38;
        buttons.ColumnStyles[1].Width = 24;
        buttons.ColumnStyles[2].Width = 38;

        Controls.Add(_header);
        Controls.Add(_list);
        Controls.Add(UiLayout.Gap(4));
        Controls.Add(buttons);
        Render();
    }

    /// <summary>The first scan has finished (with a list or an error).</summary>
    public bool Ready => !_busy && (_apps is not null || _error is not null);

    /// <summary>Grows or shrinks the list so the whole view is <paramref name="height"/> tall.</summary>
    public void FitHeight(int height) => _list.Height += height - GetPreferredSize(Size.Empty).Height;

    /// <summary>Lists the installed apps the first time the tab is shown.</summary>
    public void Activate()
    {
        if (_apps is null && !_busy) _ = ScanAsync(fresh: false);
    }

    private async Task ScanAsync(bool fresh)
    {
        if (_busy) return;
        _busy = true;
        _error = null;
        try
        {
            _header.Value = "downloading WinUtil…";
            Render();
            _winutil = await WinUtilScript.GetAsync(_http, fresh ? TimeSpan.FromMinutes(10) : TimeSpan.FromHours(12));
            _header.Value = "checking installed apps…";
            _apps = await InstalledApps.FindAsync(_winutil.Catalog);
            _selected.Clear();
            foreach (var a in _apps.Where(a => a.Available is not null)) _selected.Add(a.App.Key);
            Log.Info($"Apps: {_apps.Count} WinUtil catalog apps installed, {_selected.Count} with an upgrade");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException
                                       or FormatException or System.Text.Json.JsonException or System.ComponentModel.Win32Exception)
        {
            Log.Warn($"Apps scan failed: {ex.Message}");
            _error = ex.Message;
        }
        finally
        {
            _busy = false;
            if (!IsDisposed) Render();
        }
    }

    private void ToggleAll()
    {
        if (_apps is null) return;
        if (_selected.Count == _apps.Count) _selected.Clear();
        else foreach (var a in _apps) _selected.Add(a.App.Key);
        foreach (var row in _list.Controls.OfType<AppRow>()) row.Selected = _selected.Contains(row.App.App.Key);
        RenderButtons();
    }

    private void InstallSelected()
    {
        if (_winutil is null || _selected.Count == 0 || _running is { HasExited: false }) return;
        var keys = _apps!.Where(a => _selected.Contains(a.App.Key)).Select(a => a.App.Key).ToList();
        try
        {
            _running = WinUtilRunner.Start("Install-Upgrade", _winutil.Text, keys);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _error = ex.Message;
            Render();
            return;
        }
        if (_running is null) return;
        Render();
        _ = RescanWhenDoneAsync(_running);
    }

    private async Task RescanWhenDoneAsync(Process p)
    {
        try { await p.WaitForExitAsync(); }
        catch (InvalidOperationException) { }
        if (IsDisposed) return;
        _running = null;
        await ScanAsync(fresh: false);
    }

    private void Render()
    {
        RenderButtons();
        RenderList();
    }

    private void RenderButtons()
    {
        var running = _running is { HasExited: false };
        var upgrades = _apps?.Count(a => a.Available is not null) ?? 0;
        if (!_busy)
            _header.Value = running ? "WinUtil is running…" : _apps is null ? "" : upgrades > 0 ? $"{upgrades} upgrade{(upgrades == 1 ? "" : "s")}" : "all current";
        _header.Detail = _winutil is null ? "" : $"WinUtil {_winutil.Catalog.Version}" + (_apps is null ? "" : $"  ·  {_apps.Count} installed");
        _scan.Enabled = !_busy && !running;
        _selectAll.Enabled = !_busy && _apps is { Count: > 0 };
        _selectAll.Text = _apps is not null && _apps.Count > 0 && _selected.Count == _apps.Count ? "Select none" : "Select all";
        _install.Enabled = !_busy && !running && _selected.Count > 0;
        _install.Text = _selected.Count > 0 ? $"Install/Upgrade ({_selected.Count})" : "Install/Upgrade";
        foreach (var b in new[] { _scan, _selectAll, _install }) b.Invalidate();
    }

    private void RenderList()
    {
        _list.SuspendLayout();
        foreach (Control c in _list.Controls) c.Dispose();
        _list.Controls.Clear();
        if (_error is not null)
            _list.Controls.Add(new SectionHeader(Glyphs.Warning, "Problem") { Width = _width, Detail = _error, DetailColor = Theme.Bad });
        if (_apps is { Count: 0 })
            _list.Controls.Add(new SectionHeader(Glyphs.Info, "None of WinUtil's apps are installed") { Width = _width });
        foreach (var app in _apps ?? [])
        {
            var row = new AppRow(app, _selected.Contains(app.App.Key)) { Width = _width };
            row.Click += (_, _) =>
            {
                if (!_selected.Remove(app.App.Key)) _selected.Add(app.App.Key);
                row.Selected = _selected.Contains(app.App.Key);
                RenderButtons();
            };
            _tips.SetToolTip(row, $"{app.App.Description}\nwinget id: {app.App.WingetId}");
            _list.Controls.Add(row);
        }
        _list.ResumeLayout();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _tips.Dispose(); _winutil = null; }
        base.Dispose(disposing);
    }
}

/// <summary>One app: tick box · name · installed version · newer version or "Latest".</summary>
internal sealed class AppRow : UiControl
{
    private bool _selected;

    public AppRow(InstalledApp app, bool selected)
    {
        App = app;
        _selected = selected;
        Height = 32;
        Margin = new Padding(0, 1, 0, 1);
    }

    public InstalledApp App { get; }

    public bool Selected { get => _selected; set { _selected = value; Invalidate(); } }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        if (Hover) DrawBox(g, Inner, fill: Theme.SurfaceHover);
        int pad = (int)S(10), box = (int)S(16), statusW = (int)S(150), versionW = (int)S(150);

        var tick = new RectangleF(pad, (Height - box) / 2f, box, box);
        using (var path = Rounded(tick, S(4)))
        {
            if (_selected) { using var b = new SolidBrush(Theme.Accent); g.FillPath(b, path); }
            else { using var pen = new Pen(Theme.TextDim, S(1.2f)); g.DrawPath(pen, path); }
        }
        if (_selected)
            DrawText(g, Glyphs.Check, Glyphs.Font(7.5f), Rectangle.Round(tick), Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

        var nameX = pad + box + (int)S(10);
        var nameW = Width - nameX - versionW - statusW - pad;
        DrawText(g, App.App.Name, Font, new Rectangle(nameX, 0, nameW, Height), Theme.Text, TextFormatFlags.VerticalCenter);
        DrawText(g, App.Version, Font, new Rectangle(nameX + nameW, 0, versionW, Height), Theme.TextDim, TextFormatFlags.VerticalCenter);

        var (glyph, text, color) = App.Available is { } newer
            ? (Glyphs.ArrowUp, newer, Theme.Warn)
            : (Glyphs.Check, "Latest", Theme.Good);
        var right = Width - pad;
        var textW = Math.Min(statusW - (int)S(20), TextRenderer.MeasureText(g, text, Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + 2);
        DrawText(g, text, Font, new Rectangle(right - textW, 0, textW, Height), color, TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
        DrawText(g, glyph, Glyphs.Font(9f), new Rectangle(right - textW - (int)S(20), 0, (int)S(16), Height), color, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Space or Keys.Enter) OnClick(EventArgs.Empty);
        base.OnKeyDown(e);
    }
}
