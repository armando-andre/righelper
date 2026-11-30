using RigHelper.Core;

namespace RigHelper.Updates;

/// <summary>
/// ADATA SSD firmware check, the same request ADATA's SSD Toolbox 6.2.3 makes (learned by decompiling it,
/// SSDToolBox.Api.FwVersionRequest / SSDUtils.CheckFwUpdate):
/// GET https://webapi2.adata.com/ssd_api/ssdFwUpdate?SSD_Serial_Number=…&amp;SSD_Inside_Firmware=…
/// Reply "Y!Y002!&lt;download url&gt;" = newer firmware (a zip with ADATA's updater); F00x/M00x = already latest.
/// Sends the serial number only when the user allowed it (<see cref="UpdateSettings.AdataFirmwareCheck"/>).
/// Unlike the Toolbox, certificate checking stays on.
/// </summary>
public sealed class AdataFirmwareProvider(HttpClient http, UpdateSettings settings) : IUpdateProvider
{
    public const string Endpoint = "https://webapi2.adata.com/ssd_api/ssdFwUpdate";

    public string Name => "ADATA";

    public async Task<IReadOnlyList<UpdateStatus>> CheckAsync(SystemInventory inventory, CancellationToken ct)
    {
        if (!settings.AdataFirmwareCheck) return [];
        var results = new List<UpdateStatus>();
        foreach (var ssd in inventory.Components.Where(c => c.Kind == ComponentKind.Storage && c.Key.StartsWith("ssd:ADATA", StringComparison.OrdinalIgnoreCase)))
        {
            if (string.IsNullOrWhiteSpace(ssd.Serial)) continue;
            var url = $"{Endpoint}?SSD_Serial_Number={Uri.EscapeDataString(ssd.Serial)}&SSD_Inside_Firmware={Uri.EscapeDataString(ssd.Version)}";
            var reply = await http.GetStringAsync(url, ct);
            var answer = Parse(reply);
            Log.Info($"ADATA firmware check for {ssd.Name}: {answer.Code}"); // never log the serial
            results.Add(answer.Kind switch
            {
                AdataAnswerKind.Newer => new(ssd.Key, ssd.Kind, ssd.Name, ssd.Version, answer.FileName ?? "newer firmware", UpdateState.UpdateAvailable, Name,
                    Url: answer.DownloadUrl, Note: "ADATA's firmware updater (a zip). Back up first; flash with ADATA's tool."),
                AdataAnswerKind.Latest => new(ssd.Key, ssd.Kind, ssd.Name, ssd.Version, ssd.Version, UpdateState.UpToDate, Name,
                    Note: $"ADATA says this is the latest firmware ({answer.Code})."),
                _ => new(ssd.Key, ssd.Kind, ssd.Name, ssd.Version, null, UpdateState.Error, Name, Note: $"ADATA check failed ({answer.Code})"),
            });
        }
        return results;
    }

    public enum AdataAnswerKind { Newer, Latest, Error }

    public sealed record AdataAnswer(AdataAnswerKind Kind, string Code, string? DownloadUrl, string? FileName);

    /// <summary>Parses "flag!code!payload". A download link is only accepted on an https adata.com host.</summary>
    public static AdataAnswer Parse(string reply)
    {
        var parts = reply.Trim().Split('!');
        var code = parts.Length > 1 ? parts[1].Trim() : "unknown reply";
        if (parts.Length >= 3 && parts[0] == "Y" && code == "Y002")
        {
            if (Uri.TryCreate(parts[2].Trim(), UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps &&
                (uri.Host.Equals("adata.com", StringComparison.OrdinalIgnoreCase) || uri.Host.EndsWith(".adata.com", StringComparison.OrdinalIgnoreCase)))
                return new(AdataAnswerKind.Newer, code, uri.AbsoluteUri, Path.GetFileName(uri.AbsolutePath));
            return new(AdataAnswerKind.Error, code + " (unexpected download host)", null, null);
        }
        return code.StartsWith('F') || code.StartsWith('M')
            ? new(AdataAnswerKind.Latest, code, null, null)
            : new(AdataAnswerKind.Error, code, null, null);
    }
}
