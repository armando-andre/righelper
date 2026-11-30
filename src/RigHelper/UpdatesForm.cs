using System.Diagnostics;
using System.Globalization;
using RigHelper.Ui;
using RigHelper.Updates;

namespace RigHelper;

/// <summary>"Drivers &amp; Updates" window: one row per driver/firmware/app, grouped, with a colored status column.</summary>
internal sealed class UpdatesForm : Form
{
    private const int ListWidth = 600;

    private readonly UpdateService _service;
    private readonly SectionHeader _header = new(Glyphs.Download, "Drivers & Updates") { Width = ListWidth - 44 };
    private readonly PillButton _refresh = new(Glyphs.Refresh, "", ButtonStyle.Ghost) { Width = 36, Dock = DockStyle.None };
    private readonly FlowLayoutPanel _list = new()
    {
        FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true,
        Width = ListWidth + SystemInformation.VerticalScrollBarWidth + 4, Height = 520, Margin = new Padding(0), BackColor = Theme.Background,
    };
    private readonly ToolTip _tips = new() { InitialDelay = 300 };

    public UpdatesForm(UpdateService service)
    {
        _service = service;
        Text = "RigHelper — Drivers & Updates";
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

        var stack = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Padding = new Padding(14, 8, 8, 12), BackColor = Theme.Background,
        };
        stack.Controls.Add(top);
        stack.Controls.Add(_list);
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

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (_service.Latest is null && !_service.IsChecking) _ = _service.CheckNowAsync();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // Keep the window for next time; just hide it.
        if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); }
        base.OnFormClosing(e);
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
                    var row = new UpdateRow(item) { Width = ListWidth };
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

/// <summary>One line: name · installed version · status (icon + short text, colored).</summary>
internal sealed class UpdateRow : UiControl
{
    private readonly UpdateStatus _item;

    public UpdateRow(UpdateStatus item)
    {
        _item = item;
        Height = 32;
        Margin = new Padding(0, 1, 0, 1);
        Cursor = item.Url is null ? Cursors.Default : Cursors.Hand;
        Tip = $"Source: {item.Source}" + (item.Note is null ? "" : $"\n{item.Note}") + (item.Url is null ? "" : "\nClick to open");
    }

    public string Tip { get; }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        if (Hover && _item.Url is not null) DrawBox(g, Inner, fill: Theme.SurfaceHover);
        else if (Hover) DrawBox(g, Inner);

        int statusW = (int)S(150), versionW = (int)S(170), pad = (int)S(10);
        var nameW = Width - statusW - versionW - pad * 2;
        DrawText(g, _item.Name, Font, new Rectangle(pad, 0, nameW, Height), Theme.Text, TextFormatFlags.VerticalCenter);
        DrawText(g, _item.Installed, Font, new Rectangle(pad + nameW, 0, versionW, Height), Theme.TextDim, TextFormatFlags.VerticalCenter);

        var (glyph, text, color) = _item.State switch
        {
            UpdateState.UpdateAvailable => (Glyphs.ArrowUp, _item.Latest ?? "available", Theme.Warn),
            UpdateState.UpToDate => (Glyphs.Check, _item.Latest ?? "current", Theme.Good),
            UpdateState.CheckManually => (Glyphs.Open, "Check site", Theme.Accent),
            UpdateState.NoneOffered => ("", "—", Theme.TextDisabled),
            _ => (Glyphs.Warning, "Error", Theme.Bad),
        };
        var right = Width - pad;
        var textW = Math.Min(statusW - (int)S(20), TextRenderer.MeasureText(g, text, Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + 2);
        DrawText(g, text, Font, new Rectangle(right - textW, 0, textW, Height), color, TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
        if (glyph.Length > 0)
            DrawText(g, glyph, Glyphs.Font(9f), new Rectangle(right - textW - (int)S(20), 0, (int)S(16), Height), color, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        if (_item.Url is null) return;
        try { Process.Start(new ProcessStartInfo(_item.Url) { UseShellExecute = true }); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { Core.Log.Warn($"Could not open {_item.Url}: {ex.Message}"); }
    }
}
