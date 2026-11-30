using System.Runtime.InteropServices;
using RigHelper.Core;

namespace RigHelper.Devices.Sensors;

/// <summary>
/// GPU temperature, load and clock straight from NVIDIA's driver library (nvml.dll, installed with the driver).
/// Three NVML calls cost ~0.1 ms, where a full LibreHardwareMonitor GPU update (36 sensors) cost ~50 ms CPU
/// and ~110 ms wall time on the RTX 5070 (measured 2026-11-30). No admin rights needed.
/// </summary>
internal sealed partial class NvidiaGpu : IDisposable
{
    private const int Success = 0, TemperatureGpu = 0, ClockGraphics = 0;

    private readonly IntPtr _device;
    private bool _open;

    private NvidiaGpu(IntPtr device)
    {
        _device = device;
        _open = true;
    }

    /// <summary>The first NVIDIA GPU, or null if there is no NVIDIA driver.</summary>
    public static NvidiaGpu? TryOpen()
    {
        try
        {
            if (nvmlInit_v2() != Success) return null;
            if (nvmlDeviceGetHandleByIndex_v2(0, out var device) == Success) return new NvidiaGpu(device);
            _ = nvmlShutdown();
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            Log.Info($"NVML not available ({ex.GetType().Name}); using LibreHardwareMonitor for the GPU");
        }
        return null;
    }

    public (float? Temp, float? Load, float? ClockMhz) Read()
    {
        if (!_open) return default;
        float? temp = nvmlDeviceGetTemperature(_device, TemperatureGpu, out var t) == Success ? t : null;
        float? load = nvmlDeviceGetUtilizationRates(_device, out var u) == Success ? u.Gpu : null;
        float? clock = nvmlDeviceGetClockInfo(_device, ClockGraphics, out var c) == Success ? c : null;
        return (temp, load, clock);
    }

    public void Dispose()
    {
        if (!_open) return;
        _open = false;
        _ = nvmlShutdown();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Utilization { public uint Gpu, Memory; }

    // nvml.dll lives in System32; never load it from anywhere else (RigHelper runs elevated).
    private const string Nvml = "nvml.dll";

    [LibraryImport(Nvml), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int nvmlInit_v2();

    [LibraryImport(Nvml), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int nvmlShutdown();

    [LibraryImport(Nvml), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int nvmlDeviceGetHandleByIndex_v2(uint index, out IntPtr device);

    [LibraryImport(Nvml), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int nvmlDeviceGetTemperature(IntPtr device, int sensor, out uint temp);

    [LibraryImport(Nvml), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int nvmlDeviceGetUtilizationRates(IntPtr device, out Utilization utilization);

    [LibraryImport(Nvml), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int nvmlDeviceGetClockInfo(IntPtr device, int clockType, out uint mhz);
}
