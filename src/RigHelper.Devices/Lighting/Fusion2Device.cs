using RigHelper.Core;
using RigHelper.Devices.Hid;
using RigHelper.Devices.Protocols;

namespace RigHelper.Devices.Lighting;

/// <summary>Motherboard RGB (onboard LED_C + D_LED ARGB header) using the chip's own effects.</summary>
public sealed class Fusion2Device : IDisposable
{
    private readonly HidPort _port = new("RGB Fusion 2", Fusion2Protocol.VendorId, Fusion2Protocol.ProductId, Fusion2Protocol.ReportLength, Fusion2Protocol.UsagePage);
    private bool _initialized;

    public Fusion2Info? Info { get; private set; }
    public bool IsPresent() => _port.IsPresent();

    /// <summary>Takes over the chip the first time an effect is set (reads info, clears old effects).</summary>
    private bool EnsureInitialized()
    {
        if (_initialized) return true;
        if (!_port.SetFeature(Fusion2Protocol.InfoRequest())) return false;
        var raw = _port.GetFeature(Fusion2Protocol.ReportId);
        Info = raw is null ? null : Fusion2Protocol.ParseInfo(raw);
        if (Info is null) { Log.Warn("[RGB Fusion 2] no info block; not touching the chip"); return false; }
        Log.Info($"[RGB Fusion 2] {Info.Product} firmware {Info.Firmware}");

        var setup = new List<byte[]>();
        if ((Info.SupportFlags & 0x02) != 0) setup.Add(Fusion2Protocol.LampArray(false));
        setup.AddRange(Fusion2Protocol.Reset());
        setup.Add(Fusion2Protocol.AudioBeat(false));
        setup.Add(Fusion2Protocol.BuiltinEffectsDisabledMask(0));
        _initialized = _port.SetFeatures(setup, gapMs: 5);
        return _initialized;
    }

    public bool SetEffect(FusionEffect effect, Rgb color, int brightnessPercent, int speed = 3)
    {
        if (!EnsureInitialized()) return false;
        var brightness = (byte)Math.Clamp(brightnessPercent * 255 / 100, 0, 255);
        var ok = _port.SetFeatures([Fusion2Protocol.EffectAll(effect, color, brightness, speed), Fusion2Protocol.ApplyAll()], gapMs: 5);
        if (!ok) _initialized = false;
        return ok;
    }

    public void Dispose() => _port.Dispose();
}
