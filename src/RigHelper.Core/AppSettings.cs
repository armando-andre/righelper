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
}

public sealed class UpdateSettings
{
    public bool CheckDaily { get; set; } = true;
    public DateTimeOffset? LastCheck { get; set; }
}

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(AppSettings))]
internal sealed partial class SettingsJsonContext : JsonSerializerContext;
