namespace RigHelper.Devices;

/// <summary>Anything RigHelper talks to. Implementations must be safe to call when the device is unplugged.</summary>
public interface IDevice : IDisposable
{
    /// <summary>Stable id, e.g. "usb:3402:0305".</summary>
    string Id { get; }
    string Name { get; }
    bool IsConnected { get; }
}

public interface IRgbDevice : IDevice
{
    IReadOnlyList<string> Zones { get; }
    void SetColor(string zone, Rgb color);
    void SetBrightness(int percent);
    void Off();
}

public sealed record FanChannel(string Id, string Name, int MinPercent);

public interface IFanDevice : IDevice
{
    IReadOnlyList<FanChannel> Channels { get; }
    int? ReadRpm(string channelId);
    void SetDuty(string channelId, int percent);

    /// <summary>Hands control back to the firmware/BIOS. Called on exit and on any fault.</summary>
    void RestoreDefault();
}

public interface ILcdDevice : IDevice
{
    void ShowTemperature(double celsius);
    void RestoreDefault();
}
