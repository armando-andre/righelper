using System.Text.Json.Serialization;

namespace RigHelper.Core;

public sealed class AppSettings
{
    public int SchemaVersion { get; set; } = 1;

    /// <summary>Tab shown when the window opens: Lighting, Cooling, Mouse or Updates.</summary>
    public string LastTab { get; set; } = "Lighting";

    /// <summary>When true the app starts hidden in the tray (used by the autostart task).</summary>
    public bool StartMinimized { get; set; }

    public UpdateSettings Updates { get; set; } = new();

    public LightingSettings Lighting { get; set; } = new();

    public FanSettings Fans { get; set; } = new();

    /// <summary>What the AW5D cooler screen shows: "Cpu", "Gpu" or "Default" (the cooler's own reading).</summary>
    public string CoolerScreen { get; set; } = "Cpu";
}

public sealed class FanSettings
{
    /// <summary>"Auto" (RigHelper picks Silent/Balanced/Turbo), "Silent", "Balanced", "Turbo", "Custom" or "Bios" (hands off).</summary>
    public string Mode { get; set; } = "Auto";

    /// <summary>Custom curve: duty % at 30, 40 … 100 °C (8 points).</summary>
    public int[] CustomCurve { get; set; } = [35, 35, 40, 50, 65, 80, 100, 100];

    /// <summary>Per header ("1", "2", …): name, role and temperature source.</summary>
    public Dictionary<string, FanChannelSetting> Channels { get; set; } = [];
}

public sealed class FanChannelSetting
{
    public string Name { get; set; } = "";
    /// <summary>"Fan" follows the curve; "Pump" is never slowed (stays on BIOS control).</summary>
    public string Role { get; set; } = "Fan";
    /// <summary>"Cpu" or "CpuGpu" (the hotter of the two).</summary>
    public string Source { get; set; } = "Cpu";
}

public sealed class LightingSettings
{
    /// <summary>"Default" (devices keep their own lighting), "Static", "Breathing", "Rainbow" or "Off".</summary>
    public string Effect { get; set; } = "Default";
    public string Color { get; set; } = "#3B82F6";
    public int Brightness { get; set; } = 100;
    public bool Keyboard { get; set; } = true;
    public bool Mouse { get; set; } = true;
    public bool Board { get; set; } = true;
}

public sealed class UpdateSettings
{
    public bool CheckDaily { get; set; } = true;
    public DateTimeOffset? LastCheck { get; set; }

    /// <summary>NVIDIA's ids for this GPU, found once and reused.</summary>
    public NvidiaLookup? Nvidia { get; set; }

    /// <summary>"key|version" of updates already announced, so each one notifies only once.</summary>
    public List<string> Notified { get; set; } = [];

    /// <summary>Items the user checked on the vendor's site and marked as latest (key → version + date).</summary>
    public Dictionary<string, ConfirmedVersion> Confirmed { get; set; } = [];

    /// <summary>Items the user doesn't want tracked (shown dimmed as "Ignored", never notified).</summary>
    public List<string> Ignored { get; set; } = [];

    /// <summary>
    /// User consent (2026-11-30): send the ADATA SSD's serial number and firmware version to ADATA's firmware-check
    /// service (the same request ADATA's SSD Toolbox makes). Off unless the user agreed.
    /// </summary>
    public bool AdataFirmwareCheck { get; set; }
}

public sealed class ConfirmedVersion
{
    public string Version { get; set; } = "";
    public DateTimeOffset At { get; set; }
}

public sealed class NvidiaLookup
{
    public string ProductName { get; set; } = "";
    public int SeriesId { get; set; }
    public int ProductId { get; set; }
    public int OsId { get; set; }
}

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(AppSettings))]
internal sealed partial class SettingsJsonContext : JsonSerializerContext;
