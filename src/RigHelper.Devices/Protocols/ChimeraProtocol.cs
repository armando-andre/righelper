namespace RigHelper.Devices.Protocols;

public enum ChimeraKind { Keyboard, Mouse }

/// <summary>
/// iBUYPOWER Chimera KM10 keyboard (3402:0305) and mouse (3402:0201) lighting.
/// Feature reports of 33 bytes, report id 0x08, on the vendor (FF00) collection whose feature length is 33.
/// Layout learned from HYTE Nexus (hello-nexus/nexus-service, AGPL-3.0), IbpPeripheralProtocol.cs; re-implemented here.
/// </summary>
public static class ChimeraProtocol
{
    public const int VendorId = 0x3402;
    public const int KeyboardProductId = 0x0305;
    public const int MouseProductId = 0x0201;
    public const int ReportLength = 33;
    public const byte ReportId = 0x08;

    /// <summary>Keyboard: 24 edge zones over three reports of 9 slots; mouse: 3 LEDs in one report.</summary>
    public static int LedCount(ChimeraKind kind) => kind == ChimeraKind.Keyboard ? 24 : 3;

    public static int ReportCount(ChimeraKind kind) => kind == ChimeraKind.Keyboard ? 3 : 1;

    /// <summary>Hands the LEDs to the host (sent once before streaming).</summary>
    public static byte[] SoftwareMode(ChimeraKind kind) =>
        kind == ChimeraKind.Keyboard ? Report(0x09, 0xF9, 0x00) : Report(0x2D, 0x00);

    /// <summary>Returns the LEDs to the device's own built-in effect.</summary>
    public static byte[] FirmwareMode(ChimeraKind kind) =>
        kind == ChimeraKind.Keyboard ? Report(0x09, 0xF9, 0x01) : Report(0x2D, 0x01);

    /// <summary>Encodes one frame as <see cref="ReportCount"/> consecutive 33-byte reports. Missing LEDs are black.</summary>
    public static byte[][] EncodeFrame(ChimeraKind kind, ReadOnlySpan<Rgb> leds)
    {
        if (kind == ChimeraKind.Mouse)
        {
            var r = Report(0x1D, 0x01);
            for (var i = 0; i < Math.Min(leds.Length, 3); i++) Put(r, 3 + i * 3, leds[i]);
            return [r];
        }

        var reports = new byte[3][];
        for (var n = 0; n < 3; n++) reports[n] = Report(0x08, 0xF8, (byte)(n + 1));
        for (var i = 0; i < Math.Min(leds.Length, 24); i++) Put(reports[i / 9], 6 + i % 9 * 3, leds[i]);
        return reports;
    }

    /// <summary>
    /// Keyboard zone positions on an 11×6 grid, in wire order: clockwise from the bottom-right
    /// (bottom edge, up the left, across the top, down the right). Used for position-based effects.
    /// </summary>
    public static readonly (int Column, int Row)[] KeyboardZones =
    [
        (9, 5), (8, 5), (7, 5), (6, 5), (5, 5), (4, 5), (3, 5), (2, 5), (1, 5),
        (0, 4), (0, 3), (0, 2), (0, 1),
        (1, 0), (2, 0), (3, 0), (4, 0), (5, 0), (6, 0), (7, 0),
        (8, 1), (9, 1), (10, 3), (10, 5),
    ];

    private static void Put(byte[] report, int offset, Rgb c)
    {
        report[offset] = c.R;
        report[offset + 1] = c.G;
        report[offset + 2] = c.B;
    }

    private static byte[] Report(params byte[] head)
    {
        var buffer = new byte[ReportLength];
        buffer[0] = ReportId;
        head.CopyTo(buffer, 1);
        return buffer;
    }
}
