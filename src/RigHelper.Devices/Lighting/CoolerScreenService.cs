using RigHelper.Core;
using RigHelper.Devices.Sensors;

namespace RigHelper.Devices.Lighting;

/// <summary>What the AW5D screen shows. Hottest = whichever of CPU and GPU is warmer right now.</summary>
public enum ScreenSource { Cpu, Gpu, Hottest }

/// <summary>Feeds the AW5D screen once per cycle from the latest sensor snapshot.</summary>
public sealed class CoolerScreenService : IDisposable
{
    private readonly Aw5Screen _screen = new();
    private readonly Func<SensorSnapshot?> _sensors;
    private readonly Thread _thread;
    private readonly AutoResetEvent _wake = new(false);
    private volatile bool _stopping, _paused;
    private volatile ScreenSource _source;
    private long _resumeAt;

    public CoolerScreenService(ScreenSource source, Func<SensorSnapshot?> sensors)
    {
        _source = source;
        _sensors = sensors;
        _thread = new Thread(Run) { IsBackground = true, Name = "RigHelper cooler screen" };
        _thread.Start();
    }

    public ScreenSource Source { get => _source; set { _source = value; _wake.Set(); } }

    /// <summary>The reading currently on the glass, for the UI ("–" when the cooler shows its own).</summary>
    public (int Temp, int Load, int Mhz)? Showing { get; private set; }

    public void Pause()
    {
        _paused = true;
        _screen.Close();
    }

    /// <summary>Waits 3 s after wake before writing again (the USB stack is still rebuilding).</summary>
    public void Resume()
    {
        Interlocked.Exchange(ref _resumeAt, Environment.TickCount64 + 3000);
        _paused = false;
        _wake.Set();
    }

    private void Run()
    {
        Thread.Sleep(2000); // let the first sensor poll land
        while (!_stopping)
        {
            try { Tick(); }
            catch (Exception ex) { Log.Error("Cooler screen tick failed", ex); }
            _wake.WaitOne(Protocols.Aw5Protocol.CycleMs);
        }
    }

    private void Tick()
    {
        if (_paused || Environment.TickCount64 < Interlocked.Read(ref _resumeAt)) return;
        var s = _sensors();
        var source = _source == ScreenSource.Hottest
            ? ((s?.GpuTemp ?? 0) > (s?.CpuTemp ?? 0) ? ScreenSource.Gpu : ScreenSource.Cpu)
            : _source;
        var reading = source switch
        {
            ScreenSource.Cpu when s?.CpuTemp is { } t => (Round(t), Round(s.CpuLoad), Round(s.CpuClockMhz)),
            ScreenSource.Gpu when s?.GpuTemp is { } t => (Round(t), Round(s.GpuLoad), Round(s.GpuClockMhz)),
            _ => ((int, int, int)?)null,
        };
        if (reading is not { } r) { Showing = null; return; } // no reading (e.g. CPU sensors need admin)
        Showing = _screen.Render(r.Item1, r.Item2, r.Item3) ? r : null;
    }

    private static int Round(float? v) => v is { } f && float.IsFinite(f) ? (int)MathF.Round(f) : 0;

    private int _disposed;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1) return;
        _stopping = true;
        _wake.Set();
        _thread.Join(3000);
        _screen.Dispose();
        _wake.Dispose();
    }
}
