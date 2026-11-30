# RigHelper

A personal, minimalist control app for one specific PC (Gigabyte motherboard with RGB Fusion 2, iBUYPOWER KM10 keyboard and mouse, AW5D cooler, RTX 5070), in the spirit of G-Helper. It lives in the tray and handles:

- **Lighting:** KM10 keyboard and mouse, AW5D cooler, and Gigabyte RGB Fusion 2.
- **Cooling:** sensors, fan curves, and the CPU temperature on the AW5D cooler's screen.
- **Updates:** keeps a list of installed drivers and firmware and notifies when a newer version exists.

Rules it follows:
- No background service, no listening ports, no telemetry.
- Light: about 0.2 % of one CPU core and ~40 MB of private memory while it sits in the tray.
- It never installs drivers or flashes firmware by itself.

## Status
| Area | State |
|---|---|
| Updates tracker | ✅ NVIDIA, Windows Update and winget are checked automatically; other makers can be marked as checked |
| Sensors | ✅ CPU and GPU temperature, load and clock, plus fan RPM. The GPU is read through NVIDIA's NVML; CPU and fans need admin and PawnIO |
| Lighting: KM10 keyboard and mouse, motherboard (D_LED + LED_C) | ✅ Default / Static / Breathing / Rainbow / Off |
| AW5D cooler screen | ✅ Shows CPU or GPU temperature, load % and clock, or the cooler's own reading |
| Fan curves | ✅ Auto (picks Silent/Balanced/Turbo) · Silent · Balanced · Turbo · Custom · BIOS |
| SSD firmware | ✅ Daily ADATA firmware check in Drivers & Updates, with the user's consent to send the serial number |

## Build
```
dotnet build RigHelper.slnx
dotnet test RigHelper.slnx
```
Run `src/RigHelper/bin/Debug/net10.0-windows/RigHelper.exe`.

## Install
```
dotnet publish src/RigHelper/RigHelper.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o publish
powershell -ExecutionPolicy Bypass -File tools\install.ps1   # elevated
```
This installs to `C:\Program Files\RigHelper`, adds a logon task that runs it with admin rights (no UAC prompt at sign-in) and a Start menu shortcut. `tools\uninstall.ps1` undoes it. Needs the .NET 10 Desktop Runtime.

## Files
- Settings: `%APPDATA%\RigHelper\settings.json`
- Logs: `%LOCALAPPDATA%\RigHelper\logs\` (kept for 14 days)
