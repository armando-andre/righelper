using HidSharp;
using RigHelper.Core;

namespace RigHelper.Devices.Hid;

/// <summary>
/// One open HID collection that RigHelper writes feature reports to. Finds the right collection by
/// vendor/product id, feature-report length and (optionally) usage page. All IO is serialized.
/// Any failure closes the handle; the next call reopens it (handles unplug/replug).
/// </summary>
public sealed class HidPort : IDisposable
{
    private readonly int _vid, _pid, _featureLength;
    private readonly uint? _usagePage;
    private readonly Lock _io = new();
    private HidStream? _stream;
    private int _failures;

    public HidPort(string name, int vid, int pid, int featureLength, uint? usagePage = null)
    {
        Name = name;
        _vid = vid;
        _pid = pid;
        _featureLength = featureLength;
        _usagePage = usagePage;
    }

    public string Name { get; }
    public bool IsOpen => _stream is not null;

    /// <summary>True if the device is plugged in (does not open it).</summary>
    public bool IsPresent() => FindDevice() is not null;

    public bool TryOpen()
    {
        lock (_io) return _stream is not null || TryOpenLocked();
    }

    /// <summary>Sends feature reports in order (optionally spaced). False if not open or a write failed.</summary>
    public bool SetFeatures(IEnumerable<byte[]> reports, int gapMs = 0)
    {
        lock (_io)
        {
            if (_stream is null && !TryOpenLocked()) return false;
            try
            {
                var first = true;
                foreach (var report in reports)
                {
                    if (!first && gapMs > 0) Thread.Sleep(gapMs);
                    first = false;
                    _stream!.SetFeature(report);
                }
                _failures = 0;
                return true;
            }
            catch (Exception ex) when (ex is IOException or TimeoutException or ObjectDisposedException or UnauthorizedAccessException)
            {
                if (++_failures <= 3) Log.Warn($"[{Name}] write failed: {ex.Message}");
                CloseLocked();
                return false;
            }
        }
    }

    public bool SetFeature(byte[] report) => SetFeatures([report]);

    /// <summary>Reads a feature report (buffer[0] = report id).</summary>
    public byte[]? GetFeature(byte reportId)
    {
        lock (_io)
        {
            if (_stream is null && !TryOpenLocked()) return null;
            var buffer = new byte[_featureLength];
            buffer[0] = reportId;
            try { _stream!.GetFeature(buffer); return buffer; }
            catch (Exception ex) when (ex is IOException or TimeoutException or ObjectDisposedException)
            {
                Log.Warn($"[{Name}] read failed: {ex.Message}");
                CloseLocked();
                return null;
            }
        }
    }

    public void Close()
    {
        lock (_io) CloseLocked();
    }

    public void Dispose() => Close();

    private bool TryOpenLocked()
    {
        var device = FindDevice();
        if (device is null) return false;
        if (!device.TryOpen(out var stream)) { Log.Warn($"[{Name}] could not open HID collection"); return false; }
        stream.WriteTimeout = 500;
        stream.ReadTimeout = 500;
        _stream = stream;
        _failures = 0;
        Log.Info($"[{Name}] opened");
        return true;
    }

    private void CloseLocked()
    {
        try { _stream?.Dispose(); } catch (IOException) { }
        _stream = null;
    }

    private HidDevice? FindDevice()
    {
        try
        {
            return DeviceList.Local.GetHidDevices(_vid, _pid).FirstOrDefault(d =>
                d.GetMaxFeatureReportLength() == _featureLength && (_usagePage is null || UsagePage(d) == _usagePage));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"[{Name}] enumerate failed: {ex.Message}");
            return null;
        }
    }

    private static uint? UsagePage(HidDevice d)
    {
        try { return d.GetReportDescriptor().DeviceItems.SelectMany(i => i.Usages.GetAllValues()).Select(u => u >> 16).FirstOrDefault(); }
        catch (Exception) { return null; }
    }
}
