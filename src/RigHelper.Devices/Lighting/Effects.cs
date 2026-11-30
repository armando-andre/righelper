namespace RigHelper.Devices.Lighting;

/// <summary>"Default" leaves every device on its own built-in lighting (RigHelper sends nothing).</summary>
public enum LightEffect { Default, Static, Breathing, Rainbow, Off }

public sealed record LightingState(LightEffect Effect, Rgb Color, int Brightness, bool Keyboard, bool Mouse, bool Board);

/// <summary>Host-side effect math for devices that are streamed (keyboard, mouse). Pure functions, easy to test.</summary>
public static class EffectMath
{
    public const double BreathPeriodSeconds = 4.0;
    public const double RainbowPeriodSeconds = 6.0;

    /// <summary>0..1 brightness for breathing at time t (smooth, never fully dark).</summary>
    public static double Breath(double t) => 0.08 + 0.92 * (0.5 - 0.5 * Math.Cos(2 * Math.PI * t / BreathPeriodSeconds));

    /// <summary>Fully saturated color for a hue in [0,1).</summary>
    public static Rgb Hue(double h)
    {
        h = (h % 1 + 1) % 1 * 6;
        var x = (byte)Math.Round(255 * (1 - Math.Abs(h % 2 - 1)));
        return (int)h switch
        {
            0 => new Rgb(255, x, 0),
            1 => new Rgb(x, 255, 0),
            2 => new Rgb(0, 255, x),
            3 => new Rgb(0, x, 255),
            4 => new Rgb(x, 0, 255),
            _ => new Rgb(255, 0, x),
        };
    }

    /// <summary>Colors for one frame of <paramref name="count"/> LEDs, given each LED's position 0..1 along the device.</summary>
    public static Rgb[] Frame(LightingState s, double t, IReadOnlyList<double> positions)
    {
        var leds = new Rgb[positions.Count];
        for (var i = 0; i < leds.Length; i++)
        {
            leds[i] = s.Effect switch
            {
                LightEffect.Static => s.Color.Dim(s.Brightness),
                LightEffect.Breathing => s.Color.Dim((int)Math.Round(s.Brightness * Breath(t))),
                LightEffect.Rainbow => Hue(t / RainbowPeriodSeconds + positions[i]).Dim(s.Brightness),
                _ => Rgb.Black,
            };
        }
        return leds;
    }

    public static bool IsAnimated(LightEffect e) => e is LightEffect.Breathing or LightEffect.Rainbow;
}
