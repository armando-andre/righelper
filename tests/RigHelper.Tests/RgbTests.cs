using RigHelper.Devices;

namespace RigHelper.Tests;

public sealed class RgbTests
{
    [Theory]
    [InlineData("#FF8000", 255, 128, 0)]
    [InlineData("00ff7f", 0, 255, 127)]
    public void Parses_hex(string hex, byte r, byte g, byte b) => Assert.Equal(new Rgb(r, g, b), Rgb.FromHex(hex));

    [Theory]
    [InlineData("#FFF")]
    [InlineData("#GG0000")]
    [InlineData("")]
    public void Rejects_bad_hex(string hex) => Assert.Throws<FormatException>(() => Rgb.FromHex(hex));

    [Fact]
    public void Round_trips_hex() => Assert.Equal("#0A0B0C", new Rgb(10, 11, 12).ToHex());

    [Fact]
    public void Dims_and_clamps()
    {
        Assert.Equal(new Rgb(100, 50, 0), new Rgb(200, 100, 0).Dim(50));
        Assert.Equal(new Rgb(200, 100, 0), new Rgb(200, 100, 0).Dim(150));
        Assert.Equal(Rgb.Black, new Rgb(200, 100, 0).Dim(-5));
    }
}
