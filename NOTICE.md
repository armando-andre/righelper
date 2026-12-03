# Credits

RigHelper talks to the hardware directly. The device protocols were learned from these open-source projects and re-implemented in RigHelper's own code:

| Device | Learned from | License |
|---|---|---|
| iBUYPOWER Chimera KM10 keyboard and mouse lighting (3402:0305, 3402:0201) | [HYTE Nexus service](https://github.com/hello-nexus/nexus-service): `IbpPeripheralProtocol.cs` | AGPL-3.0 |
| iBUYPOWER AW5D cooler screen, Levelplay variant (3402:0406) | [HYTE Nexus service](https://github.com/hello-nexus/nexus-service): `Aw5Protocol.cs`, `Aw5Hub.cs` | AGPL-3.0 |
| ADATA SSD firmware check (`webapi2.adata.com/ssd_api/ssdFwUpdate`) | ADATA SSD Toolbox 6.2.3, decompiled for interoperability: `SSDToolBox.Api.FwVersionRequest`, `SSDUtils.CheckFwUpdate` | proprietary (only the request format is used; no code copied) |
| Gigabyte RGB Fusion 2 USB, ITE IT5701/IT5702 (048D:5702) | [OpenRGB](https://gitlab.com/CalcProgrammer1/OpenRGB) (Nexus fork `openrgb-headless`): `GigabyteRGBFusion2USBController` | GPL-2.0-only |

Libraries:
- [LibreHardwareMonitorLib](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) (MPL-2.0), used for sensors and fans, through [PawnIO](https://github.com/namazso/PawnIO.Setup).
- [HidSharp](https://www.zer7.com/software/hidsharp) (Apache-2.0), used for USB HID.
- NVIDIA Management Library (`nvml.dll`, installed with the NVIDIA driver), called at runtime for the GPU temperature, load and clock. Nothing from it is shipped with RigHelper.

Optimize and the Apps tab run [WinUtil](https://github.com/ChrisTitusTech/winutil) by Chris Titus Tech (MIT), downloaded at run time from its latest release. Nothing from it is shipped with RigHelper.

RigHelper itself is licensed under the [GNU AGPL-3.0-or-later](LICENSE).

The icons come from the Segoe Fluent Icons font that ships with Windows 11.
