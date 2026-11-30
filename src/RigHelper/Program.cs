using RigHelper.Core;

namespace RigHelper;

internal static class Program
{
    private const string MutexName = @"Local\RigHelper.SingleInstance";

    /// <summary>Set by the app: hands every fan back to the BIOS. Called if RigHelper crashes.</summary>
    internal static Action? EmergencyRestore;

    private static void Crash(string where, Exception? ex)
    {
        Log.Error(where, ex);
        try { EmergencyRestore?.Invoke(); Log.Info("Fans handed back to BIOS after the error"); }
        catch (Exception restoreError) { Log.Error("Emergency fan restore failed", restoreError); }
    }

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

        // Already running (possibly as admin): just bring its window up.
        if (!restart && screenshotDir is null && Signals.TrySet(Signals.Show)) return;

        // Installed copy opened without admin rights (e.g. from the Start menu): start the elevated task, then show it.
        if (!Environment.IsPrivilegedProcess && Startup.IsInstalledCopy && !args.Contains("--no-task") && Startup.RunTask())
        {
            for (var i = 0; i < 40 && !Signals.TrySet(Signals.Show); i++) Thread.Sleep(250);
            return;
        }

        Mutex mutex;
        bool isFirst;
        try { mutex = new Mutex(initiallyOwned: true, MutexName, out isFirst); }
        catch (UnauthorizedAccessException) { return; } // an admin copy owns it
        using var _ = mutex;
        if (!isFirst && restart)
        {
            // The previous copy is shutting down; wait for it to let go.
            try { isFirst = mutex.WaitOne(TimeSpan.FromSeconds(10)); }
            catch (AbandonedMutexException) { isFirst = true; }
        }
        if (!isFirst)
        {
            Signals.TrySet(Signals.Show);
            return;
        }

        Application.ThreadException += (_, e) => Log.Error("UI thread exception", e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Crash("Unhandled exception", e.ExceptionObject as Exception);
        AppDomain.CurrentDomain.ProcessExit += (_, _) => EmergencyRestore?.Invoke();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        ApplicationConfiguration.Initialize();

        Log.Info($"RigHelper {Application.ProductVersion} starting (admin: {Environment.IsPrivilegedProcess})");
        var settings = SettingsStore.Load();
        if (args.Contains("--tray")) settings.StartMinimized = true;
        using var app = new TrayApp(settings, screenshotDir);
        Application.Run(app);
        Log.Info("RigHelper exited");
    }
}
