using System.Runtime.InteropServices;

namespace RigHelper.Updates;

/// <summary>
/// Searches Windows Update for driver updates (search only, never installs) and keeps offers
/// for devices that are actually connected. Offers for old "ghost" devices are ignored.
/// </summary>
public sealed class WindowsUpdateProvider : IUpdateProvider
{
    public string Name => "Windows Update";

    public Task<IReadOnlyList<UpdateStatus>> CheckAsync(SystemInventory inventory, CancellationToken ct) =>
        Task.Run<IReadOnlyList<UpdateStatus>>(() => Check(inventory), ct);

    private List<UpdateStatus> Check(SystemInventory inventory)
    {
        var offers = Search();
        var results = new List<UpdateStatus>();

        // The NVIDIA provider is authoritative for the GeForce driver.
        foreach (var c in inventory.Components.Where(c => c.HardwareIds.Count > 0 && c.Key != "gpu:nvidia"))
        {
            var offer = offers.FirstOrDefault(o => c.HardwareIds.Contains(o.HardwareId, StringComparer.OrdinalIgnoreCase));
            results.Add(offer is null
                ? new(c.Key, c.Kind, c.Name, c.Version, null, UpdateState.NoneOffered, Name)
                : new(c.Key, c.Kind, c.Name, c.Version, offer.Version, UpdateState.UpdateAvailable, Name,
                      Url: "ms-settings:windowsupdate-optionalupdates", Note: offer.Title));
        }

        // Offers for present devices that aren't in the inventory (e.g. monitors with Microsoft generic drivers).
        foreach (var o in offers.Where(o => inventory.PresentHardwareIds.Contains(o.HardwareId)))
        {
            if (inventory.Components.Any(c => c.HardwareIds.Contains(o.HardwareId, StringComparer.OrdinalIgnoreCase))) continue;
            var name = o.Kind == ComponentKind.Monitor ? $"{o.Model} monitor driver" : o.Model;
            results.Add(new($"wu:{o.HardwareId}", o.Kind, name, "Windows generic driver", o.Version, UpdateState.UpdateAvailable, Name,
                Url: "ms-settings:windowsupdate-optionalupdates", Note: o.Title));
        }
        return results;
    }

    private sealed record Offer(string Title, string Model, string HardwareId, string? Version, ComponentKind Kind);

    /// <summary>Version from the title, else the driver date (e.g. "driver of 2016-05-11").</summary>
    private static string Describe(Offer o, DateTime? date) =>
        o.Version ?? (date is { } d ? $"driver of {d:yyyy-MM-dd}" : o.Title);

    private static List<Offer> Search()
    {
        var type = Type.GetTypeFromProgID("Microsoft.Update.Session") ?? throw new InvalidOperationException("Windows Update API not available");
        dynamic session = Activator.CreateInstance(type)!;
        try
        {
            session.ClientApplicationID = "RigHelper";
            dynamic searcher = session.CreateUpdateSearcher();
            searcher.Online = true;
            dynamic result = searcher.Search("IsInstalled=0 and Type='Driver'");
            var list = new List<Offer>();
            int count = result.Updates.Count;
            for (var i = 0; i < count; i++)
            {
                dynamic u = result.Updates.Item(i);
                string title = u.Title;
                string model = u.DriverModel ?? title;
                string hw = ((string)u.DriverHardwareID ?? "").ToUpperInvariant();
                string cls = u.DriverClass ?? "";
                DateTime? date = u.DriverVerDate is DateTime dt ? dt : null;
                var kind = hw.StartsWith("MONITOR\\", StringComparison.Ordinal) ? ComponentKind.Monitor : KindFromClass(cls);
                var offer = new Offer(title, model, hw, VersionFromTitle(title), kind);
                list.Add(offer with { Version = Describe(offer, date) });
            }
            return list;
        }
        finally
        {
            Marshal.FinalReleaseComObject(session);
        }
    }

    /// <summary>Titles look like "Intel - net - 19.51.50.2" or "Intel net Driver Update (24.40.0.4)".</summary>
    public static string? VersionFromTitle(string title)
    {
        var m = System.Text.RegularExpressions.Regex.Match(title, @"(\d+(?:\.\d+){2,3})\)?\s*$");
        return m.Success ? m.Groups[1].Value : null;
    }

    private static ComponentKind KindFromClass(string cls) => cls.ToUpperInvariant() switch
    {
        "NET" => ComponentKind.Network,
        "BLUETOOTH" => ComponentKind.Bluetooth,
        "MEDIA" => ComponentKind.Audio,
        "DISPLAY" => ComponentKind.Graphics,
        "MONITOR" => ComponentKind.Monitor,
        _ => ComponentKind.Chipset,
    };
}
