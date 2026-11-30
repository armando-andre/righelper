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

public sealed class AutoProfileTests
{
    [Theory]
    [InlineData(5, 3, 42, 38, FanMode.Silent)]     // idle
    [InlineData(40, 95, 65, 66, FanMode.Balanced)] // game: busy GPU but not hot
    [InlineData(90, 10, 70, 40, FanMode.Balanced)] // all-core build, still cool
    [InlineData(50, 99, 70, 74, FanMode.Turbo)]    // GPU getting hot
    [InlineData(95, 5, 81, 40, FanMode.Turbo)]     // CPU hot
    public void Picks_by_load_and_heat(float cpuLoad, float gpuLoad, float cpuT, float gpuT, FanMode expected) =>
        Assert.Equal(expected, AutoProfile.Desired(cpuLoad, gpuLoad, cpuT, gpuT));

    [Fact]
    public void Switches_up_after_8s_and_down_after_45s()
    {
        var a = new AutoProfile();
        Assert.False(a.Update(50, 99, 70, 75, 0));          // wants Turbo, starts waiting
        Assert.False(a.Update(50, 99, 70, 75, 7_000));
        Assert.True(a.Update(50, 99, 70, 75, 8_000));
        Assert.Equal(FanMode.Turbo, a.Current);
        Assert.False(a.Update(5, 3, 45, 40, 10_000));       // idle again: wait 45 s
        Assert.False(a.Update(5, 3, 45, 40, 54_000));
        Assert.True(a.Update(5, 3, 45, 40, 55_000));
        Assert.Equal(FanMode.Silent, a.Current);
    }

    [Fact]
    public void A_short_spike_does_not_switch()
    {
        var a = new AutoProfile();
        a.Update(50, 99, 70, 75, 0);        // hot for 4 s…
        a.Update(40, 60, 65, 60, 4_000);    // …then back to normal
        Assert.False(a.Update(50, 99, 70, 75, 9_000)); // timer restarted
        Assert.Equal(FanMode.Balanced, a.Current);
    }
}
