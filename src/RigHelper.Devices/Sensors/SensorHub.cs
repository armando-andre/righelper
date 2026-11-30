using LibreHardwareMonitor.Hardware;
using RigHelper.Core;

namespace RigHelper.Devices.Sensors;

/// <summary>A motherboard fan header that has a fan on it: 1-based index, live RPM and current duty %.</summary>
public sealed record FanChannelReading(int Index, float Rpm, float? Duty);

public sealed record SensorSnapshot(float? CpuTemp, float? GpuTemp, bool Elevated)
{
    public float? CpuLoad { get; init; }
    public float? CpuClockMhz { get; init; }
    public float? GpuLoad { get; init; }
    public float? GpuClockMhz { get; init; }
    public IReadOnlyList<FanChannelReading> Channels { get; init; } = [];
}

/// <summary>
/// Polls the sensors in the background: the NVIDIA GPU through NVML (cheap, no admin), the CPU and the
/// motherboard fan headers through LibreHardwareMonitor (admin + PawnIO). Only what RigHelper shows or
/// acts on is read; the SSD and the CPU's integrated GPU are not polled.
/// </summary>
public sealed class SensorHub : IDisposable
{
    private readonly Computer _computer;
    private readonly NvidiaGpu? _nvidia;
    private readonly bool _elevated;
    private readonly Lock _gate = new();
    private readonly Dictionary<int, IControl> _controls = [];
    private Timer? _timer;
    private bool _opened;
    private int _busy;

    public SensorSnapshot? Latest { get; private set; }

    /// <summary>Raised on a background thread after every poll.</summary>
    public event Action<SensorSnapshot>? Updated;

    public SensorHub(bool elevated)
    {
        _elevated = elevated;
        _nvidia = NvidiaGpu.TryOpen();
        _computer = new Computer
        {
            IsGpuEnabled = _nvidia is null, // fallback only: LHM's GPU update is ~500x more expensive
            IsCpuEnabled = elevated,
            IsMotherboardEnabled = elevated,
        };
    }

    public void Start(TimeSpan interval) =>
        _timer = new Timer(_ => Poll(), null, TimeSpan.Zero, interval);

    private void Poll()
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1) return; // previous poll still running
        try
        {
            SensorSnapshot snapshot;
            lock (_gate)
            {
                if (!_opened) { _computer.Open(); _opened = true; Log.Info($"Sensors opened (elevated: {_elevated}, NVML: {_nvidia is not null})"); }
                snapshot = Read();
            }
            Latest = snapshot;
            Updated?.Invoke(snapshot);
        }
        catch (Exception ex)
        {
            Log.Error("Sensor poll failed", ex);
        }
        finally
        {
            Volatile.Write(ref _busy, 0);
        }
    }

    private SensorSnapshot Read()
    {
        float? cpuTemp = null, cpuLoad = null, cpuClock = null;
        var (gpuTemp, gpuLoad, gpuClock) = _nvidia?.Read() ?? default;
        var channels = new List<FanChannelReading>(4);

        foreach (var hw in _computer.Hardware)
        {
            hw.Update();
            foreach (var sub in hw.SubHardware) sub.Update();

            switch (hw.HardwareType)
            {
                case HardwareType.Cpu:
                    cpuTemp ??= Find(hw, SensorType.Temperature, "Core (Tctl/Tdie)") ?? First(hw, SensorType.Temperature);
                    cpuLoad ??= Find(hw, SensorType.Load, "CPU Total");
                    cpuClock ??= FastestCore(hw);
                    break;
                case HardwareType.GpuNvidia: // only when NVML is unavailable
                    gpuTemp ??= Find(hw, SensorType.Temperature, "GPU Core");
                    gpuLoad ??= Find(hw, SensorType.Load, "GPU Core");
                    gpuClock ??= Find(hw, SensorType.Clock, "GPU Core");
                    break;
                case HardwareType.Motherboard:
                    // Pair "Fan #n" RPM with "Fan #n" control (verified 1:1 on this IT8689E, 2026-11-30).
                    // A header seen spinning once stays listed at 0 RPM, so the stall watchdog can notice it.
                    foreach (var sub in hw.SubHardware)
                    {
                        foreach (var fan in sub.Sensors)
                        {
                            if (fan.SensorType != SensorType.Fan || fan.Value is not { } rpm || !TryIndex(fan.Name, out var index)) continue;
                            if (rpm <= 0 && !_controls.ContainsKey(index)) continue;
                            var control = Control(sub, fan.Name);
                            if (control?.Control is null) continue;
                            _controls[index] = control.Control;
                            channels.Add(new FanChannelReading(index, rpm, control.Value));
                        }
                    }
                    break;
            }
        }
        return new SensorSnapshot(cpuTemp, gpuTemp, _elevated)
        {
            CpuLoad = cpuLoad, CpuClockMhz = cpuClock, GpuLoad = gpuLoad, GpuClockMhz = gpuClock, Channels = channels,
        };
    }

    /// <summary>Fastest core right now (what a "CPU clock" readout usually means).</summary>
    private static float? FastestCore(IHardware hw)
    {
        float? max = null;
        foreach (var s in hw.Sensors)
            if (s.SensorType == SensorType.Clock && s.Value is { } v && s.Name.StartsWith("Core #", StringComparison.Ordinal) && (max is null || v > max))
                max = v;
        return max;
    }

    private static ISensor? Control(IHardware hw, string name)
    {
        foreach (var s in hw.Sensors)
            if (s.SensorType == SensorType.Control && s.Name == name) return s;
        return null;
    }

    private static bool TryIndex(string name, out int index) =>
        int.TryParse(name.AsSpan(name.LastIndexOf('#') + 1), out index);

    /// <summary>Sets a header's duty (percent), or hands it back to the BIOS when <paramref name="percent"/> is null.</summary>
    public bool SetFanDuty(int index, float? percent)
    {
        lock (_gate)
        {
            if (!_opened || !_controls.TryGetValue(index, out var control)) return false;
            try
            {
                if (percent is { } p) control.SetSoftware(Math.Clamp(p, 0, 100));
                else control.SetDefault();
                return true;
            }
            catch (Exception ex)
            {
                Log.Error($"Fan #{index}: setting duty failed", ex);
                return false;
            }
        }
    }

    /// <summary>Every header back to BIOS control.</summary>
    public void RestoreAllFans()
    {
        lock (_gate)
        {
            foreach (var (index, control) in _controls)
            {
                try { control.SetDefault(); }
                catch (Exception ex) { Log.Error($"Fan #{index}: restore failed", ex); }
            }
        }
    }

    private static float? Find(IHardware hw, SensorType type, string name)
    {
        foreach (var s in hw.Sensors)
            if (s.SensorType == type && s.Name == name) return s.Value;
        return null;
    }

    private static float? First(IHardware hw, SensorType type)
    {
        foreach (var s in hw.Sensors)
            if (s.SensorType == type && s.Value is not null) return s.Value;
        return null;
    }

    public void Dispose()
    {
        _timer?.Dispose();
        RestoreAllFans();
        lock (_gate)
        {
            if (_opened) _computer.Close();
            _opened = false;
            _nvidia?.Dispose();
        }
    }
}
