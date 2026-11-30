namespace RigHelper.Ui;

internal static class UiLayout
{
    /// <summary>A row of equally wide controls.</summary>
    public static TableLayoutPanel Row(int width, params Control[] items)
    {
        var row = new TableLayoutPanel
        {
            ColumnCount = items.Length,
            RowCount = 1,
            Width = width,
            Height = items.Max(i => i.Height) + 6,
            Margin = new Padding(0),
            Padding = new Padding(0),
            BackColor = Theme.Background,
        };
        foreach (var item in items)
        {
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / items.Length));
            item.Dock = DockStyle.Fill;
            row.Controls.Add(item);
        }
        return row;
    }

    public static Control Gap(int height) => new Panel { Height = height, Width = 1, Margin = new Padding(0), BackColor = Theme.Background };
}
