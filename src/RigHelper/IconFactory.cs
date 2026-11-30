namespace RigHelper;

/// <summary>The app icon (Assets\RigHelper.ico, rendered by RigHelper.Probe make-icon), at the right size for each use.</summary>
internal static class IconFactory
{
    private static Icon? _appIcon, _trayIcon;

    /// <summary>Window title bar / taskbar (Windows picks the best size from the multi-size icon).</summary>
    public static Icon AppIcon => _appIcon ??= Load(new Size(32, 32));

    /// <summary>Notification area: the small icon size for this screen's DPI.</summary>
    public static Icon TrayIcon => _trayIcon ??= Load(SystemInformation.SmallIconSize);

    private static Icon Load(Size size)
    {
        using var stream = typeof(IconFactory).Assembly.GetManifestResourceStream("RigHelper.ico")
                           ?? throw new InvalidOperationException("Embedded icon missing");
        return new Icon(stream, size);
    }
}
