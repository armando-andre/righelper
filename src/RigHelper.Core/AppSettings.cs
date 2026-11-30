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

    /// <summary>What the AW5D cooler screen shows: "Cpu", "Gpu" or "Default" (the cooler's own reading).</summary>
    public string CoolerScreen { get; set; } = "Cpu";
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
