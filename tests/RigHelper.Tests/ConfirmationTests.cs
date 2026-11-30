using RigHelper.Core;
using RigHelper.Updates;

namespace RigHelper.Tests;

public sealed class ConfirmationTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
    private static UpdateStatus Bios(string installed) =>
        new("bios", ComponentKind.Bios, "BIOS", installed, null, UpdateState.CheckManually, "Official page", "https://example.invalid");

    private static Dictionary<string, ConfirmedVersion> Confirmed(string version, DateTimeOffset at) =>
        new() { ["bios"] = new ConfirmedVersion { Version = version, At = at } };

    [Fact]
    public void Confirmed_version_becomes_a_check()
    {
        var item = Assert.Single(Confirmations.Apply([Bios("FA8e")], Confirmed("FA8e", Now.AddDays(-1)), Now));
        Assert.Equal(UpdateState.Confirmed, item.State);
        Assert.Equal("FA8e", item.Latest);
    }

    [Fact]
    public void Expires_after_60_days() =>
        Assert.Equal(UpdateState.CheckManually, Confirmations.Apply([Bios("FA8e")], Confirmed("FA8e", Now.AddDays(-61)), Now)[0].State);

    [Fact]
    public void Different_installed_version_needs_a_new_check() =>
        Assert.Equal(UpdateState.CheckManually, Confirmations.Apply([Bios("FA8f")], Confirmed("FA8e", Now), Now)[0].State);

    [Fact]
    public void Only_manual_items_are_affected()
    {
        var update = Bios("FA8e") with { State = UpdateState.UpdateAvailable, Latest = "FA8f" };
        Assert.Equal(UpdateState.UpdateAvailable, Confirmations.Apply([update], Confirmed("FA8e", Now), Now)[0].State);
    }
}

public sealed class IgnoreTests
{
    [Fact]
    public void Ignored_items_are_marked_and_never_available()
    {
        var item = new UpdateStatus("drv:igpu", ComponentKind.Graphics, "AMD Radeon", "1", "2", UpdateState.UpdateAvailable, "x");
        var result = Assert.Single(Confirmations.Apply([item], new Dictionary<string, ConfirmedVersion>(), DateTimeOffset.Now, ["drv:igpu"]));
        Assert.Equal(UpdateState.Ignored, result.State);
    }
}
