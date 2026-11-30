using System.Diagnostics;
using RigHelper.Core;

namespace RigHelper;

/// <summary>
/// The installed copy (C:\Program Files\RigHelper) runs elevated through the "RigHelper" scheduled task,
/// created by tools\install.ps1. Starting the task needs no UAC prompt.
/// </summary>
internal static class Startup
{
    public const string TaskName = "RigHelper";
    public static readonly string InstallDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "RigHelper");

    public static bool IsInstalledCopy =>
        string.Equals(Path.GetDirectoryName(Environment.ProcessPath), InstallDir, StringComparison.OrdinalIgnoreCase);

    public static bool TaskExists() => Schtasks($"/Query /TN \"{TaskName}\"") == 0;

    /// <summary>Starts the elevated task (used when the installed copy was opened without admin rights).</summary>
    public static bool RunTask() => Schtasks($"/Run /TN \"{TaskName}\"") == 0;

    public static bool IsTaskEnabled()
    {
        var output = SchtasksOutput($"/Query /TN \"{TaskName}\" /FO LIST");
        return output is not null && !output.Contains("Disabled", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Turns "start at logon" on or off (needs admin, which the installed copy has).</summary>
    public static bool SetTaskEnabled(bool enabled)
    {
        var ok = Schtasks($"/Change /TN \"{TaskName}\" {(enabled ? "/ENABLE" : "/DISABLE")}") == 0;
        Log.Info($"Run at startup {(enabled ? "on" : "off")}: {(ok ? "ok" : "failed")}");
        return ok;
    }

    private static int Schtasks(string args)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo("schtasks.exe", args) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true });
            if (p is null) return -1;
            p.WaitForExit(10_000);
            return p.ExitCode;
        }
        catch (System.ComponentModel.Win32Exception) { return -1; }
    }

    private static string? SchtasksOutput(string args)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo("schtasks.exe", args) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true });
            if (p is null) return null;
            var text = p.StandardOutput.ReadToEnd();
            p.WaitForExit(10_000);
            return p.ExitCode == 0 ? text : null;
        }
        catch (System.ComponentModel.Win32Exception) { return null; }
    }
}
