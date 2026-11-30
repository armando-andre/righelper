using System.Runtime;
using System.Runtime.InteropServices;

namespace RigHelper;

/// <summary>
/// Gives memory back to Windows once RigHelper goes quiet (window hidden, update check done): a compacting GC
/// that returns freed heap to the OS, then a working-set trim. While it sits in the tray it touches only a few
/// pages every couple of seconds, so trimmed pages are rarely needed again.
/// </summary>
internal static partial class Memory
{
    private const int DelayMs = 5_000;
    private static System.Threading.Timer? _timer;

    /// <summary>Trims a few seconds from now; repeated calls just push it back.</summary>
    public static void TrimSoon()
    {
        var timer = _timer ??= new System.Threading.Timer(_ => Trim());
        timer.Change(DelayMs, Timeout.Infinite);
    }

    private static void Trim()
    {
        GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        _ = SetProcessWorkingSetSize(GetCurrentProcess(), -1, -1);
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("kernel32.dll")]
    private static partial IntPtr GetCurrentProcess();

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetProcessWorkingSetSize(IntPtr process, nint min, nint max);
}
