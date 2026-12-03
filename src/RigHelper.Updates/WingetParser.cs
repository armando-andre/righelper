namespace RigHelper.Updates;

public sealed record WingetUpgrade(string Name, string Id, string Version, string Available);

/// <summary>A row of <c>winget list</c>. <see cref="Available"/> is "" when there is no newer version.</summary>
public sealed record WingetPackage(string Name, string Id, string Version, string Available, string Source);

/// <summary>Parses the tables printed by <c>winget upgrade</c> and <c>winget list</c>. Columns are found from the header line.</summary>
public static class WingetParser
{
    public static IReadOnlyList<WingetUpgrade> Parse(string output) =>
        ParseTable(output, requireAvailable: true)
            .Where(p => p.Available.Length > 0)
            .Select(p => new WingetUpgrade(p.Name, p.Id, p.Version, p.Available))
            .ToList();

    /// <summary><c>winget list</c>: every installed package; the Available column only exists when something has an upgrade.</summary>
    public static IReadOnlyList<WingetPackage> ParseList(string output) => ParseTable(output, requireAvailable: false);

    private static List<WingetPackage> ParseTable(string output, bool requireAvailable)
    {
        // winget redraws a progress spinner with '\r'; keep only what follows the last '\r' on each line.
        var lines = output.Replace("\r\n", "\n").Split('\n').Select(l => l[(l.LastIndexOf('\r') + 1)..]).ToList();

        var headerIndex = lines.FindIndex(l => l.StartsWith("Name", StringComparison.Ordinal)
                                               && l.Contains(" Id ", StringComparison.Ordinal)
                                               && l.Contains(" Version", StringComparison.Ordinal)
                                               && (!requireAvailable || l.Contains("Available", StringComparison.Ordinal)));
        if (headerIndex < 0 || headerIndex + 1 >= lines.Count || !lines[headerIndex + 1].StartsWith("---", StringComparison.Ordinal))
            return [];

        var header = lines[headerIndex];
        int idCol = header.IndexOf(" Id ", StringComparison.Ordinal) + 1;
        int verCol = header.IndexOf(" Version", StringComparison.Ordinal) + 1;
        int availCol = header.IndexOf(" Available", StringComparison.Ordinal) is var a and >= 0 ? a + 1 : -1;
        int srcCol = header.IndexOf(" Source", StringComparison.Ordinal) is var s and >= 0 ? s + 1 : -1;
        int verEnd = availCol > 0 ? availCol : srcCol > 0 ? srcCol : int.MaxValue;
        int availEnd = srcCol > 0 ? srcCol : int.MaxValue;

        var result = new List<WingetPackage>();
        foreach (var line in lines.Skip(headerIndex + 2))
        {
            // End of the first table: a blank line, or a footer ("2 upgrades available.") that doesn't reach the Version column.
            if (string.IsNullOrWhiteSpace(line) || line.Length <= verCol) break;
            if (requireAvailable && line.Length <= availCol) break;
            static string Cut(string s, int from, int to) => from < 0 || from >= s.Length ? "" : s[from..Math.Min(to, s.Length)].Trim();
            var item = new WingetPackage(
                Cut(line, 0, idCol), Cut(line, idCol, verCol), Cut(line, verCol, verEnd),
                availCol > 0 ? Cut(line, availCol, availEnd) : "", srcCol > 0 ? Cut(line, srcCol, int.MaxValue) : "");
            if (item.Id.Length > 0) result.Add(item);
        }
        return result;
    }
}
