using HidSharp;
using RigHelper.Core;

namespace RigHelper.Devices.Lighting;

/// <summary>
/// Listens (read-only) to the KM10 mouse's vendor input collection. Each DPI button press sends
/// <c>07 01 C&lt;level&gt; &lt;value&gt;</c>: level 1–5 and a value that looks like DPI/100
/// (seen 2026-11-30: 12, 24, 35, 55, 100). Nothing is ever written to the mouse here.
/// </summary>
public sealed class MouseDpiListener : IDisposable
{
    private readonly Thread _thread;
    private volatile bool _stopping;

    public MouseDpiListener()
    {
        _thread = new Thread(Run) { IsBackground = true, Name = "RigHelper mouse DPI" };
        _thread.Start();
    }

    /// <summary>Raised on a background thread: (level 1–5, raw value ≈ DPI/100).</summary>
    public event Action<int, int>? DpiChanged;

    public static (int Level, int Value)? Parse(ReadOnlySpan<byte> report) =>
        report.Length >= 4 && report[0] == 0x07 && report[1] == 0x01 && (report[2] & 0xF0) == 0xC0
            ? (report[2] & 0x0F, report[3])
            : null;

    private void Run()
    {
        while (!_stopping)
        {
            var device = DeviceList.Local.GetHidDevices(0x3402, 0x0201)
                .FirstOrDefault(d => d.GetMaxInputReportLength() == 8 && d.GetMaxFeatureReportLength() == 0 && IsVendor(d));
            if (device is null || !device.TryOpen(out var stream)) { Sleep(5000); continue; }
            using (stream)
            {
                stream.ReadTimeout = Timeout.Infinite;
                var buffer = new byte[device.GetMaxInputReportLength()];
                try
                {
                    while (!_stopping)
                    {
                        var n = stream.Read(buffer);
                        if (Parse(buffer.AsSpan(0, n)) is { } dpi)
                        {
                            Log.Info($"Mouse DPI level {dpi.Level} (value {dpi.Value})");
                            DpiChanged?.Invoke(dpi.Level, dpi.Value);
                        }
                    }
                }
                catch (Exception ex) when (ex is IOException or ObjectDisposedException or TimeoutException) { }
            }
            Sleep(2000); // unplugged: look again shortly
        }
    }

    private static bool IsVendor(HidDevice d)
    {
        try { return d.GetReportDescriptor().DeviceItems.SelectMany(i => i.Usages.GetAllValues()).Any(u => u >> 16 == 0xFF00); }
        catch (Exception) { return false; }
    }

    private void Sleep(int ms)
    {
        for (var waited = 0; waited < ms && !_stopping; waited += 250) Thread.Sleep(250);
    }

    public void Dispose() => _stopping = true; // background thread; exits with the process
}
