namespace RigHelper.Updates;

public enum ComponentKind { Graphics, Bios, Chipset, Storage, Audio, Network, Bluetooth, Peripheral, Monitor, App }

/// <summary>Something installed on this PC that can have a newer version.</summary>
/// <param name="Key">Stable id, e.g. "gpu:nvidia", "bios", "drv:PCI\VEN_10EC...".</param>
/// <param name="HardwareIds">PnP hardware ids of the device (upper case), used to match Windows Update offers.</param>
public sealed record InstalledComponent(
    string Key,
    ComponentKind Kind,
    string Name,
    string Vendor,
    string Version,
    DateOnly? Date,
    IReadOnlyList<string> HardwareIds)
{
    /// <summary>Device serial number (only for providers the user allowed to send it). Never logged or shown.</summary>
    public string? Serial { get; init; }
}

public sealed record SystemInventory(
    IReadOnlyList<InstalledComponent> Components,
    IReadOnlySet<string> PresentHardwareIds,
    string? BoardProduct);

public enum UpdateState
{
    /// <summary>Compared against the vendor's own latest version.</summary>
    UpToDate,
    UpdateAvailable,
    /// <summary>Windows Update has nothing newer (the vendor site may still).</summary>
    NoneOffered,
    /// <summary>The vendor has no public feed; the user checks the official page.</summary>
    CheckManually,
    /// <summary>The user checked the official page and marked the installed version as the latest.</summary>
    Confirmed,
    /// <summary>The user chose not to track this item.</summary>
    Ignored,
    Error,
}

public sealed record UpdateStatus(
    string Key,
    ComponentKind Kind,
    string Name,
    string Installed,
    string? Latest,
    UpdateState State,
    string Source,
    string? Url = null,
    string? Note = null);

public sealed record UpdateReport(DateTimeOffset CheckedAt, IReadOnlyList<UpdateStatus> Items, IReadOnlyList<string> Errors)
{
    public IEnumerable<UpdateStatus> Available => Items.Where(i => i.State == UpdateState.UpdateAvailable);
}
