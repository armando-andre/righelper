using RigHelper.Core;
using RigHelper.Updates;

// Usage: RigHelper.Probe updates
var command = args.FirstOrDefault() ?? "help";
switch (command)
{
    case "updates":
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("RigHelper/0.1");
        var settings = new UpdateSettings();
        var checker = new UpdateChecker(
            [new NvidiaProvider(http, settings), new WindowsUpdateProvider(), new WingetProvider(), new ManualLinksProvider()],
            WindowsInventory.Read);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var report = await checker.CheckAsync();
        Console.WriteLine($"Checked in {sw.Elapsed.TotalSeconds:N1}s. NVIDIA ids: {settings.Nvidia?.SeriesId}/{settings.Nvidia?.ProductId}/{settings.Nvidia?.OsId}");
        foreach (var e in report.Errors) Console.WriteLine($"ERROR {e}");
        foreach (var i in report.Items)
            Console.WriteLine($"{i.State,-16} {i.Kind,-11} {i.Name,-48} {i.Installed,-28} -> {i.Latest ?? "-",-12} [{i.Source}] {i.Url}");
        break;
    }
    default:
        Console.WriteLine("RigHelper.Probe commands: updates");
        break;
}
