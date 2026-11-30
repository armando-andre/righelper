using RigHelper.Updates;

namespace RigHelper.Tests;

public sealed class UpdateParsingTests
{
    [Theory]
    [InlineData("32.0.16.2140", "621.40")]   // this PC, 2026-11-30
    [InlineData("31.0.15.5222", "552.22")]
    [InlineData("32.0.15.6094", "560.94")]
    public void Nvidia_version_from_windows(string windows, string expected) =>
        Assert.Equal(expected, VersionUtil.NvidiaFromWindows(windows));

    [Theory]
    [InlineData("32.0.16")]
    [InlineData("a.b.c.d")]
    public void Nvidia_version_rejects_garbage(string windows) => Assert.Null(VersionUtil.NvidiaFromWindows(windows));

    [Theory]
    [InlineData("621.41", "621.40", true)]
    [InlineData("621.40", "621.40", false)]
    [InlineData("621.4", "621.40", false)]   // numeric compare: 4 < 40
    [InlineData("1.25", "1.24.3", true)]
    [InlineData("24.40.0.4", "6101.19.137.0", false)]
    public void Is_newer(string candidate, string installed, bool expected) =>
        Assert.Equal(expected, VersionUtil.IsNewer(candidate, installed));

    [Fact]
    public void Winget_table_is_parsed()
    {
        const string output =
            "   - \r   \\ \rName                    Id                   Version Available\n" +
            "--------------------------------------------------------------\n" +
            "Zen Browser (x64 en-US) Zen-Team.Zen-Browser 1.24.3b 1.25b\n" +
            "1 upgrades available.\n";
        var u = Assert.Single(WingetParser.Parse(output));
        Assert.Equal(new WingetUpgrade("Zen Browser (x64 en-US)", "Zen-Team.Zen-Browser", "1.24.3b", "1.25b"), u);
    }

    [Fact]
    public void Winget_table_with_source_column_and_second_table()
    {
        const string output =
            "Name          Id              Version  Available Source\n" +
            "-------------------------------------------------------\n" +
            "Git           Git.Git         2.50.0   2.51.0    winget\n" +
            "Python 3.14   Python.Python.3 3.14.0   3.14.1    winget\n" +
            "2 upgrades available.\n" +
            "\n" +
            "The following packages have an upgrade available, but require explicit targeting for upgrade:\n" +
            "Name  Id     Version Available Source\n" +
            "-------------------------------------\n" +
            "Foo   Foo.Foo 1.0    2.0       winget\n";
        var list = WingetParser.Parse(output);
        Assert.Equal(2, list.Count);
        Assert.Equal("Python.Python.3", list[1].Id);
        Assert.Equal("3.14.1", list[1].Available);
    }

    [Fact]
    public void Winget_no_upgrades_gives_empty() => Assert.Empty(WingetParser.Parse("No installed package found matching input criteria.\n"));

    [Fact]
    public void Nvidia_lookup_xml_is_parsed()
    {
        const string xml = """<?xml version="1.0" encoding="UTF-8"?><LookupValueSearch><LookupValues><LookupValue ParentID="131"><Name>NVIDIA GeForce RTX 5070 Ti</Name><Value>1068</Value></LookupValue><LookupValue ParentID="131"><Name>NVIDIA GeForce RTX 5070</Name><Value>1070</Value></LookupValue></LookupValues></LookupValueSearch>""";
        var list = NvidiaApi.ParseLookup(xml);
        Assert.Contains(("NVIDIA GeForce RTX 5070", 1070), list);
        Assert.Equal(2, list.Count);
    }

    [Fact]
    public void Nvidia_driver_json_is_parsed()
    {
        const string json = """{"Success":"1","IDS":[{"downloadInfo":{"Version":"621.40","ReleaseDateTime":"Tue Nov 24, 2026","Name":"GeForce%20Game%20Ready%20Driver","DetailsURL":"https://www.nvidia.com/en-us/drivers/details/288689/"}}]}""";
        var d = NvidiaApi.ParseDriver(json);
        Assert.NotNull(d);
        Assert.Equal("621.40", d.Version);
        Assert.Equal("GeForce Game Ready Driver", d.Name);
        Assert.Equal("https://www.nvidia.com/en-us/drivers/details/288689/", d.DetailsUrl);
    }

    [Fact]
    public void Nvidia_driver_json_without_results_gives_null() => Assert.Null(NvidiaApi.ParseDriver("""{"Success":"0","IDS":[]}"""));

    [Theory]
    [InlineData("Intel - net - 19.51.50.2", "19.51.50.2")]
    [InlineData("Intel net Driver Update (24.40.0.4)", "24.40.0.4")]
    [InlineData("Dell Inc. - Monitor - DELL SE2717H/HX(HDMI)", null)]
    public void Windows_update_version_from_title(string title, string? expected) =>
        Assert.Equal(expected, WindowsUpdateProvider.VersionFromTitle(title));
}

public sealed class AdataReplyTests
{
    [Fact]
    public void Newer_firmware_with_adata_link()
    {
        var a = AdataFirmwareProvider.Parse("Y!Y002!https://www.adata.com/upload/fw/LEGEND860_X0812F.zip");
        Assert.Equal(AdataFirmwareProvider.AdataAnswerKind.Newer, a.Kind);
        Assert.Equal("LEGEND860_X0812F.zip", a.FileName);
    }

    [Theory]
    [InlineData("N!F001!")]
    [InlineData("N!M002!")]
    public void Already_latest(string reply) => Assert.Equal(AdataFirmwareProvider.AdataAnswerKind.Latest, AdataFirmwareProvider.Parse(reply).Kind);

    [Theory]
    [InlineData("N!S001!")]                                     // token error
    [InlineData("<html>oops</html>")]                           // garbage
    [InlineData("Y!Y002!https://evil.example.com/fw.zip")]      // not an ADATA host
    [InlineData("Y!Y002!http://www.adata.com/fw.zip")]          // not https
    public void Errors_and_untrusted_links(string reply) => Assert.Equal(AdataFirmwareProvider.AdataAnswerKind.Error, AdataFirmwareProvider.Parse(reply).Kind);
}
