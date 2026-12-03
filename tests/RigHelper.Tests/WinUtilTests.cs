using RigHelper.Updates;
using RigHelper.Updates.WinUtil;

namespace RigHelper.Tests;

public sealed class WinUtilTests
{
    // The shape of WinUtil's compiled winutil.ps1: catalogs as JSON in single-quoted here-strings.
    private const string Script = """
        param([string]$Config)
        $sync = [Hashtable]::Synchronized(@{})
        $sync.version = "26.11.13"
        $sync.configs.applications = @'
        {
          "WPFInstallsteam": { "category": "Games", "choco": "steam", "content": "Steam", "description": "Games", "winget": "Valve.Steam" },
          "WPFInstallgit": { "category": "Development", "content": "Git", "description": "VCS", "winget": "Git.Git" },
          "WPFInstallstore": { "category": "Utilities", "content": "Store app", "description": "x", "winget": "msstore:9NBLGGH4NNS1" },
          "WPFInstallchocoonly": { "category": "Utilities", "content": "Choco only", "description": "x", "winget": "na" }
        }
        '@
        $sync.configs.tweaks = @'
        {
          "WPFTweaksRestorePoint": { "Content": "Restore Point - Create", "category": "Essential Tweaks" },
          "WPFTweaksTelemetry": { "Content": "Telemetry - Disable", "category": "Essential Tweaks" },
          "WPFToggleBingSearch": { "Content": "Start Menu Bing Search", "Type": "Toggle" }
        }
        '@
        $sync.configs.appx = @'
        {
          "WPFAppxMicrosoft_BingNews": { "Content": "News", "PackageId": "Microsoft.BingNews" },
          "WPFAppxMicrosoft_Paint": { "Content": "Paint", "PackageId": "Microsoft.Paint" }
        }
        '@
        """;

    [Fact]
    public void Catalog_is_read_from_the_script()
    {
        var c = WinUtilCatalog.Parse(Script);
        Assert.Equal("26.11.13", c.Version);
        Assert.Equal(4, c.Apps.Count);
        Assert.Equal("Valve.Steam", c.Apps.Single(a => a.Key == "WPFInstallsteam").WingetId);
        Assert.Equal("9NBLGGH4NNS1", c.Apps.Single(a => a.Key == "WPFInstallstore").WingetId);
        Assert.Equal("", c.Apps.Single(a => a.Key == "WPFInstallchocoonly").WingetId);
        Assert.Equal("Toggle", c.Tweaks["WPFToggleBingSearch"].Type);
        Assert.Equal("News", c.Appx["WPFAppxMicrosoft_BingNews"].Name);
    }

    [Fact]
    public void Something_else_is_rejected() =>
        Assert.Throws<FormatException>(() => WinUtilCatalog.Parse("<html>Not found</html>"));

    [Theory]
    [InlineData("Valve.Steam", "Valve.Steam")]
    [InlineData("Old.Id;New.Id", "New.Id")]
    [InlineData("msstore:9NBLGGH4NNS1", "9NBLGGH4NNS1")]
    [InlineData("na", "")]
    [InlineData(null, "")]
    public void Winget_id_follows_winutils_rule(string? field, string expected) => Assert.Equal(expected, WinUtilCatalog.WingetId(field));

    [Fact]
    public void Plan_skips_keys_this_version_does_not_have_and_keeps_basic_apps()
    {
        var plan = OptimizeProfile.Build(WinUtilCatalog.Parse(Script));
        Assert.Equal(["WPFTweaksRestorePoint", "WPFTweaksTelemetry"], plan.Tweaks.Select(t => t.Key));
        Assert.Equal(["WPFToggleBingSearch"], plan.TogglesOff.Select(t => t.Key));
        Assert.Contains("WPFTweaksHiber", plan.Missing);
        Assert.Equal(["WPFAppxMicrosoft_BingNews"], plan.AppxRemove.Select(a => a.Key)); // Paint is kept
        Assert.Equal(["WPFTweaksRestorePoint", "WPFTweaksTelemetry", "WPFAppxMicrosoft_BingNews"], plan.Selections); // toggles run after
    }

    [Fact]
    public void Plan_skips_tweaks_with_nothing_to_act_on()
    {
        var plan = OptimizeProfile.Build(WinUtilCatalog.Parse(Script), new Dictionary<string, string> { ["WPFTweaksTelemetry"] = "test" });
        Assert.Equal(["WPFTweaksRestorePoint"], plan.Tweaks.Select(t => t.Key));
        Assert.Equal("test", Assert.Single(plan.NotNeeded).Reason);
    }

    [Fact]
    public void Profile_leaves_out_what_would_break_this_pc()
    {
        string[] never =
        [
            "WPFTweaksDisableIPv6", "WPFTweaksIPv46", "WPFTweaksTeredo", // the internet connection is IPv6
            "WPFTweaksSvcHostSplitting",                                 // slower with 32 GB
            "WPFTweaksDisableNotifications",                             // RigHelper's own notices
            "WPFTweaksUTC", "WPFTweaksReservedStorage", "WPFTweaksDisableBitLocker",
        ];
        var all = OptimizeProfile.Tweaks.Concat(OptimizeProfile.TogglesOn).Concat(OptimizeProfile.TogglesOff).ToList();
        Assert.Empty(all.Intersect(never));
        Assert.Equal("WPFTweaksRestorePoint", OptimizeProfile.Tweaks[0]);
        Assert.Empty(OptimizeProfile.TogglesOn.Intersect(OptimizeProfile.TogglesOff));
        Assert.Equal(all.Count, all.Distinct().Count());
    }

    [Fact]
    public void Winget_list_without_available_column()
    {
        const string output =
            "Name                     Id                     Version      Source\n" +
            "-------------------------------------------------------------------\n" +
            "AMD Chipset Software     ARP\\Machine\\X86\\AMD    8.09.28.1124\n" +
            "Steam                    Valve.Steam            2.10.91.91   winget\n";
        var list = WingetParser.ParseList(output);
        Assert.Equal(2, list.Count);
        Assert.Equal(new WingetPackage("Steam", "Valve.Steam", "2.10.91.91", "", "winget"), list[1]);
        Assert.Equal("", list[0].Source);
    }

    [Fact]
    public void Winget_list_with_available_column()
    {
        const string output =
            "   - \r   \\ \rName          Id                   Version Available Source\n" +
            "--------------------------------------------------------------\n" +
            "Git           Git.Git              2.50.0  2.51.0    winget\n" +
            "Zen Browser   Zen-Team.Zen-Browser 1.25b             winget\n";
        var list = WingetParser.ParseList(output);
        Assert.Equal("2.51.0", list[0].Available);
        Assert.Equal("", list[1].Available);
        Assert.Equal("1.25b", list[1].Version);
    }

    [Fact]
    public void Installed_apps_are_matched_by_winget_id_once_each()
    {
        var c = WinUtilCatalog.Parse(Script);
        WingetPackage[] installed =
        [
            new("Steam", "Valve.Steam", "2.10", "", "winget"),
            new("Git (x86)", "git.git", "2.50.0", "", "winget"),
            new("Git", "Git.Git", "2.50.0", "2.51.0", "winget"),
            new("Something", "Other.App", "1.0", "", "winget"),
        ];
        var apps = InstalledApps.Match(c, installed);
        Assert.Equal(["WPFInstallgit", "WPFInstallsteam"], apps.Select(a => a.App.Key)); // upgrades first
        Assert.Equal("2.51.0", apps[0].Available);
        Assert.Null(apps[1].Available);
    }
}
