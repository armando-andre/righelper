using System.Globalization;
using RigHelper.Core;

namespace RigHelper.Updates;

/// <summary>
/// Turns "Check site" items into "Confirmed" when the user marked the installed version as latest.
/// A confirmation counts only while the installed version is unchanged and for <see cref="ValidFor"/>.
/// </summary>
public static class Confirmations
{
    public static readonly TimeSpan ValidFor = TimeSpan.FromDays(60);

    public static IReadOnlyList<UpdateStatus> Apply(IEnumerable<UpdateStatus> items, IReadOnlyDictionary<string, ConfirmedVersion> confirmed, DateTimeOffset now,
        IReadOnlyCollection<string>? ignored = null) =>
        items.Select(item => ignored?.Contains(item.Key) == true
                ? item with { State = UpdateState.Ignored, Note = "Not tracked (your choice). Right-click to track it again." }
                :
                item.State == UpdateState.CheckManually
                && confirmed.TryGetValue(item.Key, out var c)
                && c.Version == item.Installed
                && now - c.At <= ValidFor
                    ? item with
                    {
                        State = UpdateState.Confirmed,
                        Latest = item.Installed,
                        Note = $"You confirmed this is the latest on {c.At.ToLocalTime().ToString("MMM d, yyyy", CultureInfo.InvariantCulture)}. " +
                               $"It will ask again after {(c.At + ValidFor).ToLocalTime().ToString("MMM d", CultureInfo.InvariantCulture)}.",
                    }
                    : item)
            .ToList();
}
