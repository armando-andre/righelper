using System.Runtime.InteropServices;

namespace RigHelper;

/// <summary>shadcn-like "zinc" dark palette with a blue accent (G-Helper style selection ring).</summary>
internal static class Theme
{
    public static readonly Color Background = Color.FromArgb(0x0C, 0x0C, 0x0E);
    public static readonly Color Surface = Color.FromArgb(0x18, 0x18, 0x1B);      // zinc-900
    public static readonly Color SurfaceHover = Color.FromArgb(0x27, 0x27, 0x2A); // zinc-800
    public static readonly Color Border = Color.FromArgb(0x2E, 0x2E, 0x33);
    public static readonly Color Text = Color.FromArgb(0xFA, 0xFA, 0xFA);
    public static readonly Color TextDim = Color.FromArgb(0xA1, 0xA1, 0xAA);      // zinc-400
    public static readonly Color TextDisabled = Color.FromArgb(0x52, 0x52, 0x5B); // zinc-600
    public static readonly Color Accent = Color.FromArgb(0x3B, 0x82, 0xF6);       // blue-500
    public static readonly Color Good = Color.FromArgb(0x22, 0xC5, 0x5E);
    public static readonly Color Warn = Color.FromArgb(0xF5, 0x9E, 0x0B);
    public static readonly Color Bad = Color.FromArgb(0xEF, 0x44, 0x44);

    public static readonly Font Body = new("Segoe UI", 9f);
    public static readonly Font Strong = new("Segoe UI Semibold", 9.5f);
    public static readonly Font Small = new("Segoe UI", 8f);

    /// <summary>Put this in a control's Tag to draw its text dimmed.</summary>
    public const string Dim = "dim";

    public static void Apply(Control root)
    {
        if (root is Ui.UiControl) return; // owner-drawn controls paint themselves
        root.BackColor = Background;
        root.ForeColor = Dim.Equals(root.Tag) ? TextDim : Text;
        foreach (Control child in root.Controls) Apply(child);
    }

    public static void Apply(ToolStrip strip)
    {
        strip.Renderer = new ToolStripProfessionalRenderer(new DarkColors()) { RoundedEdges = false };
        strip.BackColor = Surface;
        strip.ForeColor = Text;
        strip.Font = Body;
    }

    /// <summary>Asks Windows 11 for a dark title bar and rounded corners.</summary>
    public static void StyleWindow(IntPtr hwnd)
    {
        int on = 1, round = 2, caption = ColorTranslator.ToWin32(Background);
        _ = DwmSetWindowAttribute(hwnd, 20, ref on, sizeof(int));      // DWMWA_USE_IMMERSIVE_DARK_MODE
        _ = DwmSetWindowAttribute(hwnd, 33, ref round, sizeof(int));   // DWMWA_WINDOW_CORNER_PREFERENCE = round
        _ = DwmSetWindowAttribute(hwnd, 35, ref caption, sizeof(int)); // DWMWA_CAPTION_COLOR
    }

    /// <summary>Dark scrollbars for scrollable panels (Windows 11 "DarkMode_Explorer" theme).</summary>
    public static void DarkScrollbars(Control control) =>
        control.HandleCreated += (_, _) => _ = SetWindowTheme(control.Handle, "DarkMode_Explorer", null);

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr hwnd, string appName, string? idList);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    private sealed class DarkColors : ProfessionalColorTable
    {
        public override Color MenuItemSelected => SurfaceHover;
        public override Color MenuItemBorder => SurfaceHover;
        public override Color MenuBorder => Border;
        public override Color ToolStripDropDownBackground => Surface;
        public override Color ImageMarginGradientBegin => Surface;
        public override Color ImageMarginGradientMiddle => Surface;
        public override Color ImageMarginGradientEnd => Surface;
        public override Color SeparatorDark => Border;
        public override Color SeparatorLight => Surface;
        public override Color CheckBackground => SurfaceHover;
        public override Color CheckSelectedBackground => SurfaceHover;
        public override Color CheckPressedBackground => SurfaceHover;
    }
}
