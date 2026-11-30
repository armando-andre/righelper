namespace RigHelper.Devices.Protocols;

/// <summary>
/// iBUYPOWER AW5D cooler pump screen ("Levelplay" variant, 3402:0406). Five 64-byte SET_REPORT(Feature)
/// frames (report id 0x07) on the FF01 vendor collection, about once per second as a keep-alive;
/// the screen falls back to its own reading a few seconds after frames stop.
/// Shows a big 2-digit temperature with a 12-notch rim arc, a 2-digit load % and a 4-digit clock (MHz).
/// Layout learned from HYTE Nexus (hello-nexus/nexus-service, AGPL-3.0), Aw5Protocol.cs; re-implemented here.
/// </summary>
public static class Aw5Protocol
{
    public const int VendorId = 0x3402;
    public const int ProductId = 0x0406;
    public const int ReportLength = 64;
    public const byte ReportId = 0x07;
    public const uint UsagePage = 0xFF01;
    public const int CycleMs = 1050;
    public const int InterFrameMs = 15;

    public static byte[][] BuildCycle(int tempC, int loadPct, int mhz)
    {
        var f = new byte[5][];
        for (var i = 0; i < 5; i++)
        {
            f[i] = new byte[ReportLength];
            f[i][0] = ReportId;
            f[i][1] = (byte)i;
        }

        Digits(f[0], 3, tempC, 2);
        f[0][5] = (byte)(Math.Clamp(loadPct, 0, 99) / 10 << 4);
        f[0][7] = Notches(tempC, 20, 90, 12);

        Digits(f[1], 3, loadPct, 2);
        f[1][6] = Notches(loadPct, 0, 100, 6);
        f[1][7] = 0x01;

        f[2][3] = 0x02;
        f[2][4] = 0x04;

        Digits(f[3], 2, mhz, 4);
        f[3][6] = Notches(mhz, 800, 5000, 9);

        f[4][3] = 0x09;
        f[4][4] = 0x09;
        f[4][6] = 0x01;
        return f;
    }

    /// <summary>One decimal digit per byte, most significant first; clamps instead of wrapping.</summary>
    public static void Digits(byte[] frame, int start, int value, int digits)
    {
        var max = (int)Math.Pow(10, digits) - 1;
        value = Math.Clamp(value, 0, max);
        for (var i = digits - 1; i >= 0; i--)
        {
            frame[start + i] = (byte)(value % 10);
            value /= 10;
        }
    }

    /// <summary>Linear bar fill; only a true zero leaves it empty.</summary>
    public static byte Notches(int value, int min, int max, int maxNotches)
    {
        if (value <= 0 || max <= min) return 0;
        var scaled = (value - min) / (double)(max - min) * maxNotches;
        return (byte)Math.Clamp((int)Math.Round(scaled), 1, maxNotches);
    }
}
