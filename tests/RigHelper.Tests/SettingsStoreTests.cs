using RigHelper.Core;

namespace RigHelper.Tests;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "righelper-tests-" + Guid.NewGuid().ToString("N"));
    private string FilePath => Path.Combine(_dir, "settings.json");

    public SettingsStoreTests()
    {
        Directory.CreateDirectory(_dir);
        AppPaths.LogDir = Path.Combine(_dir, "logs");
    }

    [Fact]
    public void Missing_file_gives_defaults()
    {
        var s = SettingsStore.Load(FilePath);
        Assert.Equal("Lighting", s.LastTab);
        Assert.True(s.Updates.CheckDaily);
    }

    [Fact]
    public void Save_then_load_round_trips()
    {
        var when = new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.FromHours(-4));
        var s = new AppSettings { LastTab = "Updates", StartMinimized = true, Updates = { CheckDaily = false, LastCheck = when } };
        SettingsStore.Save(s, FilePath);

        var back = SettingsStore.Load(FilePath);
        Assert.Equal("Updates", back.LastTab);
        Assert.True(back.StartMinimized);
        Assert.False(back.Updates.CheckDaily);
        Assert.Equal(when, back.Updates.LastCheck);
        Assert.False(File.Exists(FilePath + ".tmp"));
    }

    [Fact]
    public void Corrupt_file_gives_defaults_and_keeps_a_copy()
    {
        File.WriteAllText(FilePath, "{ not json");
        var s = SettingsStore.Load(FilePath);
        Assert.Equal("Lighting", s.LastTab);
        Assert.True(File.Exists(FilePath + ".bad"));
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { }
    }
}
