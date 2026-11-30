# RigHelper

A personal, minimalist control app for this PC, in the spirit of G-Helper. It lives in the tray and handles:

- **Lighting:** KM10 keyboard and mouse, AW5D cooler, and Gigabyte RGB Fusion 2.
- **Cooling:** sensors, fan curves, and the CPU temperature on the AW5D cooler's screen.
- **Mouse:** pointer speed, DPI and polling rate.
- **Updates:** keeps a list of installed drivers and firmware and notifies when a newer version exists.

Rules it follows:
- No background service, no listening ports, no telemetry.
- It never installs drivers or flashes firmware by itself.

## Status
| Area | State |
|---|---|
| Updates tracker | ✅ NVIDIA, Windows Update and winget are checked automatically; other makers can be marked as checked |
| Sensors | ✅ CPU, GPU, SSD and RAM temperatures plus fan RPM. Full sensors need admin and PawnIO |
| Mouse (Windows pointer speed and precision) | ✅ |
| Lighting: KM10 keyboard and mouse, motherboard (D_LED + LED_C) | ✅ Default / Static / Breathing / Rainbow / Off |
| AW5D cooler screen | ✅ Shows CPU or GPU temperature, load % and clock, or the cooler's own reading |
| Fan curves | ✅ Auto (picks Silent/Balanced/Turbo) · Silent · Balanced · Turbo · Custom · BIOS |
| SSD | ✅ Health line (life, temperature, data written) and daily ADATA firmware check, with the user's consent to send the serial number |
| KM10 DPI / polling rate | ❌ protocol unknown (Nexus doesn't support it either) |

## Build
```
dotnet build RigHelper.slnx
dotnet test RigHelper.slnx
```
Run `src/RigHelper/bin/Debug/net10.0-windows/RigHelper.exe`.

## Files
- Settings: `%APPDATA%\RigHelper\settings.json`
- Logs: `%LOCALAPPDATA%\RigHelper\logs\` (kept for 14 days)
