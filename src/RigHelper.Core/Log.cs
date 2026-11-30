using System.Globalization;

namespace RigHelper.Core;

/// <summary>Tiny daily-file logger. Thread-safe, never throws, keeps 14 days.</summary>
public static class Log
{
    private static readonly Lock Gate = new();
    private const int KeepDays = 14;
    private static bool _pruned;

    public static void Info(string message) => Write("INFO", message);
    public static void Warn(string message) => Write("WARN", message);
    public static void Error(string message, Exception? ex = null) =>
        Write("ERROR", ex is null ? message : $"{message}: {ex}");

    private static void Write(string level, string message)
    {
        var now = DateTime.Now;
        var line = $"{now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture)} [{level}] {message}{Environment.NewLine}";
        lock (Gate)
        {
            try
            {
                Directory.CreateDirectory(AppPaths.LogDir);
                File.AppendAllText(Path.Combine(AppPaths.LogDir, $"righelper-{now:yyyyMMdd}.log"), line);
                if (!_pruned) { _pruned = true; Prune(now); }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static void Prune(DateTime now)
    {
        foreach (var file in Directory.EnumerateFiles(AppPaths.LogDir, "righelper-*.log"))
        {
            if (File.GetLastWriteTime(file) < now.AddDays(-KeepDays)) File.Delete(file);
        }
    }
}
