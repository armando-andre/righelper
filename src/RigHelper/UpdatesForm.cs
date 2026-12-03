using System.Diagnostics;
using System.Globalization;
using RigHelper.Ui;
using RigHelper.Updates;

namespace RigHelper;

/// <summary>
/// "Drivers &amp; Apps" window. Drivers: one row per driver/firmware, grouped, with a colored status column.
/// Apps: WinUtil's installed apps and Install/Upgrade (<see cref="AppsView"/>).
/// </summary>
internal sealed class UpdatesForm : Form
{
    private const int ListWidth = 600;

    private readonly UpdateService _service;
    private readonly SectionHeader _header = new(Glyphs.Download, "Drivers") { Width = ListWidth - 44 };
    private readonly PillButton _refresh = new(Glyphs.Refresh, "", ButtonStyle.Ghost) { Width = 36, Dock = DockStyle.None };
    private readonly FlowLayoutPanel _list = new()
    {
        FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true,
        Width = ListWidth + SystemInformation.VerticalScrollBarWidth + 4, Height = 520, Margin = new Padding(0), BackColor = Theme.Background,
    };
    private readonly ToolTip _tips = new() { InitialDelay = 300 };
    private readonly Segmented _tabs = new((Glyphs.Chip, "Drivers"), (Glyphs.Apps, "Apps"));
    private readonly AppsView _apps;

    public UpdatesForm(UpdateService service)
    {
        _service = service;
        Text = "RigHelper — Drivers & Apps";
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

        var top = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 0, 0, 6), BackColor = Theme.Background, WrapContents = false };
        _refresh.Height = 30;
        _refresh.Click += async (_, _) => await _service.CheckNowAsync();
        _tips.SetToolTip(_refresh, "Check now");
        top.Controls.Add(_header);
        top.Controls.Add(_refresh);

        var drivers = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Margin = new Padding(0), BackColor = Theme.Background };
        drivers.Controls.Add(top);
        drivers.Controls.Add(_list);
        drivers.Controls.Add(new Legend { Width = ListWidth });

        _apps = new AppsView(service.Http, ListWidth, _list.Height) { Visible = false };
        // Same height as the drivers page, so switching tabs doesn't resize the window.
        _apps.FitHeight(drivers.GetPreferredSize(Size.Empty).Height);

        _tabs.Width = ListWidth;
        _tabs.Margin = new Padding(0, 0, 0, 8);
        // Both pages share one fixed-size area, so switching tabs never resizes the window. (Shown in an auto-sized
        // stack, both were visible for a moment while switching; the window grew to fit both and didn't shrink back.)
        var driversSize = drivers.GetPreferredSize(Size.Empty);
        var appsSize = _apps.GetPreferredSize(Size.Empty);
        var pages = new Panel
        {
            Size = new Size(Math.Max(driversSize.Width, appsSize.Width), Math.Max(driversSize.Height, appsSize.Height)),
            Margin = new Padding(0), BackColor = Theme.Background,
        };
        drivers.Location = _apps.Location = Point.Empty;
        pages.Controls.Add(drivers);
        pages.Controls.Add(_apps);

        _tabs.SelectedIndexChanged += (_, _) =>
        {
            var showApps = _tabs.SelectedIndex == 1;
            pages.SuspendLayout();
            // Hide the old page before showing the new one.
            (showApps ? (Control)drivers : _apps).Visible = false;
            (showApps ? (Control)_apps : drivers).Visible = true;
            pages.ResumeLayout();
            if (showApps) _apps.Activate();
        };

        var stack = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Padding = new Padding(14, 8, 8, 12), BackColor = Theme.Background,
        };
        stack.Controls.Add(_tabs);
        stack.Controls.Add(pages);
        Controls.Add(stack);

        Theme.DarkScrollbars(_list);
        _service.Changed += Render;
        Render();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.StyleWindow(Handle);
    }

    /// <summary>Opens on the Apps tab instead of Drivers.</summary>
    public void ShowApps() => _tabs.SelectedIndex = 1;

    public void ShowDrivers() => _tabs.SelectedIndex = 0;

    public bool AppsReady => _apps.Ready;

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (_service.Latest is null && !_service.IsChecking) _ = _service.CheckNowAsync();
    }

    private void Render()
    {
        if (IsDisposed) return;
        var report = _service.Latest;
        _refresh.Enabled = !_service.IsChecking;
        _header.Value = _service.IsChecking ? "checking…" : report is null ? "" :
            report.Available.Any() ? $"{report.Available.Count()} available" : "all current";
        _header.Detail = report is null ? "" : report.CheckedAt.ToLocalTime().ToString("MMM d, h:mm tt", CultureInfo.CurrentCulture);

        _list.SuspendLayout();
        foreach (Control c in _list.Controls) c.Dispose();
        _list.Controls.Clear();
        if (report is not null)
        {
            foreach (var error in report.Errors)
                _list.Controls.Add(new SectionHeader(Glyphs.Warning, "Problem") { Width = ListWidth, Detail = error, DetailColor = Theme.Bad });
            foreach (var group in report.Items.GroupBy(i => i.State == UpdateState.UpdateAvailable ? null : (ComponentKind?)i.Kind))
            {
                var (glyph, name) = group.Key is { } kind ? GroupInfo(kind) : (Glyphs.ArrowUp, "Updates available");
                _list.Controls.Add(new SectionHeader(glyph, name) { Width = ListWidth, Margin = new Padding(0, 8, 0, 0) });
                foreach (var item in group)
                {
                    var row = new UpdateRow(item, _service) { Width = ListWidth };
                    _tips.SetToolTip(row, row.Tip);
                    _list.Controls.Add(row);
                }
            }
        }
        _list.ResumeLayout();
    }

    private static (string Glyph, string Name) GroupInfo(ComponentKind kind) => kind switch
    {
        ComponentKind.Graphics => (Glyphs.Gamepad, "Graphics"),
        ComponentKind.Bios => (Glyphs.Board, "Motherboard"),
        ComponentKind.Chipset => (Glyphs.Chip, "Chipset"),
        ComponentKind.Storage => (Glyphs.Save, "Storage"),
        ComponentKind.Audio => (Glyphs.Speaker, "Audio"),
        ComponentKind.Network => (Glyphs.Wifi, "Network"),
        ComponentKind.Bluetooth => (Glyphs.Bluetooth, "Bluetooth"),
        ComponentKind.Peripheral => (Glyphs.Keyboard, "Peripherals"),
        ComponentKind.Monitor => (Glyphs.Monitor, "Monitors"),
        _ => (Glyphs.Apps, "Apps"),
    };

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _service.Changed -= Render; _tips.Dispose(); }
        base.Dispose(disposing);
    }
}

