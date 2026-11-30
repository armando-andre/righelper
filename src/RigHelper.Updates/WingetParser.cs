namespace RigHelper.Updates;

public sealed record WingetUpgrade(string Name, string Id, string Version, string Available);

/// <summary>Parses the table printed by <c>winget upgrade</c>. Columns are found from the header line.</summary>
public static class WingetParser
{
    public static IReadOnlyList<WingetUpgrade> Parse(string output)
    {
        // winget redraws a progress spinner with '\r'; keep only what follows the last '\r' on each line.
        var lines = output.Replace("\r\n", "\n").Split('\n').Select(l => l[(l.LastIndexOf('\r') + 1)..]).ToList();

        var headerIndex = lines.FindIndex(l => l.StartsWith("Name", StringComparison.Ordinal)
                                               && l.Contains(" Id ", StringComparison.Ordinal)
                                               && l.Contains(" Version ", StringComparison.Ordinal)
                                               && l.Contains("Available", StringComparison.Ordinal));
        if (headerIndex < 0 || headerIndex + 1 >= lines.Count || !lines[headerIndex + 1].StartsWith("---", StringComparison.Ordinal))
            return [];

        var header = lines[headerIndex];
        int idCol = header.IndexOf(" Id ", StringComparison.Ordinal) + 1;
        int verCol = header.IndexOf(" Version ", StringComparison.Ordinal) + 1;
        int availCol = header.IndexOf("Available", StringComparison.Ordinal);
        int srcCol = header.IndexOf(" Source", StringComparison.Ordinal);
        int availEnd = srcCol > 0 ? srcCol + 1 : int.MaxValue;

        var result = new List<WingetUpgrade>();
        foreach (var line in lines.Skip(headerIndex + 2))
        {
            if (string.IsNullOrWhiteSpace(line) || line.Length <= availCol) break; // end of the first table
            static string Cut(string s, int from, int to) => from >= s.Length ? "" : s[from..Math.Min(to, s.Length)].Trim();
            var item = new WingetUpgrade(
                Cut(line, 0, idCol), Cut(line, idCol, verCol), Cut(line, verCol, availCol), Cut(line, availCol, availEnd));
            if (item.Id.Length > 0 && item.Available.Length > 0) result.Add(item);
        }
        return result;
    }
}
