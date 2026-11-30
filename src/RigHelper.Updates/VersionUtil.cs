using System.Globalization;

namespace RigHelper.Updates;

public static class VersionUtil
{
    /// <summary>
    /// Converts the Windows driver version of an NVIDIA GPU into NVIDIA's public number:
    /// 32.0.16.2140 → "621.40" (last five digits of the 3rd and 4th parts).
    /// </summary>
    public static string? NvidiaFromWindows(string windowsVersion)
    {
        var parts = windowsVersion.Split('.');
        if (parts.Length != 4 || !parts.All(p => p.Length > 0 && p.All(char.IsAsciiDigit))) return null;
        var digits = parts[2] + parts[3].PadLeft(4, '0');
        if (digits.Length < 5) return null;
        var last5 = digits[^5..];
        return $"{int.Parse(last5[..3], CultureInfo.InvariantCulture)}.{last5[3..]}";
    }

    /// <summary>True when <paramref name="candidate"/> is a higher dotted-number version than <paramref name="installed"/>.</summary>
    public static bool IsNewer(string candidate, string installed)
    {
        if (!TryParse(candidate, out var c) || !TryParse(installed, out var i))
            return !string.Equals(candidate.Trim(), installed.Trim(), StringComparison.OrdinalIgnoreCase)
                   && string.CompareOrdinal(candidate.Trim(), installed.Trim()) > 0;
        for (var n = 0; n < Math.Max(c.Length, i.Length); n++)
        {
            var a = n < c.Length ? c[n] : 0;
            var b = n < i.Length ? i[n] : 0;
            if (a != b) return a > b;
        }
        return false;
    }

    private static bool TryParse(string s, out long[] parts)
    {
        var raw = s.Trim().Split('.');
        parts = new long[raw.Length];
        for (var n = 0; n < raw.Length; n++)
            if (!long.TryParse(raw[n], NumberStyles.None, CultureInfo.InvariantCulture, out parts[n])) return false;
        return raw.Length > 0;
    }
}
