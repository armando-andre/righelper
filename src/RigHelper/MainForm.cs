using RigHelper.Core;
using RigHelper.Pages;

namespace RigHelper;

/// <summary>The compact window: a row of section buttons on top, the selected section below.</summary>
internal sealed class MainForm : Form
{
    private static readonly string[] Sections = ["Lighting", "Cooling", "Mouse", "Updates"];

    private readonly AppSettings _settings;
    private readonly UpdateService _updates;
    private readonly Panel _content = new() { Dock = DockStyle.Fill, Padding = new Padding(16) };
    private readonly Dictionary<string, Button> _navButtons = [];
    private readonly Dictionary<string, Control> _pages = [];

    public MainForm(AppSettings settings, UpdateService updates)
    {
        _settings = settings;
        _updates = updates;
        Text = "RigHelper";
        Icon = IconFactory.AppIcon;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        ShowInTaskbar = true;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(440, 560);

        var nav = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 52,
            ColumnCount = Sections.Length,
            Padding = new Padding(12, 10, 12, 4),
        };
        foreach (var name in Sections)
        {
            nav.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / Sections.Length));
            var button = NavButton(name);
            _navButtons[name] = button;
            nav.Controls.Add(button);
        }

        Controls.Add(_content);
        Controls.Add(nav);
        Theme.Apply(this);
        Select(Sections.Contains(settings.LastTab) ? settings.LastTab : Sections[0]);
    }

    public void ShowSection(string name)
    {
        if (Sections.Contains(name)) Select(name);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.UseDarkTitleBar(Handle);
    }

    /// <summary>Bottom-right corner of the screen, above the taskbar (where the tray is).</summary>
    public void PlaceNearTray()
    {
        var area = Screen.PrimaryScreen?.WorkingArea ?? Screen.FromControl(this).WorkingArea;
        Location = new Point(area.Right - Width - 12, area.Bottom - Height - 12);
    }

    private Button NavButton(string name)
    {
        var button = new Button
        {
            Text = name,
            Dock = DockStyle.Fill,
            FlatStyle = FlatStyle.Flat,
            Margin = new Padding(3),
            Cursor = Cursors.Hand,
        };
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = Theme.SurfaceHover;
        button.Click += (_, _) => Select(name);
        return button;
    }

    private void Select(string name)
    {
        foreach (var (key, button) in _navButtons)
        {
            var active = key == name;
            button.BackColor = active ? Theme.Accent : Theme.Surface;
            button.ForeColor = active ? Color.White : Theme.Text;
        }

        if (!_pages.TryGetValue(name, out var page))
        {
            page = CreatePage(name);
            page.Dock = DockStyle.Fill;
            Theme.Apply(page);
            _pages[name] = page;
        }
        _content.Controls.Clear();
        _content.Controls.Add(page);
        _settings.LastTab = name;
    }

    private Control CreatePage(string name) => name switch
    {
        "Lighting" => new PlaceholderPage("Lighting", "Keyboard, mouse, cooler and motherboard RGB.", "Coming in milestone M4."),
        "Cooling" => new PlaceholderPage("Cooling", "Temperatures, fan curves and the cooler screen.", "Sensors arrive in M2, fan control in M6."),
        "Mouse" => new PlaceholderPage("Mouse", "Pointer speed, DPI and polling rate.", "Coming in milestone M7."),
        "Updates" => new UpdatesPage(_updates),
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, null),
    };
}
