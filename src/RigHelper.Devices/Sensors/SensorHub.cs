using LibreHardwareMonitor.Hardware;
using RigHelper.Core;

namespace RigHelper.Devices.Sensors;

public sealed record FanReading(string Id, string Name, float Rpm);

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
        float? cpuLoad = null, cpuClock = null, gpuLoad = null, gpuClock = null;
        var fans = new List<FanReading>();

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
                    break;
                case HardwareType.Motherboard:
                    foreach (var sub in hw.SubHardware)
                    foreach (var s in sub.Sensors.Where(s => s.SensorType == SensorType.Fan && s.Value is > 0))
                        fans.Add(new FanReading(s.Identifier.ToString(), s.Name, s.Value!.Value));
                    break;
            }
        }
        return new SensorSnapshot(cpuTemp, gpuTemp, ssdTemp, cpuPower, gpuPower, fans, _elevated)
        {
            CpuLoad = cpuLoad, CpuClockMhz = cpuClock, GpuLoad = gpuLoad, GpuClockMhz = gpuClock,
        };
    }

    private static float? Find(IHardware hw, SensorType type, string name) =>
        hw.Sensors.FirstOrDefault(s => s.SensorType == type && s.Name == name)?.Value;

    private static float? First(IHardware hw, SensorType type) =>
        hw.Sensors.FirstOrDefault(s => s.SensorType == type && s.Value is not null)?.Value;

    public void Dispose()
    {
        _timer?.Dispose();
        lock (_gate)
        {
            if (_opened) _computer.Close();
            _opened = false;
        }
    }
}
