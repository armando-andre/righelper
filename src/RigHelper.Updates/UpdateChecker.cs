using RigHelper.Core;

namespace RigHelper.Updates;

/// <summary>Reads the inventory, asks every provider, and merges the answers into one report.</summary>
public sealed class UpdateChecker(IReadOnlyList<IUpdateProvider> providers, Func<SystemInventory> readInventory)
{
    // When several providers answer for the same item, the more useful state wins.
    private static int Rank(UpdateState s) => s switch
    {
        UpdateState.UpdateAvailable => 5,
        UpdateState.UpToDate => 4,
        UpdateState.CheckManually => 3,
        UpdateState.NoneOffered => 2,
        UpdateState.Error => 1,
        _ => 0,
    };

    public async Task<UpdateReport> CheckAsync(CancellationToken ct = default)
    {
        var inventory = await Task.Run(readInventory, ct);
        var errors = new List<string>();
        var tasks = providers.Select(async p =>
        {
            try { return await p.CheckAsync(inventory, ct); }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                Log.Warn($"Update provider {p.Name} failed: {ex.Message}");
                lock (errors) errors.Add($"{p.Name}: {ex.Message}");
                return (IReadOnlyList<UpdateStatus>)[];
            }
        });
        var answers = (await Task.WhenAll(tasks)).SelectMany(a => a).ToList();

        var merged = new Dictionary<string, UpdateStatus>();
        foreach (var c in inventory.Components)
            merged[c.Key] = new(c.Key, c.Kind, c.Name, c.Version, null, UpdateState.NoneOffered, "inventory");
        foreach (var a in answers)
        {
            if (!merged.TryGetValue(a.Key, out var existing) || Rank(a.State) > Rank(existing.State)
                || (Rank(a.State) == Rank(existing.State) && existing.Source == "inventory"))
                merged[a.Key] = a;
        }

        var items = merged.Values.OrderBy(i => i.State == UpdateState.UpdateAvailable ? 0 : 1).ThenBy(i => i.Kind).ThenBy(i => i.Name).ToList();
        Log.Info($"Update check: {items.Count} items, {items.Count(i => i.State == UpdateState.UpdateAvailable)} update(s), {errors.Count} error(s)");
        return new UpdateReport(DateTimeOffset.Now, items, errors);
    }
}