/// <summary>
/// One line: name · installed version · status. Click a "Check site" row to open the official page; the status
/// then turns into a "Mark latest" button. Right-click for all actions.
/// </summary>
internal sealed class UpdateRow : UiControl
{
    private readonly UpdateStatus _item;
    private readonly UpdateService _service;
    private bool _awaitingConfirm;

    public UpdateRow(UpdateStatus item, UpdateService service)
    {
        _item = item;
        _service = service;
        Height = 32;
        Margin = new Padding(0, 1, 0, 1);
        Cursor = item.Url is null ? Cursors.Default : Cursors.Hand;
        Tip = item.State switch
        {
            UpdateState.UpToDate => $"Newest version, checked with {item.Source}.",
            UpdateState.NoneOffered => "Windows Update has nothing newer for this device.",
            UpdateState.CheckManually => "This maker has no automatic version feed. Click to open the official page, then mark the version as latest.",
            UpdateState.Ignored => "Ignored.",
            UpdateState.UpdateAvailable => $"Newer version found by {item.Source}.",
            _ => $"Source: {item.Source}",
        } + (item.Note is null ? "" : $"\n{item.Note}");
    }

    public string Tip { get; }

    private int StatusWidth => (int)S(150);
    private bool InStatus(int x) => x > Width - StatusWidth - (int)S(10);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        if (Hover) DrawBox(g, Inner, fill: _item.Url is null ? Theme.Surface : Theme.SurfaceHover);

        int statusW = StatusWidth, versionW = (int)S(170), pad = (int)S(10);
        var nameW = Width - statusW - versionW - pad * 2;
        DrawText(g, _item.Name, Font, new Rectangle(pad, 0, nameW, Height), Theme.Text, TextFormatFlags.VerticalCenter);
        DrawText(g, _item.Installed, Font, new Rectangle(pad + nameW, 0, versionW, Height), Theme.TextDim, TextFormatFlags.VerticalCenter);

