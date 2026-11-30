using System.Runtime.InteropServices;

namespace RigHelper.Devices;

/// <summary>Windows pointer settings (same values as Settings > Bluetooth &amp; devices > Mouse). Saved to the user profile.</summary>
public static class WindowsMouse
{
    private const uint SpiGetMouse = 0x0003, SpiSetMouse = 0x0004, SpiGetMouseSpeed = 0x0070, SpiSetMouseSpeed = 0x0071;
    private const uint SpifUpdateIniFile = 0x01, SpifSendChange = 0x02;

    /// <summary>Pointer speed, 1 (slowest) to 20 (fastest). Windows default is 10.</summary>
    public static int Speed
    {
        get
        {
            int speed = 10;
            SystemParametersInfo(SpiGetMouseSpeed, 0, ref speed, 0);
            return speed;
        }
        set
        {
            var v = Math.Clamp(value, 1, 20);
            if (!SystemParametersInfo(SpiSetMouseSpeed, 0, (IntPtr)v, SpifUpdateIniFile | SpifSendChange))
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }
    }

    /// <summary>"Enhance pointer precision" (mouse acceleration). Gamers usually turn it off.</summary>
    public static bool EnhancePrecision
    {
        get
        {
            var p = new int[3];
            SystemParametersInfo(SpiGetMouse, 0, p, 0);
            return p[2] != 0;
        }
        set
        {
            // Windows' own values: on = thresholds 6/10, acceleration 1; off = all zero.
            var p = value ? new[] { 6, 10, 1 } : new[] { 0, 0, 0 };
            if (!SystemParametersInfo(SpiSetMouse, 0, p, SpifUpdateIniFile | SpifSendChange))
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SystemParametersInfo(uint action, uint param, ref int value, uint winIni);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SystemParametersInfo(uint action, uint param, IntPtr value, uint winIni);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SystemParametersInfo(uint action, uint param, int[] value, uint winIni);
}
