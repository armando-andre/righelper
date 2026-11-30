using RigHelper.Core;

namespace RigHelper;

internal static class Program
{
    private const string MutexName = @"Local\RigHelper.SingleInstance";
    internal const string ShowEventName = @"Local\RigHelper.Show";

    /// <summary>
    /// Arguments: --restart (this copy replaces one that is quitting, e.g. the admin restart);
    /// --screenshot DIR (developer: save screenshots of the windows and quit).
    /// </summary>
    [STAThread]
    private static void Main(string[] args)
    {
        var restart = args.Contains("--restart");
        var shotIndex = Array.IndexOf(args, "--screenshot");
        var screenshotDir = shotIndex >= 0 && shotIndex + 1 < args.Length ? args[shotIndex + 1] : null;

        using var mutex = new Mutex(initiallyOwned: true, MutexName, out var isFirst);
        if (!isFirst && restart)
        {
            // The previous copy is shutting down; wait for it to let go.
            try { isFirst = mutex.WaitOne(TimeSpan.FromSeconds(10)); }
            catch (AbandonedMutexException) { isFirst = true; }
        }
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
        using var app = new TrayApp(settings, screenshotDir);
        Application.Run(app);
        Log.Info("RigHelper exited");
    }
}
