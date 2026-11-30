using RigHelper.Core;

namespace RigHelper;

internal static class Program
{
    private const string MutexName = @"Local\RigHelper.SingleInstance";
    internal const string ShowEventName = @"Local\RigHelper.Show";

    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(initiallyOwned: true, MutexName, out var isFirst);
        if (!isFirst)
        {
            // Already running: ask the running copy to show its window, then quit.
            if (EventWaitHandle.TryOpenExisting(ShowEventName, out var show)) using (show) show.Set();
            return;
        }

        Application.ThreadException += (_, e) => Log.Error("UI thread exception", e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Error("Unhandled exception", e.ExceptionObject as Exception);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        ApplicationConfiguration.Initialize();

        Log.Info($"RigHelper {Application.ProductVersion} starting (admin: {Environment.IsPrivilegedProcess})");
        var settings = SettingsStore.Load();
        using var app = new TrayApp(settings);
        Application.Run(app);
        Log.Info("RigHelper exited");
    }
}
