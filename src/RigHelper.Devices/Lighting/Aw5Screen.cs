using RigHelper.Devices.Hid;
using RigHelper.Devices.Protocols;

namespace RigHelper.Devices.Lighting;

/// <summary>AW5D pump screen. Call <see cref="Render"/> about once per second; stop calling and it shows its own reading again.</summary>
public sealed class Aw5Screen : IDisposable
{
    private readonly HidPort _port = new("AW5D screen", Aw5Protocol.VendorId, Aw5Protocol.ProductId, Aw5Protocol.ReportLength, Aw5Protocol.UsagePage);

    public bool IsPresent() => _port.IsPresent();

    public bool Render(int tempC, int loadPct, int mhz) =>
        _port.SetFeatures(Aw5Protocol.BuildCycle(tempC, loadPct, mhz), Aw5Protocol.InterFrameMs);

    /// <summary>Drops the handle (used around sleep: a write during USB teardown can wedge the screen).</summary>
    public void Close() => _port.Close();

    public void Dispose() => _port.Dispose();
}
