# RigHelper

A personal, minimalist control app for this PC, in the spirit of G-Helper. It lives in the tray and handles:

- **Lighting:** KM10 keyboard and mouse, AW5D cooler, and Gigabyte RGB Fusion 2.
- **Cooling:** sensors, fan curves, and the CPU temperature on the AW5D cooler's screen.
- **Mouse:** pointer speed, DPI and polling rate.
- **Updates:** keeps a list of installed drivers and firmware and notifies when a newer version exists.

Rules it follows:
- No background service, no listening ports, no telemetry.
- It never installs drivers or flashes firmware by itself.

## Build
```
dotnet build RigHelper.slnx
dotnet test RigHelper.slnx
```
Run `src/RigHelper/bin/Debug/net10.0-windows/RigHelper.exe`.

## Files
- Settings: `%APPDATA%\RigHelper\settings.json`
- Logs: `%LOCALAPPDATA%\RigHelper\logs\` (kept for 14 days)
