using RigHelper.Core;

namespace RigHelper.Devices.Sensors;

public enum FanMode { Auto, Silent, Balanced, Turbo, Custom }
public enum FanRole { Fan, Pump }
public enum TempSource { Cpu, CpuGpu }

public sealed record FanChannelConfig(int Index, string Name, FanRole Role, TempSource Source);

/// <summary>Fan curves: duty % at 30, 40 … 100 °C, linearly interpolated.</summary>
public static class FanCurves
{
    public static readonly int[] Temps = [30, 40, 50, 60, 70, 80, 90, 100];
    public static readonly int[] Silent = [30, 30, 32, 40, 55, 75, 100, 100];
    public static readonly int[] Balanced = [35, 35, 40, 50, 65, 80, 100, 100];
    public static readonly int[] Turbo = [70, 75, 80, 85, 95, 100, 100, 100];

    /// <summary>Lowest duty RigHelper ever sets on a fan (some fans stop below ~20 %).</summary>
    public const int FloorPercent = 30;

    /// <summary>Above these, every controlled fan goes to 100 % regardless of the curve.</summary>
    public const float CpuEmergencyC = 90, GpuEmergencyC = 85;

    public static int[] For(FanMode mode, int[] custom) => mode switch
    {
        FanMode.Silent => Silent,
        FanMode.Turbo => Turbo,
        FanMode.Custom => custom.Length == Temps.Length ? custom : Balanced,
        _ => Balanced,
    };

    public static float Evaluate(int[] curve, float temp)
    {
        if (temp <= Temps[0]) return curve[0];
        for (var i = 1; i < Temps.Length; i++)
        {
            if (temp > Temps[i]) continue;
            var f = (temp - Temps[i - 1]) / (Temps[i] - Temps[i - 1]);
            return curve[i - 1] + f * (curve[i] - curve[i - 1]);
        }
        return curve[^1];
    }

    /// <summary>
    /// Next duty for one fan. Rises quickly (+15 %/step) but falls gently (−5 %/step) and only once the
    /// temperature has dropped 3 °C below what the current duty needs, so fans don't hunt up and down.
    /// </summary>
    public static float Step(int[] curve, float temp, float current, bool emergency)
    {
        if (emergency) return 100;
        var target = Math.Max(FloorPercent, Evaluate(curve, temp));
        if (target >= current) return Math.Min(target, current + 15);
        var relaxed = Math.Max(FloorPercent, Evaluate(curve, temp + 3));
        return relaxed < current ? Math.Max(relaxed, current - 5) : current;
    }
}

/// <summary>
/// Applies the selected fan mode on every sensor update. Safety: pumps are never touched; a missing CPU
/// reading or a stalled fan hands that header back to the BIOS; hot CPU/GPU forces 100 %; Auto and exit
/// restore BIOS control for every header.
/// </summary>
public sealed class FanControlService
{
    private const int StallTicks = 3;

    private readonly SensorHub _hub;
    private readonly Lock _gate = new();
    private readonly Dictionary<int, float> _duty = [];
    private readonly Dictionary<int, int> _stalls = [];
    private readonly HashSet<int> _disabled = [];
    private readonly Dictionary<int, float> _logged = [];
    private FanMode _mode;
    private int[] _custom;
    private IReadOnlyList<FanChannelConfig> _channels;
    private bool _biosHasControl = true;

    public FanControlService(SensorHub hub, FanMode mode, int[] custom, IReadOnlyList<FanChannelConfig> channels)
    {
        _hub = hub;
        _mode = mode;
        _custom = custom;
        _channels = channels;
        hub.Updated += OnSensors;
    }

    /// <summary>Raised when a fan was handed back to the BIOS because of a problem (message for the user).</summary>
    public event Action<string>? Problem;

    public FanMode Mode => _mode;

    public void Configure(FanMode mode, int[] custom, IReadOnlyList<FanChannelConfig> channels)
    {
        lock (_gate)
        {
            _mode = mode;
            _custom = custom;
            _channels = channels;
            _disabled.Clear();
            _stalls.Clear();
            foreach (var pump in channels.Where(c => c.Role == FanRole.Pump)) Release(pump.Index);
            if (mode == FanMode.Auto) ReleaseAll();
        }
        Log.Info($"Fan mode: {mode}");
    }

    private void OnSensors(SensorSnapshot s)
    {
        lock (_gate)
        {
            if (_mode == FanMode.Auto || !s.Elevated) return;
            if (s.CpuTemp is not { } cpu)
            {
                if (!_biosHasControl) { Log.Warn("No CPU temperature: fans back to BIOS"); ReleaseAll(); }
                return;
            }
            var gpu = s.GpuTemp ?? 0;
            var emergency = cpu >= FanCurves.CpuEmergencyC || gpu >= FanCurves.GpuEmergencyC;
            var curve = FanCurves.For(_mode, _custom);

            foreach (var reading in s.Channels)
            {
                var config = _channels.FirstOrDefault(c => c.Index == reading.Index);
                if (config is null || config.Role == FanRole.Pump || _disabled.Contains(reading.Index)) continue;

                var temp = config.Source == TempSource.CpuGpu ? Math.Max(cpu, gpu) : cpu;
                // Taking over from the BIOS: jump straight to the curve (the BIOS duty can't be read reliably).
                var takingOver = !_duty.TryGetValue(reading.Index, out var current);
                var next = takingOver
                    ? (emergency ? 100 : Math.Max(FanCurves.FloorPercent, FanCurves.Evaluate(curve, temp)))
                    : FanCurves.Step(curve, temp, current, emergency);

                // Stall watchdog: a fan that reads 0 RPM while we ask for ≥ 40 % goes back to the BIOS.
                if (next >= 40 && reading.Rpm < 1)
                {
                    var n = _stalls[reading.Index] = _stalls.GetValueOrDefault(reading.Index) + 1;
                    if (n >= StallTicks)
                    {
                        Release(reading.Index);
                        _disabled.Add(reading.Index);
                        var msg = $"{config.Name} reads 0 RPM, so it was handed back to the BIOS.";
                        Log.Warn(msg);
                        Problem?.Invoke(msg);
                        continue;
                    }
                }
                else _stalls[reading.Index] = 0;

                if (!takingOver && Math.Abs(next - current) < 0.5f) continue;
                if (_hub.SetFanDuty(reading.Index, next))
                {
                    if (!_logged.TryGetValue(reading.Index, out var last) || Math.Abs(last - next) >= 10 || next >= 100 != last >= 100)
                    {
                        Log.Info($"{config.Name}: {next:0}% at {temp:0}°C ({reading.Rpm:0} RPM){(emergency ? " [hot: full speed]" : "")}");
                        _logged[reading.Index] = next;
                    }
                    _duty[reading.Index] = next;
                    _biosHasControl = false;
                }
            }
        }
    }

    private void Release(int index)
    {
        _hub.SetFanDuty(index, null);
        _duty.Remove(index);
    }

    private void ReleaseAll()
    {
        _hub.RestoreAllFans();
        if (_duty.Count > 0) Log.Info("All fans back on BIOS control");
        _duty.Clear();
        _logged.Clear();
        _biosHasControl = true;
    }

    /// <summary>Back to BIOS control (call on exit).</summary>
    public void Stop()
    {
        lock (_gate)
        {
            _hub.Updated -= OnSensors;
            ReleaseAll();
        }
    }
}
