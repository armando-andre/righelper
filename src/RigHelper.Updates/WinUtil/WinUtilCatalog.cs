using System.Text.Json;
using System.Text.RegularExpressions;

namespace RigHelper.Updates.WinUtil;

/// <summary>An app from WinUtil's Install tab.</summary>
/// <param name="Key">Preset key, e.g. "WPFInstallsteam".</param>
/// <param name="WingetId">The winget package id WinUtil installs ("" when the app has no winget package).</param>
public sealed record WinUtilApp(string Key, string Name, string Category, string WingetId, string Description);

/// <summary>A tweak, toggle or AppX entry from WinUtil's Tweaks tab.</summary>
public sealed record WinUtilEntry(string Key, string Name, string Type);

/// <summary>
/// The catalogs embedded in WinUtil's compiled <c>winutil.ps1</c> (applications, tweaks, appx). They are read from the
/// exact script that will run, so a key RigHelper asks for is checked against that version before WinUtil sees it:
/// WinUtil rejects a whole config when one key is unknown.
/// </summary>
public sealed partial class WinUtilCatalog
{
    public required string Version { get; init; }
    public required IReadOnlyList<WinUtilApp> Apps { get; init; }
    public required IReadOnlyDictionary<string, WinUtilEntry> Tweaks { get; init; }
    public required IReadOnlyDictionary<string, WinUtilEntry> Appx { get; init; }

    public bool Has(string key) => Tweaks.ContainsKey(key) || Appx.ContainsKey(key) || Apps.Any(a => a.Key == key);

    public static WinUtilCatalog Parse(string script)
    {
        var version = VersionRegex().Match(script);
        using var apps = Block(script, "applications");
        using var tweaks = Block(script, "tweaks");
        using var appx = Block(script, "appx");

        return new WinUtilCatalog
        {
            Version = version.Success ? version.Groups[1].Value : "unknown",
            Apps = apps.RootElement.EnumerateObject().Select(p => new WinUtilApp(
                    p.Name,
                    Str(p.Value, "content") ?? p.Name,
                    Str(p.Value, "category") ?? "",
                    WingetId(Str(p.Value, "winget")),
                    Str(p.Value, "description") ?? ""))
                .ToList(),
            Tweaks = tweaks.RootElement.EnumerateObject().ToDictionary(p => p.Name,
                p => new WinUtilEntry(p.Name, Str(p.Value, "Content") ?? p.Name, Str(p.Value, "Type") ?? "CheckBox")),
            Appx = appx.RootElement.EnumerateObject().ToDictionary(p => p.Name,
                p => new WinUtilEntry(p.Name, Str(p.Value, "Content") ?? p.Name, "Appx")),
        };
    }

    /// <summary>WinUtil's own rule: the last id in a ";" list, without an "msstore:" prefix; "na" means none.</summary>
    public static string WingetId(string? field)
    {
        if (string.IsNullOrWhiteSpace(field)) return "";
        var id = field.Split(';')[^1].Trim();
        if (id.StartsWith("msstore:", StringComparison.OrdinalIgnoreCase)) id = id["msstore:".Length..];
        return id.Equals("na", StringComparison.OrdinalIgnoreCase) ? "" : id;
    }

    private static JsonDocument Block(string script, string name)
    {
        // $sync.configs.<name> = @'
        // { ...json... }
        // '@
        var m = Regex.Match(script, $@"\$sync\.configs\.{name} = @'\r?\n(.*?)\r?\n'@", RegexOptions.Singleline | RegexOptions.CultureInvariant);
        if (!m.Success) throw new FormatException($"WinUtil script has no '{name}' catalog. Its format may have changed.");
        return JsonDocument.Parse(m.Groups[1].Value);
    }

    private static string? Str(JsonElement e, string name)
    {
        foreach (var p in e.EnumerateObject())
            if (p.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && p.Value.ValueKind == JsonValueKind.String) return p.Value.GetString();
        return null;
    }

    [GeneratedRegex(@"^\$sync\.version = ""([^""]+)""", RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex VersionRegex();
}
