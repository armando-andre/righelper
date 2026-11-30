using System.Runtime.InteropServices;

namespace RigHelper;

/// <summary>Dark, minimal palette (similar feel to G-Helper).</summary>
internal static class Theme
{
    public static readonly Color Background = Color.FromArgb(28, 28, 30);
    public static readonly Color Surface = Color.FromArgb(44, 44, 48);
    public static readonly Color SurfaceHover = Color.FromArgb(58, 58, 64);
    public static readonly Color Text = Color.FromArgb(235, 235, 240);
    public static readonly Color TextDim = Color.FromArgb(150, 150, 160);
    public static readonly Color Accent = Color.FromArgb(64, 156, 255);

    /// <summary>Put this in a control's Tag to draw its text dimmed.</summary>
    public const string Dim = "dim";

    public static void Apply(Control root)
    {
        root.BackColor = root is Button ? Surface : Background;
        root.ForeColor = Dim.Equals(root.Tag) ? TextDim : Text;
        foreach (Control child in root.Controls) Apply(child);
    }

    public static void Apply(ToolStrip strip)
    {
        strip.Renderer = new ToolStripProfessionalRenderer(new DarkColors());
        strip.BackColor = Surface;
        strip.ForeColor = Text;
    }

    /// <summary>Asks Windows 11 to draw a dark title bar for this window.</summary>
    public static void UseDarkTitleBar(IntPtr hwnd)
    {
        int on = 1;
        _ = DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkMode, ref on, sizeof(int));
    }

    private const int DwmwaUseImmersiveDarkMode = 20;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    private sealed class DarkColors : ProfessionalColorTable
    {
        public override Color MenuItemSelected => SurfaceHover;
        public override Color MenuItemBorder => SurfaceHover;
        public override Color MenuBorder => Surface;
        public override Color ToolStripDropDownBackground => Surface;
        public override Color ImageMarginGradientBegin => Surface;
        public override Color ImageMarginGradientMiddle => Surface;
        public override Color ImageMarginGradientEnd => Surface;
        public override Color SeparatorDark => SurfaceHover;
        public override Color SeparatorLight => Surface;
    }
}
