<p align="center">
  <img src="docs/icon.png" width="72" alt="">
</p>

<h1 align="center">RigHelper</h1>

<p align="center">
  The little tray app I wrote to run my own Windows desktop.
</p>

<p align="center">
  <img src="docs/main.png" width="330" alt="Main window">
  <img src="docs/updates.png" width="430" alt="Drivers and apps">
</p>

This is a personal project, not a product. My PC came with a pile of vendor apps (HYTE Nexus, iBUYPOWER and ADATA tools) for lighting, fans and the cooler's screen, so I replaced them with one small window in the G-Helper style that does exactly what I need. It idles at about 0.2 % of one CPU core and ~40 MB of memory, runs no background service, opens no network ports and sends no telemetry.

I'm sharing the code so anyone can read it, learn from it, or take pieces of it. It's written for one machine and one person's preferences, so expect to change things if you run it on yours. There's no support, roadmap or release schedule.

## What it does

- **Cooling.** Auto mode picks Silent, Balanced or Turbo from the CPU and GPU load and temperature. You can also pick a mode yourself, draw a custom fan curve, or hand the fans back to the BIOS.
- **Cooler screen.** Shows the CPU or GPU temperature, load and clock on the AW5D's display, or whichever of the two is hotter.
- **Lighting.** Static, Breathing, Rainbow, Off, or the device's own effect. The color and brightness apply to the keyboard, mouse and motherboard together.
- **Drivers.** Lists the installed drivers and firmware and shows a notification when something newer exists. It checks NVIDIA and Windows Update automatically. For other makers it links to their support page, where you can mark a version as checked. It never installs drivers.
- **Apps.** WinUtil's "Show Installed Apps" and "Install/Upgrade Applications": lists the apps from [WinUtil](https://github.com/ChrisTitusTech/winutil)'s catalog that are installed, marks the ones with an upgrade, and has WinUtil install or upgrade the ticked ones.
- **Optimize.** Runs the latest WinUtil with the fixed profile I use on this PC (debloat, telemetry off, Windows Update set to WinUtil's "Recommended"). It shows everything it will change and asks first. See [Optimize](#optimize).

<p align="center"><img src="docs/fans.png" width="380" alt="Custom fan curve"></p>

## My hardware

RigHelper talks to these devices directly:

| Device | USB ID | What RigHelper does |
|---|---|---|
| iBUYPOWER Chimera **KM10** keyboard | `3402:0305` | Lighting |
| iBUYPOWER Chimera **KM10** mouse | `3402:0201` | Lighting |
| iBUYPOWER **AW5D** liquid cooler (Levelplay screen) | `3402:0406` | Live temperature on the screen |
| Gigabyte **RGB Fusion 2** (ITE IT5701/IT5702) | `048D:5702` | Motherboard lighting |
| Motherboard fan headers (ITE Super I/O, tested on IT8689E) | – | Fan curves, through LibreHardwareMonitor and PawnIO |
| NVIDIA GPU | – | Temperature, load and clock, through NVML |

Devices that aren't plugged in are skipped. A similar PC (a Gigabyte board with RGB Fusion 2 and an ITE fan chip) would probably work. For anything else, the device code lives in `src/RigHelper.Devices`, and each protocol is a single small class.

## Running it yourself

If your setup is close enough to mine, you're welcome to try it:

1. Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and, for CPU temperatures and fan control, [PawnIO](https://github.com/namazso/PawnIO.Setup/releases) (the signed driver LibreHardwareMonitor uses).
2. Build and install it with the commands under [Building](#building). `tools\install.ps1` copies it to `C:\Program Files\RigHelper`, adds a sign-in task that starts it with admin rights (so fan control works without a UAC prompt) and a Start menu shortcut. `tools\uninstall.ps1` removes it and keeps the settings in `%APPDATA%\RigHelper`.

There's also an older build (0.3.0, before Apps and Optimize) on the [releases page](https://github.com/armando-andre/righelper/releases). The exe isn't code-signed.

## Safety

Fan control is the risky part, so it's cautious:
- Fans never go below 30 %.
- Headers it detects as a pump are never slowed down.
- If the CPU reaches 90 °C or the GPU reaches 85 °C, every fan goes to 100 %.
- A fan that reads 0 RPM is handed back to the BIOS.
- If the CPU temperature disappears, the BIOS takes over again.
- When RigHelper quits or crashes, every header goes back to BIOS control.

RigHelper never flashes firmware and never installs drivers. Apps and Optimize change the system only after you click and confirm.

## Optimize

Optimize is my own Windows setup routine. The button downloads the latest [WinUtil](https://github.com/ChrisTitusTech/winutil) release (the script `irm https://christitus.com/win | iex` runs), checks every setting below against that version, shows the list and asks. If you confirm, an admin console opens and:

1. WinUtil's own headless mode (`-Config`) creates a restore point, applies the tweaks and removes the AppX packages;
2. WinUtil's "Recommended" Windows Update profile is applied (feature updates deferred 365 days, quality updates 4 days, no drivers through Windows Update);
3. WinUtil's own toggle functions switch the toggles on and off (its headless mode can only switch them on), then Explorer restarts once.

If Windows doesn't bring the taskbar back after Explorer restarts, the runner starts Explorer itself. A tweak with nothing to act on yet is skipped and listed in the confirmation (for example, blocking Store search results needs the Store's search database, which only exists once the Store has been used).

**Preview** opens the same console, prints the plan and the current values, and changes nothing. The log goes to `%LOCALAPPDATA%\RigHelper\logs`.

The profile is tuned for how I use this PC (programming and gaming):

| | |
|---|---|
| Tweaks | Chris Titus's "Standard" set, plus what he adds on a desktop (hibernation off, no Store results in search, no device companion apps, remove Edge, OneDrive and Windows AI), plus Widgets, background Store apps, Explorer Home and Gallery, classic right-click menu, and blocking Razer and Logitech auto-installers |
| Toggles on | File extensions, hidden files, long paths, verbose blue screens, Game Mode |
| Toggles off | Bing in Start search, Start recommendations, Settings home page, mouse acceleration, Sticky Keys |
| AppX removed | Everything in WinUtil's AppX list except Paint, Notepad and Snipping Tool (reinstall others from the Store when needed) |

Left out on purpose: disabling IPv6 or preferring IPv4 (some home internet, mobile carriers especially, is IPv6 underneath), svchost splitting (slower with 16 GB or more), "best performance" visual effects and search indexing off (no real gain on a modern CPU), turning notifications off, reserved storage, UTC time, and the Ultimate Performance plan. The profile lives in `src/RigHelper.Updates/WinUtil/OptimizeProfile.cs`.

Big Windows updates bring some of this back, so it's safe to run again.

## Privacy

RigHelper only goes online for these:
- NVIDIA's public driver lookup;
- Windows Update, which only searches;
- winget, to list installed apps;
- the latest WinUtil script from christitus.com (GitHub), when you open Apps or click Optimize.

The ADATA SSD firmware check is **off by default**, because ADATA's API needs the drive's serial number. To turn it on, set `"adataFirmwareCheck": true` under `"updates"` in `%APPDATA%\RigHelper\settings.json`.

## Building

```powershell
dotnet build RigHelper.slnx
dotnet test RigHelper.slnx
dotnet publish src/RigHelper/RigHelper.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o publish
powershell -ExecutionPolicy Bypass -File tools\install.ps1   # elevated
```

How the code is organized:

| Folder | What's in it |
|---|---|
| `src/RigHelper` | The tray app and its windows (WinForms, drawn in code) |
| `src/RigHelper.Core` | Settings and logging |
| `src/RigHelper.Devices` | USB HID protocols, lighting, the cooler screen, sensors and fan control |
| `src/RigHelper.Updates` | Driver inventory and update providers; WinUtil catalog, installed apps and the Optimize profile |
| `tools/RigHelper.Probe` | A developer console for poking at devices |

Logs go to `%LOCALAPPDATA%\RigHelper\logs` and are kept for 14 days.

## Credits

The device protocols were learned from [HYTE Nexus](https://github.com/hello-nexus/nexus-service) and [OpenRGB](https://gitlab.com/CalcProgrammer1/OpenRGB) and re-implemented here. Sensors come from [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor), and USB HID access from [HidSharp](https://www.zer7.com/software/hidsharp). The layout is inspired by [G-Helper](https://github.com/seerge/g-helper). [NOTICE.md](NOTICE.md) has the details.

## License

[AGPL-3.0-or-later](LICENSE): use it, copy it, change it, share it. The one condition is that if you share a modified version, its source stays open under the same license. (Some device code is based on AGPL and GPL projects, see [NOTICE.md](NOTICE.md), so this license comes with it.)

Not affiliated with iBUYPOWER, HYTE, Gigabyte, NVIDIA, ADATA, AMD or Chris Titus Tech. All trademarks belong to their owners. Provided as is, with no warranty: fan control and Windows tweaks are at your own risk.
