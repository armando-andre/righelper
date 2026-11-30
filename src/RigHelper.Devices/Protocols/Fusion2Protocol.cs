using System.Buffers.Binary;
using System.Text;

namespace RigHelper.Devices.Protocols;

public enum FusionEffect : byte { Off = 0, Static = 1, Pulse = 2, Flash = 3, ColorCycle = 4 }

public sealed record Fusion2Info(string Product, string Firmware, byte SupportFlags);

/// <summary>
/// Gigabyte RGB Fusion 2 USB controller (ITE IT5702, 048D:5702). 64-byte feature reports, report id 0xCC,
/// on the FF89:00CC collection. This board (B650M C V3) has the onboard LED_C zone and one D_LED ARGB header.
/// Uses the chip's own effects, so nothing needs to be streamed. Nothing is ever saved to the chip's flash.
/// Layout learned from OpenRGB (GPL-2.0-only), GigabyteRGBFusion2USBController; re-implemented here.
/// </summary>
public static class Fusion2Protocol
{
    public const int VendorId = 0x048D;
    public const int ProductId = 0x5702;
    public const int ReportLength = 64;
    public const byte ReportId = 0xCC;
    public const uint UsagePage = 0xFF89;

    public static byte[] Command(byte a, byte b = 0, byte c = 0)
    {
        var r = new byte[ReportLength];
        r[0] = ReportId;
        r[1] = a;
        r[2] = b;
        r[3] = c;
        return r;
    }

    /// <summary>Ask for the info block (then read it back with GET_FEATURE 0xCC).</summary>
    public static byte[] InfoRequest() => Command(0x60);

    public static Fusion2Info? ParseInfo(ReadOnlySpan<byte> r)
    {
        if (r.Length < 48 || r[0] != ReportId) return null;
        var fw = BinaryPrimitives.ReadUInt32LittleEndian(r[4..]);
        var name = Encoding.ASCII.GetString(r.Slice(12, 28)).Split('\0')[0].Trim();
        return new Fusion2Info(name, $"{fw & 0xFF}.{(fw >> 8) & 0xFF}.{(fw >> 16) & 0xFF}.{fw >> 24}", r[11]);
    }

    /// <summary>Clears every effect register and applies, as OpenRGB does when it takes over the chip.</summary>
    public static IEnumerable<byte[]> Reset()
    {
        for (byte reg = 0x20; reg <= 0x27; reg++) yield return Command(reg);
        yield return ApplyAll();
    }

    public static byte[] LampArray(bool on) => Command(0x48, on ? (byte)1 : (byte)0);
    public static byte[] AudioBeat(bool on) => Command(0x31, on ? (byte)1 : (byte)0);

    /// <summary>Lets the ARGB headers run built-in effects (bitmask of headers to keep disabled; 0 = none).</summary>
    public static byte[] BuiltinEffectsDisabledMask(byte mask) => Command(0x32, mask);

    public static byte[] ApplyAll() => Command(0x28, 0xFF);

    /// <summary>
    /// One effect for every zone at once (header 0x20, zone mask 0xFF). <paramref name="speed"/> 0–9 sets the period: larger is slower.
    /// <paramref name="brightness"/> 0–255.
    /// </summary>
    public static byte[] EffectAll(FusionEffect effect, Rgb color, byte brightness, int speed = 3)
    {
        var p = new byte[ReportLength];
        p[0] = ReportId;
        p[1] = 0x20;
        BinaryPrimitives.WriteUInt32LittleEndian(p.AsSpan(2), 0xFF);
        p[11] = (byte)effect;
        p[12] = effect == FusionEffect.Off ? (byte)0 : brightness;
        p[13] = 0;
        // color0 is 0x00RRGGBB little-endian: B, G, R, 0
        p[14] = color.B;
        p[15] = color.G;
        p[16] = color.R;
        speed = Math.Clamp(speed, 0, 9);
        switch (effect)
        {
            case FusionEffect.Pulse:
                var t = (ushort)(speed <= 6 ? 400 + speed * 100 : 1000 + (speed - 6) * 200);
                BinaryPrimitives.WriteUInt16LittleEndian(p.AsSpan(22), t);
                BinaryPrimitives.WriteUInt16LittleEndian(p.AsSpan(24), t);
                BinaryPrimitives.WriteUInt16LittleEndian(p.AsSpan(26), 200);
                break;
            case FusionEffect.ColorCycle:
                var c = (ushort)(speed * 100 + 300 + (speed > 8 ? 1300 * (speed - 8) : 0));
                BinaryPrimitives.WriteUInt16LittleEndian(p.AsSpan(22), c);
                BinaryPrimitives.WriteUInt16LittleEndian(p.AsSpan(24), (ushort)(c - 200));
                p[30] = 7;
                break;
        }
        return p;
    }
}
