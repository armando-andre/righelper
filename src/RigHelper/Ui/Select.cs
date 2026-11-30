namespace RigHelper.Ui;

/// <summary>Dropdown "select": shows the current choice and opens a themed menu of options.</summary>
internal sealed class Select : UiControl
{
    private readonly List<string> _items = [];
    private int _index = -1;

    public Select(params string[] items)
    {
        _items.AddRange(items);
        if (_items.Count > 0) _index = 0;
        Height = 30;
        Dock = DockStyle.Fill;
    }

    public int SelectedIndex
    {
        get => _index;
        set
        {
            if (value == _index || value < -1 || value >= _items.Count) return;
            _index = value;
            Invalidate();
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public string? SelectedItem => _index >= 0 ? _items[_index] : null;
    public event EventHandler? SelectedIndexChanged;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        DrawBox(g, Inner);
        var pad = (int)S(10);
        DrawText(g, SelectedItem ?? "", Font, new Rectangle(pad, 0, Width - pad * 3, Height), Fg, TextFormatFlags.VerticalCenter);
        DrawText(g, Glyphs.ChevronDown, Glyphs.Font(7f), new Rectangle(Width - pad * 2, 0, pad, Height), FgDim, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        if (!Enabled || _items.Count == 0) return;
        var menu = new ContextMenuStrip { ShowCheckMargin = true, ShowImageMargin = false };
        Theme.Apply(menu);
        for (var i = 0; i < _items.Count; i++)
        {
            var index = i;
            var item = new ToolStripMenuItem(_items[i]) { Checked = i == _index, ForeColor = Theme.Text };
            item.Click += (_, _) => SelectedIndex = index;
            menu.Items.Add(item);
        }
        menu.Closed += (_, _) => BeginInvoke(menu.Dispose);
        menu.MinimumSize = new Size(Width, 0);
        menu.Show(this, new Point(0, Height + 2));
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Space or Keys.Enter) OnClick(EventArgs.Empty);
        base.OnKeyDown(e);
    }
}
