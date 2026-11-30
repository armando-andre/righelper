using RigHelper.Devices.Hid;
using RigHelper.Devices.Protocols;

namespace RigHelper.Devices.Lighting;

/// <summary>KM10 keyboard or mouse: host-streamed colors, handed back to the device's own effect on release.</summary>
public sealed class ChimeraDevice : IDisposable
{
    private readonly HidPort _port;
    private bool _hostMode;

    public ChimeraDevice(ChimeraKind kind)
    {
        Kind = kind;
        _port = new HidPort(kind == ChimeraKind.Keyboard ? "KM10 keyboard" : "KM10 mouse", ChimeraProtocol.VendorId,
            kind == ChimeraKind.Keyboard ? ChimeraProtocol.KeyboardProductId : ChimeraProtocol.MouseProductId,
            ChimeraProtocol.ReportLength);
    }

    public ChimeraKind Kind { get; }
    public int LedCount => ChimeraProtocol.LedCount(Kind);
    public bool IsPresent() => _port.IsPresent();

    public bool Write(ReadOnlySpan<Rgb> leds)
    {
        if (!_hostMode)
        {
            if (!_port.SetFeature(ChimeraProtocol.SoftwareMode(Kind))) return false;
            _hostMode = true;
        }
        if (_port.SetFeatures(ChimeraProtocol.EncodeFrame(Kind, leds))) return true;
        _hostMode = false; // reopened handle: take control again next time
        return false;
    }

    /// <summary>Gives the LEDs back to the device's built-in effect.</summary>
    public void Release()
    {
        if (!_hostMode) return;
        _hostMode = false;
        _port.SetFeature(ChimeraProtocol.FirmwareMode(Kind));
    }

    public void Dispose()
    {
        Release();
        _port.Dispose();
    }
}
