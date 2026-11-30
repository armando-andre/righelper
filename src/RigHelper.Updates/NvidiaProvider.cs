using RigHelper.Core;

namespace RigHelper.Updates;

/// <summary>Asks NVIDIA's public driver lookup for the newest Game Ready (WHQL, DCH) driver for this GPU.</summary>
public sealed class NvidiaProvider(HttpClient http, UpdateSettings settings) : IUpdateProvider
{
    public string Name => "NVIDIA";

    public async Task<IReadOnlyList<UpdateStatus>> CheckAsync(SystemInventory inventory, CancellationToken ct)
    {
        var gpu = inventory.Components.FirstOrDefault(c => c.Key == "gpu:nvidia");
        if (gpu is null) return [];

        var ids = settings.Nvidia is { } cached && cached.ProductName == gpu.Name ? cached : await DiscoverAsync(gpu.Name, ct);
        if (ids is null)
            return [new(gpu.Key, gpu.Kind, gpu.Name, gpu.Version, null, UpdateState.Error, Name, Note: "GPU not found in NVIDIA's product list")];
        settings.Nvidia = ids;

        var driver = NvidiaApi.ParseDriver(await http.GetStringAsync(NvidiaApi.DriverQuery(ids.SeriesId, ids.ProductId, ids.OsId), ct));
        if (driver is null)
            return [new(gpu.Key, gpu.Kind, gpu.Name, gpu.Version, null, UpdateState.Error, Name, Note: "NVIDIA returned no driver")];

        var newer = VersionUtil.IsNewer(driver.Version, gpu.Version);
        return [new(gpu.Key, gpu.Kind, gpu.Name, gpu.Version, driver.Version,
            newer ? UpdateState.UpdateAvailable : UpdateState.UpToDate, Name,
            Url: driver.DetailsUrl ?? "https://www.nvidia.com/en-us/geforce/drivers/",
            Note: $"{driver.Name}, released {driver.ReleaseDate}")];
    }

    /// <summary>Finds NVIDIA's series/product/OS ids for this GPU name (done once, then cached in settings).</summary>
    private async Task<NvidiaLookup?> DiscoverAsync(string gpuName, CancellationToken ct)
    {
        var series = NvidiaApi.ParseLookup(await http.GetStringAsync($"{NvidiaApi.LookupUrl}?TypeID=2&ParentID={NvidiaApi.GeForceProductType}", ct));
        foreach (var (seriesName, seriesId) in series.Where(s => !s.Name.Contains("Notebook", StringComparison.OrdinalIgnoreCase)))
        {
            var products = NvidiaApi.ParseLookup(await http.GetStringAsync($"{NvidiaApi.LookupUrl}?TypeID=3&ParentID={seriesId}", ct));
            var match = products.FirstOrDefault(p => string.Equals(p.Name, gpuName, StringComparison.OrdinalIgnoreCase));
            if (match.Name is null) continue;

            var oses = NvidiaApi.ParseLookup(await http.GetStringAsync($"{NvidiaApi.LookupUrl}?TypeID=4&ParentID={seriesId}", ct));
            var win11 = oses.FirstOrDefault(o => o.Name.StartsWith("Windows 11", StringComparison.OrdinalIgnoreCase));
            if (win11.Name is null) return null;
            Log.Info($"NVIDIA ids for {gpuName}: series {seriesName}={seriesId}, product {match.Value}, OS {win11.Value}");
            return new NvidiaLookup { ProductName = gpuName, SeriesId = seriesId, ProductId = match.Value, OsId = win11.Value };
        }
        return null;
    }
}
