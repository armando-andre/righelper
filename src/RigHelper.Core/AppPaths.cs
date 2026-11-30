namespace RigHelper.Core;

/// <summary>Where RigHelper keeps its files. Nothing is written next to the exe.</summary>
public static class AppPaths
{
    public static string SettingsDir { get; set; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RigHelper");

    public static string LogDir { get; set; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RigHelper", "logs");

    public static string SettingsFile => Path.Combine(SettingsDir, "settings.json");
}
