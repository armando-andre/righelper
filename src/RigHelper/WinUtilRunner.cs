using System.ComponentModel;
using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using RigHelper.Core;

namespace RigHelper;

/// <summary>
/// Runs WinUtil in a visible admin console (Assets/winutil-run.ps1). When RigHelper is elevated the console starts
/// without a UAC prompt, so the files it runs go to a folder only administrators can change; otherwise the UAC prompt
/// is the gate and the user's local folder is used.
/// </summary>
internal static class WinUtilRunner
{
    private static readonly UTF8Encoding Utf8Bom = new(encoderShouldEmitUTF8Identifier: true);

    /// <summary>Starts the console. Returns null if the UAC prompt was declined.</summary>
    /// <param name="selections">WinUtil keys for its headless run (tweaks, toggles on, apps, AppX).</param>
    public static Process? Start(string title, string winutilText, IReadOnlyList<string> selections,
        IReadOnlyList<string>? togglesOn = null, IReadOnlyList<string>? togglesOff = null, bool updatesRecommended = false, bool checkOnly = false)
    {
        var dir = RunDir();
        // Fresh files each run, so each one gets the folder's permissions.
        foreach (var old in Directory.EnumerateFiles(dir)) File.Delete(old);
        // PowerShell 5.1 reads BOM-less files as ANSI; WinUtil has non-ASCII text.
        var script = Path.Combine(dir, "winutil.ps1");
        File.WriteAllText(script, winutilText, Utf8Bom);
        var runner = Path.Combine(dir, "winutil-run.ps1");
        using (var res = typeof(WinUtilRunner).Assembly.GetManifestResourceStream("winutil-run.ps1")!)
        using (var file = File.Create(runner))
            res.CopyTo(file);

        var args = new StringBuilder($"-NoProfile -ExecutionPolicy Bypass -File \"{runner}\" -Script \"{script}\" -Title \"{title}\" -LogDir \"{AppPaths.LogDir}\"");
        if (selections.Count > 0)
        {
            var config = Path.Combine(dir, "config.json");
            File.WriteAllText(config, JsonSerializer.Serialize(selections));
            args.Append($" -Config \"{config}\"");
        }
        if (togglesOn is { Count: > 0 }) args.Append($" -ToggleOn \"{string.Join(',', togglesOn)}\"");
        if (togglesOff is { Count: > 0 }) args.Append($" -ToggleOff \"{string.Join(',', togglesOff)}\"");
        if (updatesRecommended) args.Append(" -UpdatesRecommended");
        if (checkOnly) args.Append(" -Check");

        var psi = new ProcessStartInfo("powershell.exe", args.ToString()) { UseShellExecute = true };
        if (!Environment.IsPrivilegedProcess) psi.Verb = "runas";
        try
        {
            var p = Process.Start(psi);
            Log.Info($"WinUtil run started: {title} ({selections.Count} selection(s), {togglesOn?.Count ?? 0} toggle(s) on, {togglesOff?.Count ?? 0} off, updates {(updatesRecommended ? "Recommended" : "unchanged")})");
            return p;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            Log.Info($"WinUtil run cancelled at the UAC prompt: {title}");
            return null;
        }
    }

    private static string RunDir()
    {
        if (!Environment.IsPrivilegedProcess)
        {
            Directory.CreateDirectory(Updates.WinUtil.WinUtilScript.CacheDir);
            return Updates.WinUtil.WinUtilScript.CacheDir;
        }

        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "RigHelper", "winutil");
        var admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        var system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
        var info = new DirectoryInfo(dir);
        if (info.Exists)
        {
            // Someone without admin rights could have made this folder first and kept the right to change it.
            var owner = info.GetAccessControl().GetOwner(typeof(SecurityIdentifier));
            if (owner != admins && owner != system)
                throw new UnauthorizedAccessException($"{dir} is owned by {owner}, not Administrators. Delete it and try again.");
        }

        var security = new DirectorySecurity();
        security.SetOwner(admins);
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        const InheritanceFlags inherit = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
        security.AddAccessRule(new FileSystemAccessRule(admins, FileSystemRights.FullControl, inherit, PropagationFlags.None, AccessControlType.Allow));
        security.AddAccessRule(new FileSystemAccessRule(system, FileSystemRights.FullControl, inherit, PropagationFlags.None, AccessControlType.Allow));
        security.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null),
            FileSystemRights.ReadAndExecute, inherit, PropagationFlags.None, AccessControlType.Allow));
        if (info.Exists) info.SetAccessControl(security);
        else info.Create(security);
        return dir;
    }
}
