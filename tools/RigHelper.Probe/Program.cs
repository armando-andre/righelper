using RigHelper.Core;
using RigHelper.Updates;

// Usage: RigHelper.Probe updates | winutil | sensors
var command = args.FirstOrDefault() ?? "help";
switch (command)
{
    case "updates":
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("RigHelper/0.1");
        var settings = new UpdateSettings { AdataFirmwareCheck = args.Contains("--adata") };
        var checker = new UpdateChecker(
            [new NvidiaProvider(http, settings), new WindowsUpdateProvider(), new ManualLinksProvider(), new AdataFirmwareProvider(http, settings)],
            WindowsInventory.Read);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var report = await checker.CheckAsync();
        Console.WriteLine($"Checked in {sw.Elapsed.TotalSeconds:N1}s. NVIDIA ids: {settings.Nvidia?.SeriesId}/{settings.Nvidia?.ProductId}/{settings.Nvidia?.OsId}");
        foreach (var e in report.Errors) Console.WriteLine($"ERROR {e}");
        foreach (var i in report.Items)
            Console.WriteLine($"{i.State,-16} {i.Kind,-11} {i.Name,-48} {i.Installed,-28} -> {i.Latest ?? "-",-12} [{i.Source}] {i.Url}");
        break;
    }
    case "winutil":
    {
        // Latest WinUtil: the Optimize plan for this PC and the installed catalog apps (read-only).
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        var winutil = await RigHelper.Updates.WinUtil.WinUtilScript.GetAsync(http, TimeSpan.Zero);
        var c = winutil.Catalog;
        Console.WriteLine($"WinUtil {c.Version}: {c.Apps.Count} apps, {c.Tweaks.Count} tweaks/toggles, {c.Appx.Count} AppX");
        var plan = RigHelper.Updates.WinUtil.OptimizeProfile.Build(c);
        Console.WriteLine($"Tweaks ({plan.Tweaks.Count}): {string.Join(", ", plan.Tweaks.Select(t => t.Name))}");
        Console.WriteLine($"On ({plan.TogglesOn.Count}): {string.Join(", ", plan.TogglesOn.Select(t => t.Name))}");
        Console.WriteLine($"Off ({plan.TogglesOff.Count}): {string.Join(", ", plan.TogglesOff.Select(t => t.Name))}");
        Console.WriteLine($"AppX ({plan.AppxRemove.Count}): {string.Join(", ", plan.AppxRemove.Select(t => t.Name))}");
        Console.WriteLine($"Missing: {string.Join(", ", plan.Missing)}");
        foreach (var a in await RigHelper.Updates.WinUtil.InstalledApps.FindAsync(c))
            Console.WriteLine($"  {a.App.Key,-34} {a.App.Name,-28} {a.App.WingetId,-32} {a.Version,-16} -> {a.Available ?? "latest"}");
        break;
    }
    case "sensors":
    {
        // Full LibreHardwareMonitor tree (needs admin + PawnIO for motherboard/CPU sensors).
        Console.WriteLine($"Admin: {Environment.IsPrivilegedProcess}  PawnIO: {LibreHardwareMonitor.PawnIo.PawnIo.IsInstalled} {LibreHardwareMonitor.PawnIo.PawnIo.Version}");
        var computer = new LibreHardwareMonitor.Hardware.Computer
        {
            IsCpuEnabled = true, IsGpuEnabled = true, IsMotherboardEnabled = true, IsStorageEnabled = true,
            IsControllerEnabled = true, IsMemoryEnabled = true, IsNetworkEnabled = false, IsPsuEnabled = true,
        };
        computer.Open();
        void Dump(LibreHardwareMonitor.Hardware.IHardware hw, string indent)
        {
            hw.Update();
            Console.WriteLine($"{indent}[{hw.HardwareType}] {hw.Name}  ({hw.Identifier})");
            foreach (var s in hw.Sensors)
                Console.WriteLine($"{indent}    {s.SensorType,-12} {s.Name,-36} {(s.Value?.ToString("0.##") ?? "-"),10}  {s.Identifier}");
            foreach (var sub in hw.SubHardware) Dump(sub, indent + "    ");
        }
        foreach (var hw in computer.Hardware) Dump(hw, "");
        computer.Close();
        break;
    }
    case "glyphs":
    {
        // glyphs <startHex> <count> <out.png> : contact sheet of an icon font, to pick icons by eye.
        int start = Convert.ToInt32(args[1], 16), count = int.Parse(args[2]);
        const int cols = 24, cell = 52;
        int rows = (count + cols - 1) / cols;
        using var bmp = new System.Drawing.Bitmap(cols * cell, rows * cell);
        using var g = System.Drawing.Graphics.FromImage(bmp);
        g.Clear(System.Drawing.Color.FromArgb(24, 24, 27));
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using var icon = new System.Drawing.Font("Segoe Fluent Icons", 18f, System.Drawing.GraphicsUnit.Pixel);
        using var label = new System.Drawing.Font("Consolas", 9f, System.Drawing.GraphicsUnit.Pixel);
        for (int i = 0; i < count; i++)
        {
            int x = i % cols * cell, y = i / cols * cell;
            g.DrawString(char.ConvertFromUtf32(start + i), icon, System.Drawing.Brushes.White, x + 14, y + 6);
            g.DrawString((start + i).ToString("X4"), label, System.Drawing.Brushes.Gray, x + 12, y + 38);
        }
        bmp.Save(args[3], System.Drawing.Imaging.ImageFormat.Png);
        break;
    }
    case "hid":
    {
        // Read-only: list HID collections of the devices RigHelper drives (no reports are sent).
        foreach (var d in HidSharp.DeviceList.Local.GetHidDevices().Where(d => d.VendorID is 0x3402 or 0x048D).OrderBy(d => d.ProductID))
        {
            string usage = "?";
            try
            {
                var items = d.GetReportDescriptor().DeviceItems;
                usage = string.Join(",", items.SelectMany(i => i.Usages.GetAllValues()).Select(u => $"{u >> 16:X4}:{u & 0xFFFF:X4}").Distinct());
            }
            catch (Exception ex) { usage = "err " + ex.GetType().Name; }
            Console.WriteLine($"{d.VendorID:X4}:{d.ProductID:X4} feat={d.GetMaxFeatureReportLength(),3} in={d.GetMaxInputReportLength(),3} out={d.GetMaxOutputReportLength(),3} usage={usage}  {d.GetFriendlyName()}");
        }
        break;
    }
    case "fusion-info":
    {
        // Query only (CC 60 = "send me your info block"); changes no lighting.
        using var port = new RigHelper.Devices.Hid.HidPort("probe fusion", 0x048D, 0x5702, 64, 0xFF89);
        Console.WriteLine($"open: {port.TryOpen()}  request: {port.SetFeature(RigHelper.Devices.Protocols.Fusion2Protocol.InfoRequest())}");
        var raw = port.GetFeature(0xCC);
        Console.WriteLine(raw is null ? "no reply" : $"info: {RigHelper.Devices.Protocols.Fusion2Protocol.ParseInfo(raw)}  raw: {Convert.ToHexString(raw[..16])}");
        break;
    }
    case "fusion-zone-test":
    {
        // Visual test: which lights follow which Fusion 2 register. Holds each step, then restores static white.
        // Nothing is saved to the chip's flash.
        var hold = args.Length > 1 ? int.Parse(args[1]) : 8;
        using var port = new RigHelper.Devices.Hid.HidPort("probe fusion", 0x048D, 0x5702, 64, 0xFF89);
        static byte[] Zone(byte reg, uint mask, RigHelper.Devices.Rgb c)
        {
            var p = RigHelper.Devices.Protocols.Fusion2Protocol.EffectAll(RigHelper.Devices.Protocols.FusionEffect.Static, c, 255);
            p[1] = reg;
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(p.AsSpan(2), mask);
            return p;
        }
        var apply = RigHelper.Devices.Protocols.Fusion2Protocol.ApplyAll();
        var purple = new RigHelper.Devices.Rgb(160, 0, 255);
        var steps = new (string Label, byte[][] Packets)[]
        {
            ("1 RED    = what RigHelper normally sends (register 0x20, all zones)", [Zone(0x20, 0xFF, new(255, 0, 0)), apply]),
            ("2 GREEN  = ARGB header D_LED1 only (register 0x25)", [Zone(0x25, 1u << 5, new(0, 255, 0)), apply]),
            ("3 BLUE   = ARGB header D_LED2 only (register 0x26)", [Zone(0x26, 1u << 6, new(0, 0, 255)), apply]),
            ("4 PURPLE = onboard zones (registers 0x20-0x24, 0x27)", [Zone(0x20, 0x01, purple), Zone(0x21, 0x02, purple), Zone(0x22, 0x04, purple), Zone(0x23, 0x08, purple), Zone(0x24, 0x10, purple), Zone(0x27, 0x80, purple), apply]),
        };
        Console.WriteLine($"open: {port.TryOpen()}");
        foreach (var (label, packets) in steps)
        {
            Console.WriteLine($"{DateTime.Now:HH:mm:ss} step {label}: {(port.SetFeatures(packets, gapMs: 5) ? "sent" : "FAILED")}");
            Thread.Sleep(hold * 1000);
        }
        Console.WriteLine($"{DateTime.Now:HH:mm:ss} restore white: {port.SetFeatures([Zone(0x20, 0xFF, new(255, 255, 255)), apply], gapMs: 5)}");
        break;
    }
    case "screen-test":
    {
        // Shows 42 C / 12 % / 4321 MHz for ~10 s, then stops (the cooler returns to its own reading).
        using var screen = new RigHelper.Devices.Lighting.Aw5Screen();
        for (var i = 0; i < 10; i++)
        {
            Console.WriteLine($"cycle {i}: {(screen.Render(42, 12, 4321) ? "accepted" : "FAILED")}");
            Thread.Sleep(RigHelper.Devices.Protocols.Aw5Protocol.CycleMs);
        }
        break;
    }
    case "kb-test":
    {
        // Green for 5 s on keyboard + mouse, then hand back to the device's own effect.
        using var kb = new RigHelper.Devices.Lighting.ChimeraDevice(RigHelper.Devices.Protocols.ChimeraKind.Keyboard);
        using var mouse = new RigHelper.Devices.Lighting.ChimeraDevice(RigHelper.Devices.Protocols.ChimeraKind.Mouse);
        var green = new RigHelper.Devices.Rgb(0, 255, 60);
        for (var i = 0; i < 5; i++)
        {
            var k = kb.Write(Enumerable.Repeat(green, 24).ToArray());
            var m = mouse.Write(Enumerable.Repeat(green, 3).ToArray());
            Console.WriteLine($"second {i}: keyboard {(k ? "ok" : "FAILED")}, mouse {(m ? "ok" : "FAILED")}");
            Thread.Sleep(1000);
        }
        kb.Release();
        mouse.Release();
        Console.WriteLine("released to firmware");
        break;
    }
    case "fan-identify":
    {
        // Admin. For each fan control channel: raise to 100% for 6 s (never lower), see which RPM moves, restore BIOS control.
        var computer = new LibreHardwareMonitor.Hardware.Computer { IsMotherboardEnabled = true };
        computer.Open();
        var sio = computer.Hardware.SelectMany(h => h.SubHardware).First(h => h.HardwareType == LibreHardwareMonitor.Hardware.HardwareType.SuperIO);
        sio.Update(); Thread.Sleep(1000); sio.Update(); // fan sensors appear after the first readings
        var fans = sio.Sensors.Where(x => x.SensorType == LibreHardwareMonitor.Hardware.SensorType.Fan).ToList();
        var controls = sio.Sensors.Where(x => x.SensorType == LibreHardwareMonitor.Hardware.SensorType.Control && x.Control is not null).ToList();
        float[] Rpm() { sio.Update(); return fans.Select(f => f.Value ?? 0).ToArray(); }
        float[] Avg(int seconds) { var acc = new float[fans.Count]; for (var i = 0; i < seconds * 2; i++) { var r = Rpm(); for (var j = 0; j < acc.Length; j++) acc[j] += r[j]; Thread.Sleep(500); } return acc.Select(a => a / (seconds * 2)).ToArray(); }
        Console.WriteLine($"{sio.Name}: fans {string.Join(", ", fans.Select(f => f.Name))}; controls {string.Join(", ", controls.Select(c => c.Name))}");
        try
        {
            foreach (var c in controls)
            {
                sio.Update();
                var mode = c.Control!.ControlMode;
                var before = Avg(2);
                c.Control.SetSoftware(100);
                Thread.Sleep(4000);
                var after = Avg(2);
                c.Control.SetDefault();
                Console.WriteLine($"{c.Name} (mode was {mode}, duty read {c.Value?.ToString("0") ?? "-"}%): " +
                    string.Join("  ", fans.Select((f, j) => $"{f.Name} {before[j]:0}->{after[j]:0}")));
                Thread.Sleep(4000);
            }
        }
        finally
        {
            foreach (var c in controls) c.Control!.SetDefault();
            computer.Close();
            Console.WriteLine("All channels back on BIOS control.");
        }
        break;
    }
    case "hid-listen":
    {
        // Read-only: print input reports from every openable collection of VID:PID for N seconds.
        int vid = Convert.ToInt32(args[1], 16), pid = Convert.ToInt32(args[2], 16), seconds = int.Parse(args[3]);
        var until = DateTime.Now.AddSeconds(seconds);
        var threads = new List<Thread>();
        foreach (var d in HidSharp.DeviceList.Local.GetHidDevices(vid, pid).Where(d => d.GetMaxInputReportLength() > 0))
        {
            string usage;
            try { usage = string.Join(",", d.GetReportDescriptor().DeviceItems.SelectMany(i => i.Usages.GetAllValues()).Select(u => $"{u >> 16:X4}:{u & 0xFFFF:X4}").Distinct()); }
            catch { usage = "?"; }
            if (!d.TryOpen(out var stream)) { Console.WriteLine($"[{usage} in={d.GetMaxInputReportLength()}] not openable (owned by Windows)"); continue; }
            Console.WriteLine($"[{usage} in={d.GetMaxInputReportLength()}] listening");
            var t = new Thread(() =>
            {
                using (stream)
                {
                    stream.ReadTimeout = 500;
                    var buf = new byte[d.GetMaxInputReportLength()];
                    while (DateTime.Now < until)
                    {
                        try { var n = stream.Read(buf); Console.WriteLine($"{DateTime.Now:HH:mm:ss.fff} [{usage}] {Convert.ToHexString(buf, 0, n)}"); }
                        catch (TimeoutException) { }
                        catch (IOException) { break; }
                    }
                }
            }) { IsBackground = true };
            t.Start();
            threads.Add(t);
        }
        foreach (var t in threads) t.Join();
        Console.WriteLine("done");
        break;
    }
    case "make-icon":
    {
        // make-icon <out.ico> <preview.png>: renders the app icon at all Windows sizes (PNG-compressed ICO).
        int[] sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256];
        var pngs = sizes.Select(sz =>
        {
            using var bmp = new System.Drawing.Bitmap(sz, sz);
            using (var g = System.Drawing.Graphics.FromImage(bmp)) AppIcon.Draw(g, sz);
            using var ms = new MemoryStream();
            bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
            return ms.ToArray();
        }).ToArray();
        using (var ico = new BinaryWriter(File.Create(args[1])))
        {
            ico.Write((short)0); ico.Write((short)1); ico.Write((short)sizes.Length);
            var offset = 6 + 16 * sizes.Length;
            for (var i = 0; i < sizes.Length; i++)
            {
                ico.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i])); ico.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                ico.Write((byte)0); ico.Write((byte)0); ico.Write((short)1); ico.Write((short)32);
                ico.Write(pngs[i].Length); ico.Write(offset);
                offset += pngs[i].Length;
            }
            foreach (var png in pngs) ico.Write(png);
        }
        // Preview: every size on dark and light backgrounds.
        using (var sheet = new System.Drawing.Bitmap(720, 300))
        using (var g = System.Drawing.Graphics.FromImage(sheet))
        {
            g.Clear(System.Drawing.Color.FromArgb(24, 24, 27));
            using (var light = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(243, 243, 243))) g.FillRectangle(light, 0, 150, 720, 150);
            for (var row = 0; row < 2; row++)
            {
                var x = 10;
                foreach (var sz in new[] { 16, 24, 32, 48, 64, 128 })
                {
                    using var bmp = new System.Drawing.Bitmap(sz, sz);
                    using (var gg = System.Drawing.Graphics.FromImage(bmp)) AppIcon.Draw(gg, sz);
                    g.DrawImage(bmp, x, row * 150 + (150 - sz) / 2, sz, sz);
                    x += sz + 24;
                }
            }
            sheet.Save(args[2], System.Drawing.Imaging.ImageFormat.Png);
        }
        Console.WriteLine($"wrote {args[1]} ({new FileInfo(args[1]).Length:N0} bytes)");
        break;
    }
    default:
        Console.WriteLine("RigHelper.Probe commands: updates | sensors | glyphs | hid | fusion-info | screen-test | kb-test | fan-identify | hid-listen");
        break;
}
