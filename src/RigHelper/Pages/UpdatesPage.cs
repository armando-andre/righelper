using System.Diagnostics;
using System.Globalization;
using RigHelper.Updates;

namespace RigHelper.Pages;

/// <summary>Installed drivers/firmware and whether something newer exists.</summary>
internal sealed class UpdatesPage : UserControl
{
    private static readonly Color Good = Color.FromArgb(52, 199, 89);
    private static readonly Color Warn = Color.FromArgb(255, 159, 10);
    private static readonly Color Bad = Color.FromArgb(255, 69, 58);

    private readonly UpdateService _service;
    private readonly Label _status = new() { AutoSize = true, Location = new Point(2, 40), Tag = Theme.Dim };
    private readonly Button _checkButton = new() { Text = "Check now", FlatStyle = FlatStyle.Flat, Size = new Size(100, 30), Anchor = AnchorStyles.Top | AnchorStyles.Right, Cursor = Cursors.Hand };
    private readonly FlowLayoutPanel _list = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
    private readonly ToolTip _tips = new();

    public UpdatesPage(UpdateService service)
    {
        _service = service;
        var header = new Panel { Dock = DockStyle.Top, Height = 70 };
        header.Controls.Add(new Label { Text = "Updates", AutoSize = true, Font = new Font("Segoe UI Semibold", 16f), Location = new Point(0, 0) });
        header.Controls.Add(_status);
        _checkButton.FlatAppearance.BorderSize = 0;
        _checkButton.Click += async (_, _) => await _service.CheckNowAsync();
        header.Controls.Add(_checkButton);
        header.Resize += (_, _) => _checkButton.Location = new Point(header.Width - _checkButton.Width - 2, 4);

        Controls.Add(_list);
        Controls.Add(header);
        _service.Changed += Render;
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        Render();
        if (_service.Latest is null && !_service.IsChecking) _ = _service.CheckNowAsync();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _service.Changed -= Render; _tips.Dispose(); }
        base.Dispose(disposing);
    }

    private void Render()
    {
        if (IsDisposed) return;
        _checkButton.Enabled = !_service.IsChecking;
        _checkButton.BackColor = Theme.Accent;
        _checkButton.ForeColor = Color.White;

        var report = _service.Latest;
        _status.ForeColor = Theme.TextDim;
        _status.Text = _service.IsChecking ? "Checking… (Windows Update can take ~15 s)"
            : report is null ? "Not checked yet"
            : $"Last checked {report.CheckedAt.ToLocalTime().ToString("MMM d, h:mm tt", CultureInfo.CurrentCulture)} · " +
              (report.Available.Any() ? $"{report.Available.Count()} update(s) available" : "everything known is current");

        _list.SuspendLayout();
        foreach (Control c in _list.Controls) c.Dispose();
        _list.Controls.Clear();
        if (report is not null)
        {
            foreach (var error in report.Errors) _list.Controls.Add(Line($"⚠ {error}", Bad));
            foreach (var group in report.Items.GroupBy(i => i.State == UpdateState.UpdateAvailable ? "Updates available" : GroupName(i.Kind)))
            {
                _list.Controls.Add(Line(group.Key.ToUpperInvariant(), Theme.TextDim, top: 10));
                foreach (var item in group) _list.Controls.Add(Row(item));
            }
        }
        _list.ResumeLayout();
    }

    private int RowWidth => _list.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 4;

    private Label Line(string text, Color color, int top = 2) => new()
    {
        Text = text, AutoSize = false, Width = RowWidth, Height = 20, ForeColor = color, BackColor = Theme.Background,
        Font = new Font("Segoe UI", 8f, FontStyle.Bold), Margin = new Padding(0, top, 0, 2),
    };

    private Panel Row(UpdateStatus item)
    {
        var width = RowWidth;
        var row = new Panel { Width = width, Height = 50, BackColor = Theme.Surface, Margin = new Padding(0, 0, 0, 4) };
        var name = new Label
        {
            Text = item.Name, AutoEllipsis = true, Location = new Point(10, 6), Size = new Size(width - 120, 18),
            ForeColor = Theme.Text, Font = new Font("Segoe UI Semibold", 9f),
        };
        var detail = new Label
        {
            Text = item.Latest is null || item.State is UpdateState.UpToDate ? $"Installed {item.Installed}" : $"{item.Installed}  →  {item.Latest}",
            AutoEllipsis = true, Location = new Point(10, 26), Size = new Size(width - 120, 18), ForeColor = Theme.TextDim,
        };
        var (stateText, stateColor) = item.State switch
        {
            UpdateState.UpdateAvailable => ("Update available", Warn),
            UpdateState.UpToDate => ("Up to date", Good),
            UpdateState.CheckManually => ("Check manually", Theme.TextDim),
            UpdateState.NoneOffered => ("No update offered", Theme.TextDim),
            _ => ("Error", Bad),
        };
        var state = new Label
        {
            Text = stateText, TextAlign = ContentAlignment.MiddleRight, Location = new Point(width - 112, 6), Size = new Size(104, 18), ForeColor = stateColor,
        };
        row.Controls.AddRange([name, detail, state]);

        if (item.Url is { } url)
        {
            var link = new LinkLabel
            {
                Text = item.State == UpdateState.UpdateAvailable ? "Get it" : "Open page", TextAlign = ContentAlignment.MiddleRight,
                Location = new Point(width - 112, 26), Size = new Size(104, 18), LinkColor = Theme.Accent, ActiveLinkColor = Color.White,
                LinkBehavior = LinkBehavior.HoverUnderline,
            };
            link.LinkClicked += (_, _) => Open(url);
            row.Controls.Add(link);
        }

        var tip = $"Source: {item.Source}" + (item.Note is null ? "" : $"\n{item.Note}");
        foreach (Control c in row.Controls) _tips.SetToolTip(c, tip);
        _tips.SetToolTip(row, tip);
        return row;
    }

    private static string GroupName(ComponentKind kind) => kind switch
    {
        ComponentKind.Graphics => "Graphics",
        ComponentKind.Bios => "Motherboard",
        ComponentKind.Chipset => "Chipset",
        ComponentKind.Storage => "Storage",
        ComponentKind.Audio => "Audio",
        ComponentKind.Network => "Network",
        ComponentKind.Bluetooth => "Bluetooth",
        ComponentKind.Peripheral => "Peripherals",
        ComponentKind.Monitor => "Monitors",
        _ => "Apps",
    };

    private static void Open(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { Core.Log.Warn($"Could not open {url}: {ex.Message}"); }
    }
}
