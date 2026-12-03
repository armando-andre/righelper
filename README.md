# RigHelper

A small tray for my own PC. It replaced the vendor apps that came with it.

<img src="docs/main.png" width="300" alt="">

It controls the lighting on my keyboard, mouse and motherboard, runs the fan curves, shows the CPU temperature on the cooler's screen, and tells me when a driver is out of date. It can also run [WinUtil](https://github.com/ChrisTitusTech/winutil) with the settings I use.

Written for my hardware (iBUYPOWER KM10 keyboard and mouse, AW5D cooler, Gigabyte board with RGB Fusion 2, NVIDIA GPU), so it probably won't do much for others (unless you use a coding agent to personalize it), but feel free to take whatever is useful.

    dotnet build RigHelper.slnx

The device protocols were learned from [HYTE Nexus](https://github.com/hello-nexus/nexus-service) and [OpenRGB](https://gitlab.com/CalcProgrammer1/OpenRGB). Sensors and fans use [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor), USB uses [HidSharp](https://www.zer7.com/software/hidsharp).

AGPL-3.0
