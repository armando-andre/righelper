namespace RigHelper.Ui;

/// <summary>Icons from Windows 11's "Segoe Fluent Icons" font (code points checked on a rendered contact sheet).</summary>
internal static class Glyphs
{
    public const string GaugeLow = "", GaugeMid = "", GaugeHigh = "";
    public const string Leaf = "", Flame = "", Sliders = "";
    public const string Chip = "", Thermometer = "", Monitor = "", Gamepad = "";
    public const string Palette = "", Sun = "", Bulb = "";
    public const string Keyboard = "", Mouse = "", Board = "", Block = "";
    public const string Download = "", Power = "", Settings = "", Refresh = "";
    public const string Check = "", Warning = "", Info = "", Open = "";
    public const string ArrowUp = "", Shield = "", ChevronDown = "", Close = "";
    public const string Wifi = "", Bluetooth = "", Speaker = "", Save = "", Apps = "";
    public const string Pulse = "", Clock = "", Sync = "", Bolt = "\uE945";

    private static readonly Dictionary<float, Font> Cache = [];

    public static Font Font(float points)
    {
        if (!Cache.TryGetValue(points, out var f))
        {
            f = new Font("Segoe Fluent Icons", points);
            if (f.Name != "Segoe Fluent Icons") { f.Dispose(); f = new Font("Segoe MDL2 Assets", points); }
            Cache[points] = f;
        }
        return f;
    }
}
