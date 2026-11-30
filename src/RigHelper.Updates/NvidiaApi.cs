using System.Text.Json;
using System.Xml.Linq;

namespace RigHelper.Updates;

public sealed record NvidiaDriver(string Version, string Name, string ReleaseDate, string? DetailsUrl);

/// <summary>Parsers for NVIDIA's public driver-lookup responses (the ones nvidia.com/Download uses).</summary>
public static class NvidiaApi
{
    public const string LookupUrl = "https://www.nvidia.com/Download/API/lookupValueSearch.aspx";
    public const string DriverUrl = "https://gfwsl.geforce.com/services_toolkit/services/com/nvidia/services/AjaxDriverService.php";
    public const int GeForceProductType = 1;

    /// <summary>Parses a lookupValueSearch XML reply into (name, value) pairs.</summary>
    public static IReadOnlyList<(string Name, int Value)> ParseLookup(string xml) =>
        XDocument.Parse(xml).Descendants("LookupValue")
            .Select(e => (Name: (string?)e.Element("Name") ?? "", Text: (string?)e.Element("Value") ?? ""))
            .Where(x => int.TryParse(x.Text, out _))
            .Select(x => (x.Name.Trim(), int.Parse(x.Text, System.Globalization.CultureInfo.InvariantCulture)))
            .ToList();

    public static string DriverQuery(int seriesId, int productId, int osId) =>
        $"{DriverUrl}?func=DriverManualLookup&psid={seriesId}&pfid={productId}&osID={osId}" +
        "&languageCode=1033&isWHQL=1&dch=1&upCRD=0&sort1=0&numberOfResults=1";

    public static NvidiaDriver? ParseDriver(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("IDS", out var ids) || ids.ValueKind != JsonValueKind.Array || ids.GetArrayLength() == 0)
            return null;
        var info = ids[0].GetProperty("downloadInfo");
        string Get(string name) => info.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
        var version = Get("Version");
        if (version.Length == 0) return null;
        var details = Get("DetailsURL");
        return new NvidiaDriver(version, Uri.UnescapeDataString(Get("Name")), Get("ReleaseDateTime"), details.Length > 0 ? details : null);
    }
}
