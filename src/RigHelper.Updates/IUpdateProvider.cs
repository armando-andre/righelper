namespace RigHelper.Updates;

/// <summary>Finds the latest version for some of the inventory. Providers never install anything.</summary>
public interface IUpdateProvider
{
    string Name { get; }
    Task<IReadOnlyList<UpdateStatus>> CheckAsync(SystemInventory inventory, CancellationToken ct);
}
