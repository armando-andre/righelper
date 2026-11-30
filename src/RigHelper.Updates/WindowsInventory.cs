using System.Globalization;
using System.Management;

namespace RigHelper.Updates;

/// <summary>Reads installed drivers and firmware from WMI. Read-only; needs no admin rights.</summary>
public static class WindowsInventory
{
    // Driver classes worth tracking. Inbox Microsoft drivers are skipped (Windows Update owns them).
    private static readonly Dictionary<string, ComponentKind> TrackedClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        ["DISPLAY"] = ComponentKind.Graphics,
        ["MEDIA"] = ComponentKind.Audio,
        ["NET"] = ComponentKind.Network,
        ["BLUETOOTH"] = ComponentKind.Bluetooth,
        ["SYSTEM"] = ComponentKind.Chipset,
        ["SECURITYDEVICES"] = ComponentKind.Chipset,
    };

    /// <summary>USB devices whose firmware revision is shown (vendor:product → display name).</summary>
    public static readonly IReadOnlyDictionary<string, string> TrackedUsb = new Dictionary<string, string>
    {
        ["VID_3402&PID_0305"] = "iBUYPOWER KM10 Keyboard",
        ["VID_3402&PID_0201"] = "iBUYPOWER KM10 Mouse",
        ["VID_3402&PID_0406"] = "iBUYPOWER AW5D Liquid Cooler",
        ["VID_048D&PID_5702"] = "Gigabyte RGB Fusion 2 controller",
    };

    public static SystemInventory Read()
    {
        var components = new List<InstalledComponent>();

        // Present devices and their hardware ids.
        var present = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var idsByDevice = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in Query("SELECT DeviceID, HardwareID, CompatibleID FROM Win32_PnPEntity"))
        {
            var deviceId = e["DeviceID"] as string;
            var hw = (e["HardwareID"] as string[] ?? []).Select(h => h.ToUpperInvariant()).ToArray();
            foreach (var h in hw) present.Add(h);
            foreach (var c in e["CompatibleID"] as string[] ?? []) present.Add(c.ToUpperInvariant());
            if (deviceId is not null) idsByDevice[deviceId] = hw;
        }

        // Third-party drivers of present devices.
        var chipset = new List<(string Name, string Version, DateOnly? Date, string[] Ids)>();
        foreach (var d in Query("SELECT DeviceID, DeviceName, DeviceClass, DriverProviderName, DriverVersion, DriverDate FROM Win32_PnPSignedDriver"))
        {
            var deviceId = d["DeviceID"] as string;
            var provider = (d["DriverProviderName"] as string ?? "").Trim();
            var cls = d["DeviceClass"] as string ?? "";
            if (deviceId is null || !idsByDevice.TryGetValue(deviceId, out var ids)) continue; // not present
            if (provider.Length == 0 || provider.StartsWith("Microsoft", StringComparison.OrdinalIgnoreCase)) continue;
            if (!TrackedClasses.TryGetValue(cls, out var kind)) continue;

            var name = (d["DeviceName"] as string ?? deviceId).Trim();
            var version = d["DriverVersion"] as string ?? "?";
            var date = ParseCimDate(d["DriverDate"] as string);

            if (kind == ComponentKind.Chipset)
            {
                if (provider.Contains("AMD", StringComparison.OrdinalIgnoreCase) || provider.Contains("Advanced Micro", StringComparison.OrdinalIgnoreCase))
                    chipset.Add((name, version, date, ids));
                continue;
            }

            if (kind == ComponentKind.Graphics && provider.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase))
            {
                var nv = VersionUtil.NvidiaFromWindows(version) ?? version;
                components.Add(new("gpu:nvidia", kind, name, "NVIDIA", nv, date, ids));
                continue;
            }

            components.Add(new($"drv:{deviceId}", kind, name, provider, version, date, ids));
        }

        if (chipset.Count > 0)
        {
            var newest = chipset.Max(c => c.Date);
            // The full "AMD Chipset Software" package registers a version; without it only loose drivers exist.
            var package = UninstallVersion("AMD Chipset Software");
            components.Add(new("chipset:amd", ComponentKind.Chipset, package is null ? "AMD chipset drivers" : "AMD Chipset Software", "AMD",
                package ?? $"{chipset.Count} drivers, newest {newest?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "?"}",
                newest, chipset.SelectMany(c => c.Ids).ToArray()));
        }

        // BIOS + board.
        string? board = null;
        foreach (var b in Query("SELECT Product FROM Win32_BaseBoard")) board = (b["Product"] as string)?.Trim();
        foreach (var b in Query("SELECT SMBIOSBIOSVersion, ReleaseDate FROM Win32_BIOS"))
        {
            components.Add(new("bios", ComponentKind.Bios, $"BIOS ({board ?? "motherboard"})", "Gigabyte",
                (b["SMBIOSBIOSVersion"] as string ?? "?").Trim(), ParseCimDate(b["ReleaseDate"] as string), []));
        }

        // SSD firmware.
        foreach (var disk in Query("SELECT FriendlyName, FirmwareVersion, SerialNumber FROM MSFT_PhysicalDisk", @"root\Microsoft\Windows\Storage"))
        {
            var name = (disk["FriendlyName"] as string ?? "Disk").Trim();
            components.Add(new($"ssd:{name}", ComponentKind.Storage, $"{name} firmware", name.Split(' ')[0],
                (disk["FirmwareVersion"] as string ?? "?").Trim(), null, [])
            {
                Serial = (disk["SerialNumber"] as string)?.Trim(),
            });
        }

        // USB peripherals: firmware revision from the REV_xxxx hardware id.
        foreach (var (vidPid, label) in TrackedUsb)
        {
            var rev = present.FirstOrDefault(h => h.StartsWith($"USB\\{vidPid}&REV_", StringComparison.OrdinalIgnoreCase) && !h.Contains("&MI_", StringComparison.Ordinal));
            if (rev is null) continue;
            var code = rev[(rev.IndexOf("&REV_", StringComparison.Ordinal) + 5)..];
            components.Add(new($"usb:{vidPid}", ComponentKind.Peripheral, label, label.Split(' ')[0],
                $"firmware rev {code}", null, [rev]));
        }

        return new SystemInventory(components, present, board);
    }

    /// <summary>DisplayVersion of an installed program (64- and 32-bit uninstall keys).</summary>
    private static string? UninstallVersion(string displayName)
    {
        foreach (var root in new[] { @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" })
        {
            using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(root);
            if (key is null) continue;
            foreach (var name in key.GetSubKeyNames())
            {
                using var app = key.OpenSubKey(name);
                if (app?.GetValue("DisplayName") is string dn && dn.StartsWith(displayName, StringComparison.OrdinalIgnoreCase))
                    return app.GetValue("DisplayVersion") as string;
            }
        }
        return null;
    }

    private static IEnumerable<ManagementBaseObject> Query(string wql, string scope = @"root\cimv2")
    {
        using var searcher = new ManagementObjectSearcher(scope, wql);
        using var results = searcher.Get();
        foreach (var r in results) yield return r;
    }

    private static DateOnly? ParseCimDate(string? cim) =>
        cim is { Length: >= 8 } && DateOnly.TryParseExact(cim[..8], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;
}
