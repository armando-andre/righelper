using System.Globalization;

namespace RigHelper.Devices;

public readonly record struct Rgb(byte R, byte G, byte B)
{
    public static readonly Rgb Black = new(0, 0, 0);
    public static readonly Rgb White = new(255, 255, 255);

    /// <summary>Parses "#RRGGBB" or "RRGGBB".</summary>
    public static Rgb FromHex(string hex)
    {
        var s = hex.AsSpan().TrimStart('#');
        if (s.Length != 6 || !uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v))
            throw new FormatException($"Not a #RRGGBB color: '{hex}'");
        return new((byte)(v >> 16), (byte)(v >> 8), (byte)v);
    }

    public string ToHex() => $"#{R:X2}{G:X2}{B:X2}";

    /// <summary>Scales the color by a 0–100 brightness, for devices without a hardware brightness setting.</summary>
    public Rgb Dim(int percent)
    {
        var p = Math.Clamp(percent, 0, 100);
        return new((byte)(R * p / 100), (byte)(G * p / 100), (byte)(B * p / 100));
    }
}