        if (_awaitingConfirm)
        {
            var pill = new RectangleF(Width - pad - S(112), S(4), S(112), Height - S(8));
            using (var path = Rounded(pill, S(6)))
            using (var b = new SolidBrush(Theme.Accent))
                g.FillPath(b, path);
            DrawText(g, $"{Glyphs.Check}", Glyphs.Font(8f), new Rectangle((int)(pill.X + S(10)), 0, (int)S(14), Height), Color.White, TextFormatFlags.VerticalCenter);
            DrawText(g, "Mark latest", Font, new Rectangle((int)(pill.X + S(28)), 0, (int)S(80), Height), Color.White, TextFormatFlags.VerticalCenter);
            return;
        }

        var (glyph, text, glyphColor, textColor) = _item.State switch
        {
            UpdateState.UpdateAvailable => (Glyphs.ArrowUp, _item.Latest ?? "available", Theme.Warn, Theme.Warn),
            UpdateState.UpToDate => (Glyphs.Check, _item.Latest ?? _item.Installed, Theme.Good, Theme.Good),
            UpdateState.Confirmed => (Glyphs.Check, _item.Installed, Theme.Good, Theme.TextDim),
            UpdateState.NoneOffered => (Glyphs.Check, _item.Installed, Theme.Good, Theme.TextDim),
            UpdateState.CheckManually => (Glyphs.Open, "Check site", Theme.Accent, Theme.Accent),
            UpdateState.Ignored => (Glyphs.Block, "Ignored", Theme.TextDisabled, Theme.TextDisabled),
            _ => (Glyphs.Warning, "Error", Theme.Bad, Theme.Bad),
        };
        var right = Width - pad;
        var textW = Math.Min(statusW - (int)S(20), TextRenderer.MeasureText(g, text, Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + 2);
        DrawText(g, text, Font, new Rectangle(right - textW, 0, textW, Height), textColor, TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
        DrawText(g, glyph, Glyphs.Font(9f), new Rectangle(right - textW - (int)S(20), 0, (int)S(16), Height), glyphColor, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button == MouseButtons.Right) { ShowMenu(e.Location); return; }
        if (e.Button != MouseButtons.Left) return;
        if (_awaitingConfirm && InStatus(e.X)) { _service.Confirm(_item); return; }
        OpenPage();
        if (_item.State == UpdateState.CheckManually) { _awaitingConfirm = true; Invalidate(); }
    }

    private void ShowMenu(Point at)
    {
        var menu = new ContextMenuStrip();
        Theme.Apply(menu);
        if (_item.Url is not null) menu.Items.Add("Open official page", null, (_, _) => OpenPage());
        if (_item.State == UpdateState.CheckManually) menu.Items.Add("Mark installed version as latest", null, (_, _) => _service.Confirm(_item));
        if (_item.State == UpdateState.Confirmed) menu.Items.Add("Forget my confirmation", null, (_, _) => _service.Forget(_item));
        if (_item.State == UpdateState.Ignored) menu.Items.Add("Track this again", null, (_, _) => _service.SetIgnored(_item, false));
        else menu.Items.Add("Ignore (don't track)", null, (_, _) => _service.SetIgnored(_item, true));
        if (menu.Items.Count == 0) { menu.Dispose(); return; }
        menu.Closed += (_, _) => BeginInvoke(menu.Dispose);
        menu.Show(this, at);
    }

    private void OpenPage()
    {
        if (_item.Url is null) return;
        try { Process.Start(new ProcessStartInfo(_item.Url) { UseShellExecute = true }); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { Core.Log.Warn($"Could not open {_item.Url}: {ex.Message}"); }
    }
}

/// <summary>Tiny icon legend under the list.</summary>
internal sealed class Legend : UiControl
{
    public Legend()
    {
        Height = 30;
        Cursor = Cursors.Default;
        SetStyle(ControlStyles.Selectable, false);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        var x = (int)S(4);
        foreach (var (glyph, color, text) in new[]
                 {
                     (Glyphs.Check, Theme.Good, "Latest"),
                     (Glyphs.ArrowUp, Theme.Warn, "Update available"),
                     (Glyphs.Open, Theme.Accent, "Check maker's site"),
                 })
        {
            DrawText(g, glyph, Glyphs.Font(8f), new Rectangle(x, 0, (int)S(14), Height), color, TextFormatFlags.VerticalCenter);
            x += (int)S(18);
            var w = TextRenderer.MeasureText(g, text, Theme.Small, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
            DrawText(g, text, Theme.Small, new Rectangle(x, 0, w + 2, Height), Theme.TextDim, TextFormatFlags.VerticalCenter);
            x += w + (int)S(22);
        }
        DrawText(g, "Hover a row for details", Theme.Small, new Rectangle(0, 0, Width - (int)S(4), Height), Theme.TextDisabled, TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
    }
}
