namespace RigHelper.Updates;

/// <summary>
/// Items whose vendors offer no public version feed (and block automated requests).
/// The app shows the installed version and a button that opens the official page.
/// </summary>
public sealed class ManualLinksProvider : IUpdateProvider
{
    public string Name => "Official page";

    private static readonly Dictionary<string, string> BoardPages = new(StringComparer.OrdinalIgnoreCase)
    {
        // OEM board "B650M C V3-Y1" uses the Rev 1.1 BIOS line (project 8ARPL291), confirmed 2026-11-30.
        ["B650M C V3-Y1"] = "https://www.gigabyte.com/Motherboard/B650M-C-V3-rev-11/support#support-dl-bios",
    };

    public Task<IReadOnlyList<UpdateStatus>> CheckAsync(SystemInventory inventory, CancellationToken ct)
    {
        var results = new List<UpdateStatus>();
        foreach (var c in inventory.Components)
        {
            string? url = c.Key switch
            {
                "bios" => inventory.BoardProduct is { } b && BoardPages.TryGetValue(b, out var page) ? page : "https://www.gigabyte.com/Support",
                "chipset:amd" => "https://www.amd.com/en/support/download/drivers.html",
                _ when c.Key.StartsWith("ssd:ADATA", StringComparison.OrdinalIgnoreCase) => "https://www.adata.com/us/support/",
                _ when c.Kind == ComponentKind.Peripheral && c.Vendor == "iBUYPOWER" => "https://www.ibuypower.com/support/driver-downloads",
                _ when c.Kind == ComponentKind.Graphics && c.Vendor.Contains("Advanced Micro", StringComparison.OrdinalIgnoreCase) => "https://www.amd.com/en/support/download/drivers.html",
                _ => null,
            };
            if (url is not null)
                results.Add(new(c.Key, c.Kind, c.Name, c.Version, null, UpdateState.CheckManually, Name, Url: url));
        }
        return Task.FromResult<IReadOnlyList<UpdateStatus>>(results);
    }
}
