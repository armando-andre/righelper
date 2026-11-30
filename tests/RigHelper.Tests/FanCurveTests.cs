using RigHelper.Devices.Sensors;

namespace RigHelper.Tests;

public sealed class FanCurveTests
{
    [Theory]
    [InlineData(20, 35)]   // below the first point
    [InlineData(55, 45)]   // halfway 50→60: 40→50
    [InlineData(100, 100)]
    [InlineData(120, 100)]
    public void Balanced_curve_interpolates(float temp, float expected) =>
        Assert.Equal(expected, FanCurves.Evaluate(FanCurves.Balanced, temp), 3);

    [Fact]
    public void Never_below_the_floor() =>
        Assert.True(FanCurves.Step([0, 0, 0, 0, 0, 0, 0, 0], 30, 30, emergency: false) >= FanCurves.FloorPercent);

    [Fact]
    public void Emergency_is_full_speed() => Assert.Equal(100, FanCurves.Step(FanCurves.Silent, 40, 30, emergency: true));

    [Fact]
    public void Rises_fast_but_capped_per_step() => Assert.Equal(50, FanCurves.Step(FanCurves.Balanced, 80, 35, false));

    [Fact]
    public void Falls_gently() => Assert.Equal(85, FanCurves.Step(FanCurves.Balanced, 40, 90, false));

    [Fact]
    public void Holds_inside_the_hysteresis_band()
    {
        // Balanced at 60 °C = 50 %; at 58 °C the target is 48 %, but 58+3 = 61 °C still needs 51.5 % → hold.
        Assert.Equal(50, FanCurves.Step(FanCurves.Balanced, 58, 50, false));
    }

    [Fact]
    public void Custom_curve_with_wrong_length_falls_back_to_balanced() =>
        Assert.Same(FanCurves.Balanced, FanCurves.For(FanMode.Custom, [1, 2, 3]));
}
