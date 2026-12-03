using RigHelper.Core;

namespace RigHelper.Updates.WinUtil;

/// <summary>The WinUtil script as downloaded, and the catalogs read from it.</summary>
public sealed record WinUtilDownload(string Text, WinUtilCatalog Catalog);

/// <summary>
/// Downloads the latest release of Chris Titus Tech's WinUtil (the same file <c>irm https://christitus.com/win</c> runs).
/// A copy is cached in <c>%LOCALAPPDATA%\RigHelper\winutil</c> for reading the app catalog; anything that runs uses the
/// text in memory, so the catalog RigHelper checked and the script it runs are the same version.
/// </summary>
public static class WinUtilScript
{
    public const string Url = "https://christitus.com/win";

    public static string CacheDir => Path.Combine(Path.GetDirectoryName(AppPaths.LogDir)!, "winutil");
    private static string CacheFile => Path.Combine(CacheDir, "winutil.ps1");

    /// <summary>Returns the cached script if it is younger than <paramref name="maxAge"/>, otherwise downloads it.</summary>
    public static async Task<WinUtilDownload> GetAsync(HttpClient http, TimeSpan maxAge, CancellationToken ct = default)
    {
        var cached = new FileInfo(CacheFile);
        if (cached.Exists && DateTime.UtcNow - cached.LastWriteTimeUtc < maxAge)
        {
            try
            {
                var old = await File.ReadAllTextAsync(CacheFile, ct);
                return new WinUtilDownload(old, WinUtilCatalog.Parse(old));
            }
            catch (FormatException) { /* damaged copy: download again */ }
            catch (System.Text.Json.JsonException) { }
        }

        // christitus.com/win redirects to github.com/ChrisTitusTech/winutil/releases/latest/download/winutil.ps1.
        var text = await http.GetStringAsync(Url, ct);
        var catalog = WinUtilCatalog.Parse(text); // throws before anything is saved if this isn't WinUtil
        Log.Info($"WinUtil {catalog.Version} downloaded ({text.Length / 1024} KB)");

        try
        {
            Directory.CreateDirectory(CacheDir);
            await File.WriteAllTextAsync(CacheFile, text, ct);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Warn($"Could not cache WinUtil: {ex.Message}"); }
        return new WinUtilDownload(text, catalog);
    }
}
