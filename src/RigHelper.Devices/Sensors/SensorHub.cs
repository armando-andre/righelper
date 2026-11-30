using LibreHardwareMonitor.Hardware;
using RigHelper.Core;

namespace RigHelper.Devices.Sensors;

public sealed record FanReading(string Id, string Name, float Rpm);

/// <summary>A motherboard fan header that has a fan on it: 1-based index, live RPM and current duty %.</summary>
public sealed record FanChannelReading(int Index, float Rpm, float? Duty);

public sealed record SensorSnapshot(
    float? CpuTemp,
    float? GpuTemp,
    float? SsdTemp,
    float? CpuPower,
    float? GpuPower,
    IReadOnlyList<FanReading> Fans,
    bool Elevated)
{
    public float? CpuLoad { get; init; }
    public float? CpuClockMhz { get; init; }
    public float? GpuLoad { get; init; }
    public float? GpuClockMhz { get; init; }
    public IReadOnlyList<FanChannelReading> Channels { get; init; } = [];

    /// <summary>SSD life left (%), from the drive's own health log (100 − "percentage used").</summary>
    public float? SsdLife { get; init; }

    /// <summary>Total data written to the SSD, in GB.</summary>
    public float? SsdWrittenGb { get; init; }
}

/// <summary>
/// Polls LibreHardwareMonitor in the background. CPU, motherboard (fans) and SSD sensors need admin + PawnIO;
/// without admin only the GPU is read.
/// </summary>
public sealed class SensorHub : IDisposable
{
    private readonly Computer _computer;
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
        _computer = new Computer
        {
            IsGpuEnabled = true,
            IsCpuEnabled = elevated,
            IsMotherboardEnabled = elevated,
            IsStorageEnabled = elevated,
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
                if (!_opened) { _computer.Open(); _opened = true; Log.Info($"Sensors opened (elevated: {_elevated})"); }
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
        float? cpuTemp = null, gpuTemp = null, ssdTemp = null, cpuPower = null, gpuPower = null;
        float? cpuLoad = null, cpuClock = null, gpuLoad = null, gpuClock = null, ssdLife = null, ssdWritten = null;
        var fans = new List<FanReading>();
        var channels = new List<FanChannelReading>();

        foreach (var hw in _computer.Hardware)
        {
            hw.Update();
            foreach (var sub in hw.SubHardware) sub.Update();

            switch (hw.HardwareType)
            {
                case HardwareType.Cpu:
                    cpuTemp ??= Find(hw, SensorType.Temperature, "Core (Tctl/Tdie)") ?? First(hw, SensorType.Temperature);
                    cpuPower ??= Find(hw, SensorType.Power, "Package");
                    cpuLoad ??= Find(hw, SensorType.Load, "CPU Total");
                    // Fastest core right now (what a "CPU clock" readout usually means).
                    cpuClock ??= hw.Sensors.Where(s => s.SensorType == SensorType.Clock && s.Name.StartsWith("Core #", StringComparison.Ordinal) && s.Value is not null)
                        .Select(s => s.Value).DefaultIfEmpty(null).Max();
                    break;
                case HardwareType.GpuNvidia:
                    gpuTemp ??= Find(hw, SensorType.Temperature, "GPU Core");
                    gpuPower ??= Find(hw, SensorType.Power, "GPU Package");
                    gpuLoad ??= Find(hw, SensorType.Load, "GPU Core");
                    gpuClock ??= Find(hw, SensorType.Clock, "GPU Core");
                    break;
                case HardwareType.Storage:
                    ssdTemp ??= Find(hw, SensorType.Temperature, "Composite Temperature") ?? First(hw, SensorType.Temperature);
                    ssdLife ??= Find(hw, SensorType.Level, "Life") ?? (Find(hw, SensorType.Level, "Percentage Used") is { } used ? 100 - used : null);
                    ssdWritten ??= Find(hw, SensorType.Data, "Data Written");
                    break;
                case HardwareType.Motherboard:
                    foreach (var sub in hw.SubHardware)
                    {
                        foreach (var s in sub.Sensors.Where(s => s.SensorType == SensorType.Fan && s.Value is > 0))
                            fans.Add(new FanReading(s.Identifier.ToString(), s.Name, s.Value!.Value));
                        // Pair "Fan #n" RPM with "Fan #n" control (verified 1:1 on this IT8689E, 2026-11-30).
                        // A header seen spinning once stays listed at 0 RPM, so the stall watchdog can notice it.
                        foreach (var fan in sub.Sensors.Where(s => s.SensorType == SensorType.Fan && s.Value is not null))
                        {
                            var control = sub.Sensors.FirstOrDefault(s => s.SensorType == SensorType.Control && s.Name == fan.Name);
                            if (control?.Control is null || !TryIndex(fan.Name, out var index)) continue;
                            if (fan.Value <= 0 && !_controls.ContainsKey(index)) continue;
                            _controls[index] = control.Control;
                            channels.Add(new FanChannelReading(index, fan.Value!.Value, control.Value));
                        }
                    }
                    break;
            }
        }
        return new SensorSnapshot(cpuTemp, gpuTemp, ssdTemp, cpuPower, gpuPower, fans, _elevated)
        {
            CpuLoad = cpuLoad, CpuClockMhz = cpuClock, GpuLoad = gpuLoad, GpuClockMhz = gpuClock, Channels = channels,
            SsdLife = ssdLife, SsdWrittenGb = ssdWritten,
        };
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

    private static float? Find(IHardware hw, SensorType type, string name) =>
        hw.Sensors.FirstOrDefault(s => s.SensorType == type && s.Name == name)?.Value;

    private static float? First(IHardware hw, SensorType type) =>
        hw.Sensors.FirstOrDefault(s => s.SensorType == type && s.Value is not null)?.Value;

    public void Dispose()
    {
        _timer?.Dispose();
        RestoreAllFans();
        lock (_gate)
        {
            if (_opened) _computer.Close();
            _opened = false;
        }
    }
}
