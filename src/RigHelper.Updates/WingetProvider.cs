using System.Diagnostics;
using System.Text;

namespace RigHelper.Updates;

/// <summary>Lists app upgrades known to winget (read-only: runs "winget upgrade" without an id).</summary>
public sealed class WingetProvider : IUpdateProvider
{
    public string Name => "winget";

    public async Task<IReadOnlyList<UpdateStatus>> CheckAsync(SystemInventory inventory, CancellationToken ct)
    {
        var psi = new ProcessStartInfo("winget", "upgrade --source winget --disable-interactivity --accept-source-agreements")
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
        await p.WaitForExitAsync(timeout.Token);

        return WingetParser.Parse(await stdout)
            .Select(u => new UpdateStatus($"app:{u.Id}", ComponentKind.App, u.Name, u.Version, u.Available, UpdateState.UpdateAvailable, Name,
                Note: $"winget upgrade --id {u.Id}"))
            .ToList();
    }
}
