using System.Diagnostics;
using System.Text;

namespace RigHelper.Updates.WinUtil;

/// <summary>A WinUtil catalog app that is installed here.</summary>
/// <param name="Available">Newer version winget offers, or null when it's current.</param>
public sealed record InstalledApp(WinUtilApp App, string Version, string? Available);

/// <summary>
/// WinUtil's "Show Installed Apps": runs <c>winget list</c> and keeps the apps from WinUtil's catalog. Unlike WinUtil
/// it also keeps winget's "Available" column, so RigHelper can show which ones have an upgrade.
/// </summary>
public static class InstalledApps
{
    public static async Task<IReadOnlyList<InstalledApp>> FindAsync(WinUtilCatalog catalog, CancellationToken ct = default)
    {
        var psi = new ProcessStartInfo("winget", "list --accept-source-agreements --disable-interactivity")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
        };
        using var p = Process.Start(psi) ?? throw new InvalidOperationException("winget could not start");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromMinutes(2));
        var stdout = p.StandardOutput.ReadToEndAsync(timeout.Token);
        _ = p.StandardError.ReadToEndAsync(timeout.Token);
        await p.WaitForExitAsync(timeout.Token);
        if (p.ExitCode != 0) throw new InvalidOperationException($"winget list failed (exit code {p.ExitCode})");
        return Match(catalog, WingetParser.ParseList(await stdout));
    }

    public static IReadOnlyList<InstalledApp> Match(WinUtilCatalog catalog, IReadOnlyList<WingetPackage> installed)
    {
        // winget can list one id twice (x64 + x86, per-user + machine); show the app once, with an upgrade if any copy has one.
        var byId = installed.GroupBy(i => i.Id, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(i => i.Available.Length > 0).First(), StringComparer.OrdinalIgnoreCase);
        return catalog.Apps
            .Where(a => a.WingetId.Length > 0 && byId.ContainsKey(a.WingetId))
            .Select(a =>
            {
                var pkg = byId[a.WingetId];
                return new InstalledApp(a, pkg.Version, pkg.Available.Length > 0 ? pkg.Available : null);
            })
            .OrderBy(i => i.Available is null)
            .ThenBy(i => i.App.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
