namespace RigHelper.Updates.WinUtil;

/// <summary>What one Optimize run asks WinUtil to do, after checking every key against the downloaded version.</summary>
/// <param name="TogglesOn">Applied after the headless run with WinUtil's own function, so Explorer restarts once at the
/// end (inside the headless run a toggle's Explorer restart can collide with OneDrive removal stopping Explorer).</param>
/// <param name="TogglesOff">Toggles to switch off with WinUtil's undo (its headless mode can only switch toggles on).</param>
/// <param name="Missing">Profile keys this WinUtil version doesn't have (renamed or retired); they are skipped.</param>
/// <param name="NotNeeded">Tweaks skipped because there's nothing on this PC for them to act on yet, with the reason.</param>
public sealed record OptimizePlan(
    string WinUtilVersion,
    IReadOnlyList<WinUtilEntry> Tweaks,
    IReadOnlyList<WinUtilEntry> TogglesOn,
    IReadOnlyList<WinUtilEntry> TogglesOff,
    IReadOnlyList<WinUtilEntry> AppxRemove,
    IReadOnlyList<string> Missing,
    IReadOnlyList<(WinUtilEntry Tweak, string Reason)> NotNeeded)
{
    /// <summary>Keys for WinUtil's headless run: tweaks and AppX packages.</summary>
    public IReadOnlyList<string> Selections => [.. Tweaks.Select(t => t.Key), .. AppxRemove.Select(a => a.Key)];
}

/// <summary>
/// The Optimize button's WinUtil selection for this PC: a Ryzen 7 9800X3D / RTX 5070 desktop with 32 GB, used for
/// programming and gaming, on a mobile-carrier home connection (IPv6 only, so IPv6 must stay on).
///
/// Starting point is Chris Titus's own routine for a new desktop (his "Standard" preset, plus disabling hibernation,
/// Store search results and device companion apps, and removing Edge, OneDrive and Windows AI), with more debloat
/// and privacy on top. Left out on purpose:
/// <list type="bullet">
/// <item>IPv6 disable / prefer IPv4, Teredo: the carrier network is IPv6 with IPv4 translated on top.</item>
/// <item>svchost splitting: Chris says it's slower with 16 GB or more.</item>
/// <item>Visual effects "best performance", search indexing off: no measurable gain on this CPU, and both make
/// day-to-day work worse (ugly UI, slow file search while programming).</item>
/// <item>Notifications off: RigHelper's own update notices would stop.</item>
/// <item>Reserved Storage / Storage Sense off, UTC clock, BitLocker (already off), Adobe/Brave/Edge debloat (not installed),
/// Start menu previous layout (doesn't work on this Windows build).</item>
/// <item>Ultimate Performance power plan: keeps the 9800X3D out of idle states (more heat and power, no FPS gain).</item>
/// </list>
/// </summary>
public static class OptimizeProfile
{
    public static readonly IReadOnlyList<string> Tweaks =
    [
        "WPFTweaksRestorePoint",                     // WinUtil always runs this one first
        // Chris Titus "Standard"
        "WPFTweaksActivity",
        "WPFTweaksConsumerFeatures",
        "WPFTweaksDisableExplorerAutoDiscovery",
        "WPFTweaksWPBT",
        "WPFTweaksLocation",
        "WPFTweaksServices",
        "WPFTweaksTelemetry",
        "WPFTweaksDeliveryOptimization",
        "WPFTweaksDiskCleanup",
        "WPFTweaksDeleteTempFiles",
        "WPFTweaksEndTaskOnTaskbar",
        // what Chris adds on a desktop
        "WPFTweaksHiber",
        "WPFTweaksDisableStoreSearch",
        "WPFTweaksPreventDeviceMetadataFromNetwork",
        "WPFTweaksRemoveEdge",                       // already gone; keeps it gone if Windows puts it back (WebView2 stays)
        "WPFTweaksRemoveOneDrive",                   // already gone; same. Never deletes files in the OneDrive folder
        "WPFTweaksWindowsAI",
        // more debloat
        "WPFTweaksWidget",
        "WPFTweaksDisableBGapps",
        "WPFTweaksRemoveHomeAndGallery",
        "WPFTweaksRightClickMenu",
        "WPFTweaksRazerBlock",
        "WPFTweaksLogiBlock",
    ];

    public static readonly IReadOnlyList<string> TogglesOn =
    [
        "WPFToggleShowExt",      // file extensions: needed for programming
        "WPFToggleHiddenFiles",  // .git, .vscode, dotfiles
        "WPFToggleLongPaths",    // node_modules and deep repos past 260 characters
        "WPFToggleDetailedBSoD", // a readable stop code if a driver ever crashes
        "WPFToggleGameMode",
    ];

    public static readonly IReadOnlyList<string> TogglesOff =
    [
        "WPFToggleBingSearch",               // no web results (and no keystrokes sent to Bing) in Start search
        "WPFToggleStartMenuRecommendations", // no "Recommended" ads in Start
        "WPFToggleHideSettingsHome",         // no Settings home page (Microsoft account / Game Pass promos)
        "WPFToggleMouseAcceleration",        // raw aim for games
        "WPFToggleStickyKeys",               // no Sticky Keys pop-up from pressing Shift in games
    ];

    /// <summary>
    /// Every AppX package in WinUtil's list is removed except these. Anything else (Calculator, Photos, Camera, Media
    /// Player...) gets reinstalled from the Store when it's needed.
    /// </summary>
    public static readonly IReadOnlyList<string> AppxKeep =
    [
        "WPFAppxMicrosoft_Paint",
        "WPFAppxMicrosoft_WindowsNotepad",
        "WPFAppxMicrosoft_ScreenSketch",      // Snipping Tool (Win+Shift+S)
    ];

    /// <summary>
    /// Tweaks that would fail on this PC right now because what they change doesn't exist yet. "Store search results"
    /// locks the Store's search database, which only exists once the Store app has been used.
    /// </summary>
    public static IReadOnlyDictionary<string, string> NotNeededHere()
    {
        var result = new Dictionary<string, string>();
        var storeDb = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Packages", "Microsoft.WindowsStore_8wekyb3d8bbwe", "LocalState", "store.db");
        if (!File.Exists(storeDb)) result["WPFTweaksDisableStoreSearch"] = "the Store has no search database yet";
        return result;
    }

    public static OptimizePlan Build(WinUtilCatalog catalog, IReadOnlyDictionary<string, string>? notNeeded = null)
    {
        var missing = new List<string>();
        List<WinUtilEntry> Pick(IEnumerable<string> keys)
        {
            var found = new List<WinUtilEntry>();
            foreach (var key in keys)
            {
                if (catalog.Tweaks.TryGetValue(key, out var entry)) found.Add(entry);
                else missing.Add(key);
            }
            return found;
        }

        var tweaks = Pick(Tweaks);
        var skipped = tweaks.Where(t => notNeeded?.ContainsKey(t.Key) == true).Select(t => (t, notNeeded![t.Key])).ToList();
        tweaks = tweaks.Where(t => notNeeded?.ContainsKey(t.Key) != true).ToList();
        var on = Pick(TogglesOn);
        var off = Pick(TogglesOff);
        var appx = catalog.Appx.Values.Where(a => !AppxKeep.Contains(a.Key)).OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase).ToList();
        return new OptimizePlan(catalog.Version, tweaks, on, off, appx, missing, skipped);
    }
}
