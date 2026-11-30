namespace RigHelper.Pages;

/// <summary>Temporary page shown until a section's milestone is built.</summary>
internal sealed class PlaceholderPage : UserControl
{
    public PlaceholderPage(string title, string description, string status)
    {
        var layout = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        layout.Controls.Add(new Label { Text = title, AutoSize = true, Font = new Font("Segoe UI Semibold", 16f) });
        layout.Controls.Add(new Label { Text = description, AutoSize = true, Margin = new Padding(3, 8, 3, 3) });
        layout.Controls.Add(new Label { Text = status, AutoSize = true, Tag = Theme.Dim, Margin = new Padding(3, 16, 3, 3) });
        Controls.Add(layout);
    }
}
