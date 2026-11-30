using System.Text.Json;

namespace RigHelper.Core;

/// <summary>Loads and saves <see cref="AppSettings"/>. A missing or broken file never stops the app.</summary>
public static class SettingsStore
{
    public static AppSettings Load(string? path = null)
    {
        path ??= AppPaths.SettingsFile;
        if (!File.Exists(path)) return new AppSettings();
        try
        {
            using var stream = File.OpenRead(path);
            return JsonSerializer.Deserialize(stream, SettingsJsonContext.Default.AppSettings) ?? new AppSettings();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            // Keep the broken file for inspection and start with defaults.
            Log.Warn($"Settings file unreadable ({ex.Message}); using defaults. Copy kept as settings.json.bad");
            TryCopy(path, path + ".bad");
            return new AppSettings();
        }
    }

    /// <summary>Writes to a temp file first, then swaps it in, so a crash mid-save can't corrupt settings.</summary>
    public static void Save(AppSettings settings, string? path = null)
    {
        path ??= AppPaths.SettingsFile;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        File.WriteAllBytes(tmp, JsonSerializer.SerializeToUtf8Bytes(settings, SettingsJsonContext.Default.AppSettings));
        File.Move(tmp, path, overwrite: true);
    }

    private static void TryCopy(string from, string to)
    {
        try { File.Copy(from, to, overwrite: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}
