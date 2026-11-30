using RigHelper.Devices;
using RigHelper.Devices.Lighting;
using RigHelper.Devices.Protocols;

namespace RigHelper.Tests;

/// <summary>Byte-for-byte checks of the encoders against the layouts documented in Nexus / OpenRGB.</summary>
public sealed class ProtocolTests
{
    [Fact]
    public void Keyboard_mode_switch_reports()
    {
        Assert.Equal(new byte[] { 0x08, 0x09, 0xF9, 0x00 }, ChimeraProtocol.SoftwareMode(ChimeraKind.Keyboard)[..4]);
        Assert.Equal(new byte[] { 0x08, 0x09, 0xF9, 0x01 }, ChimeraProtocol.FirmwareMode(ChimeraKind.Keyboard)[..4]);
        Assert.Equal(new byte[] { 0x08, 0x2D, 0x00 }, ChimeraProtocol.SoftwareMode(ChimeraKind.Mouse)[..3]);
        Assert.Equal(new byte[] { 0x08, 0x2D, 0x01 }, ChimeraProtocol.FirmwareMode(ChimeraKind.Mouse)[..3]);
        Assert.All([ChimeraProtocol.SoftwareMode(ChimeraKind.Keyboard), ChimeraProtocol.SoftwareMode(ChimeraKind.Mouse)], r => Assert.Equal(33, r.Length));
    }

    [Fact]
    public void Keyboard_frame_has_three_reports_with_nine_slots_each()
    {
        var leds = Enumerable.Range(0, 24).Select(i => new Rgb((byte)i, (byte)(i + 100), (byte)(i + 200))).ToArray();
        var reports = ChimeraProtocol.EncodeFrame(ChimeraKind.Keyboard, leds);
        Assert.Equal(3, reports.Length);
        for (var n = 0; n < 3; n++) Assert.Equal(new byte[] { 0x08, 0x08, 0xF8, (byte)(n + 1) }, reports[n][..4]);
        // LED 0 → report 1 offset 6; LED 9 → report 2 offset 6; LED 23 → report 3 offset 6 + 5*3
        Assert.Equal(new byte[] { 0, 100, 200 }, reports[0][6..9]);
        Assert.Equal(new byte[] { 9, 109, 209 }, reports[1][6..9]);
        Assert.Equal(new byte[] { 23, 123, 223 }, reports[2][21..24]);
    }

    [Fact]
    public void Mouse_frame_is_one_report()
    {
        var r = Assert.Single(ChimeraProtocol.EncodeFrame(ChimeraKind.Mouse, [new Rgb(1, 2, 3), new Rgb(4, 5, 6), new Rgb(7, 8, 9)]));
        Assert.Equal(new byte[] { 0x08, 0x1D, 0x01, 1, 2, 3, 4, 5, 6, 7, 8, 9 }, r[..12]);
    }

    [Fact]
    public void Aw5_cycle_encodes_digits_and_notches()
    {
        var f = Aw5Protocol.BuildCycle(tempC: 45, loadPct: 12, mhz: 5200);
        Assert.Equal(5, f.Length);
        Assert.All(f, frame => Assert.Equal(64, frame.Length));
        for (var i = 0; i < 5; i++) Assert.Equal(new byte[] { 0x07, (byte)i }, f[i][..2]);
        Assert.Equal(new byte[] { 4, 5, 0x10 }, f[0][3..6]); // "45", load tens in high nibble
        Assert.Equal(4, f[0][7]);                           // (45-20)/70*12 = 4.3 → 4
        Assert.Equal(new byte[] { 1, 2 }, f[1][3..5]);
        Assert.Equal(new byte[] { 5, 2, 0, 0 }, f[3][2..6]);
        Assert.Equal(9, f[3][6]);                           // above the 5000 MHz ceiling → full
        Assert.Equal(new byte[] { 0x09, 0x09, 0x00, 0x01 }, f[4][3..7]);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(5, 1)]      // a running CPU below the floor still shows one notch
    [InlineData(90, 12)]
    [InlineData(150, 12)]   // clamped, never wraps
    public void Aw5_temperature_notches(int temp, int expected) => Assert.Equal(expected, Aw5Protocol.Notches(temp, 20, 90, 12));

    [Fact]
    public void Aw5_digits_clamp() 
    {
        var buf = new byte[8];
        Aw5Protocol.Digits(buf, 0, 123, 2);
        Assert.Equal(new byte[] { 9, 9 }, buf[..2]);
    }

    [Fact]
    public void Fusion_static_effect_packet()
    {
        var p = Fusion2Protocol.EffectAll(FusionEffect.Static, new Rgb(0xFF, 0x80, 0x01), brightness: 200);
        Assert.Equal(64, p.Length);
        Assert.Equal(new byte[] { 0xCC, 0x20, 0xFF, 0, 0, 0 }, p[..6]);
        Assert.Equal(1, p[11]);
        Assert.Equal(200, p[12]);
        Assert.Equal(new byte[] { 0x01, 0x80, 0xFF, 0x00 }, p[14..18]); // B, G, R, 0
        Assert.Equal(new byte[] { 0xCC, 0x28, 0xFF, 0x00 }, Fusion2Protocol.ApplyAll()[..4]);
    }

    [Fact]
    public void Fusion_info_block_is_parsed()
    {
        var r = new byte[64];
        r[0] = 0xCC;
        r[4] = 1; r[5] = 0; r[6] = 0; r[7] = 4;
        r[11] = 0x02;
        "IT5702-GIGABYTE V3.5.0.0"u8.ToArray().CopyTo(r, 12);
        var info = Fusion2Protocol.ParseInfo(r)!;
        Assert.Equal("IT5702-GIGABYTE V3.5.0.0", info.Product);
        Assert.Equal("1.0.0.4", info.Firmware);
        Assert.Equal(0x02, info.SupportFlags);
    }

    [Fact]
    public void Effects_static_breathing_rainbow_off()
    {
        var blue = new LightingState(LightEffect.Static, new Rgb(0, 0, 200), 50, true, true, true);
        Assert.Equal(new Rgb(0, 0, 100), EffectMath.Frame(blue, 0, [0.0])[0]);
        Assert.Equal(Rgb.Black, EffectMath.Frame(blue with { Effect = LightEffect.Off }, 0, [0.0])[0]);
        Assert.True(EffectMath.Breath(0) < 0.1 && EffectMath.Breath(2) > 0.99);
        Assert.Equal(new Rgb(255, 0, 0), EffectMath.Hue(0));
        Assert.Equal(new Rgb(0, 255, 0), EffectMath.Hue(1 / 3.0));
    }
}

public sealed class MouseDpiTests
{
    [Theory]
    [InlineData("0701C10C00000000", 1, 12)]
    [InlineData("0701C32300000000", 3, 35)]
    [InlineData("0701C56400000000", 5, 100)]
    public void Parses_dpi_reports(string hex, int level, int value) =>
        Assert.Equal((level, value), RigHelper.Devices.Lighting.MouseDpiListener.Parse(Convert.FromHexString(hex)));

    [Fact]
    public void Ignores_other_reports() => Assert.Null(RigHelper.Devices.Lighting.MouseDpiListener.Parse(Convert.FromHexString("0102030400000000")));
}
