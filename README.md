<p align="center">
  <img src="docs/icon.png" width="72" alt="">
</p>

<h1 align="center">RigHelper</h1>

<p align="center">
  A tiny, G-Helper-style tray app for a Windows desktop: RGB lighting, fan control, the cooler's screen and driver updates in one place.
</p>

<p align="center">
  <a href="https://github.com/armando-andre/righelper/releases/latest"><img src="https://img.shields.io/github/v/release/armando-andre/righelper" alt="Latest release"></a>
  <a href="LICENSE"><img src="https://img.shields.io/github/license/armando-andre/righelper" alt="License: AGPL-3.0"></a>
  <img src="https://img.shields.io/badge/.NET-10-512BD4" alt=".NET 10">
  <img src="https://img.shields.io/badge/Windows-11-0078D4" alt="Windows 11">
</p>

<p align="center">
  <img src="docs/main.png" width="330" alt="Main window">
  <img src="docs/updates.png" width="430" alt="Drivers and updates">
</p>

RigHelper replaces a pile of vendor apps (HYTE Nexus, iBUYPOWER and ADATA tools) with one small window. It sits in the tray using about **0.2 % of one CPU core and ~40 MB of memory**. It runs no background service, opens no network ports and sends no telemetry.

## Features

- **Cooling.** Auto mode picks Silent, Balanced or Turbo from the CPU and GPU load and temperature. You can also pick a mode yourself, draw a custom fan curve, or hand the fans back to the BIOS.
- **Cooler screen.** Shows the CPU or GPU temperature, load and clock on the AW5D's display, or whichever of the two is hotter.
- **Lighting.** Static, Breathing, Rainbow, Off, or the device's own effect. The color and brightness apply to the keyboard, mouse and motherboard together.
- **Drivers.** Lists the installed drivers and firmware and shows a notification when something newer exists. It checks NVIDIA and Windows Update automatically. For other makers it links to their support page, where you can mark a version as checked. It never installs drivers.
- **Apps.** WinUtil's "Show Installed Apps" and "Install/Upgrade Applications": lists the apps from [WinUtil](https://github.com/ChrisTitusTech/winutil)'s catalog that are installed, marks the ones with an upgrade, and has WinUtil install or upgrade the ticked ones.
- **Optimize.** Runs the latest WinUtil with a fixed profile for a gaming and programming desktop (debloat, telemetry off, Windows Update set to WinUtil's "Recommended"). It shows everything it will change and asks first. See [Optimize](#optimize).

<p align="center"><img src="docs/fans.png" width="380" alt="Custom fan curve"></p>

## Hardware

RigHelper was built for one specific PC. It talks to these devices directly:

| Device | USB ID | What RigHelper does |
|---|---|---|
| iBUYPOWER Chimera **KM10** keyboard | `3402:0305` | Lighting |
| iBUYPOWER Chimera **KM10** mouse | `3402:0201` | Lighting |
| iBUYPOWER **AW5D** liquid cooler (Levelplay screen) | `3402:0406` | Live temperature on the screen |
| Gigabyte **RGB Fusion 2** (ITE IT5701/IT5702) | `048D:5702` | Motherboard lighting |
| Motherboard fan headers (ITE Super I/O, tested on IT8689E) | – | Fan curves, through LibreHardwareMonitor and PawnIO |
| NVIDIA GPU | – | Temperature, load and clock, through NVML |

Devices that aren't plugged in are skipped. Other Gigabyte boards with RGB Fusion 2 and an ITE fan chip will probably work. If your hardware is different, the device code lives in `src/RigHelper.Devices`, and each protocol is a single small class.

## Install

1. Install the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (x64).
2. For CPU temperatures and fan control, install [PawnIO](https://github.com/namazso/PawnIO.Setup/releases). It's the signed driver that LibreHardwareMonitor uses. Without it you still get lighting, the GPU readings and updates.
3. Download `RigHelper-<version>-win-x64.zip` from [Releases](https://github.com/armando-andre/righelper/releases/latest) and extract it.
4. Open **Terminal (Admin)** in that folder and run:
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\install.ps1
   ```

The installer:
- copies RigHelper to `C:\Program Files\RigHelper`;
- adds a sign-in task that starts it with admin rights, so fan control works with no UAC prompt at every boot;
- adds a Start menu shortcut.

To remove it, run `.\uninstall.ps1` the same way. Your settings in `%APPDATA%\RigHelper` are kept.

The exe isn't code-signed, so Windows SmartScreen may warn the first time you run it. Each release lists the file's SHA-256 so you can check it.

## Safety

Fan control is the risky part, so RigHelper is cautious:
- Fans never go below 30 %.
- Headers it detects as a pump are never slowed down.
- If the CPU reaches 90 °C or the GPU reaches 85 °C, every fan goes to 100 %.
- A fan that reads 0 RPM is handed back to the BIOS.
- If the CPU temperature disappears, the BIOS takes over again.
- When RigHelper quits or crashes, every header goes back to BIOS control.

RigHelper never flashes firmware and never installs drivers. Apps and Optimize change the system only after you click and confirm.

## Optimize

The Optimize button downloads the latest [WinUtil](https://github.com/ChrisTitusTech/winutil) release (the script `irm https://christitus.com/win | iex` runs), checks every setting below against that version, shows the list and asks. If you confirm, an admin console opens and:

1. WinUtil's own headless mode (`-Config`) creates a restore point, applies the tweaks and removes the AppX packages;
2. WinUtil's "Recommended" Windows Update profile is applied (feature updates deferred 365 days, quality updates 4 days, no drivers through Windows Update);
3. WinUtil's own toggle functions switch the toggles on and off (its headless mode can only switch them on), then Explorer restarts once.

A tweak with nothing to act on yet is skipped and listed in the confirmation (for example, blocking Store search results needs the Store's search database, which only exists once the Store has been used).

**Preview** opens the same console, prints the plan and the current values, and changes nothing. The log goes to `%LOCALAPPDATA%\RigHelper\logs`.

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

## Build from source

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

[AGPL-3.0-or-later](LICENSE). This is an independent project, not affiliated with iBUYPOWER, HYTE, Gigabyte, NVIDIA, ADATA or AMD. All trademarks belong to their owners. It's provided as is, with no warranty: use the fan control at your own risk.
