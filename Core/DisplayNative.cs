using System.Runtime.InteropServices;

namespace NvPanel.Core;

public sealed record DisplayMode(int Width, int Height, int RefreshRate);

public sealed class DisplayState
{
    public int Width { get; init; }
    public int Height { get; init; }
    public int RefreshRate { get; init; }
    public int BitsPerPixel { get; init; }
    public string AdapterName { get; init; } = "";
    public string MonitorName { get; init; } = "";
    public string DeviceName { get; init; } = "";
    public IReadOnlyList<DisplayMode> Modes { get; init; } = Array.Empty<DisplayMode>();
    public string Summary => $"{Width} × {Height} @ {RefreshRate} Hz";
}

public sealed record DisplayChangeResult(bool Success, string Message);

/// <summary>Win32 display mode enumeration and switching (works independently of NVAPI).</summary>
public static class DisplayNative
{
    private const int EnumCurrentSettings = -1;
    private const uint CdsUpdateregistry = 0x00000001;
    private const uint CdsTest = 0x00000002;

    private const uint DmBitsPerPel = 0x00040000;
    private const uint DmPelsWidth = 0x00080000;
    private const uint DmPelsHeight = 0x00100000;
    private const uint DmDisplayFrequency = 0x00400000;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public ushort dmSpecVersion;
        public ushort dmDriverVersion;
        public ushort dmSize;
        public ushort dmDriverExtra;
        public uint dmFields;
        public int dmPositionX;
        public int dmPositionY;
        public uint dmDisplayOrientation;
        public uint dmDisplayFixedOutput;
        public short dmColor;
        public short dmDuplex;
        public short dmYResolution;
        public short dmTTOption;
        public short dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public ushort dmLogPixels;
        public uint dmBitsPerPel;
        public uint dmPelsWidth;
        public uint dmPelsHeight;
        public uint dmDisplayFlags;
        public uint dmDisplayFrequency;
        public uint dmICMMethod;
        public uint dmICMIntent;
        public uint dmMediaType;
        public uint dmDitherType;
        public uint dmReserved1;
        public uint dmReserved2;
        public uint dmPanningWidth;
        public uint dmPanningHeight;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DISPLAY_DEVICE
    {
        public int cb;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
        public int StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "EnumDisplaySettingsW", SetLastError = true)]
    private static extern bool EnumDisplaySettingsW(string? deviceName, int modeNum, ref DEVMODE devMode);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "ChangeDisplaySettingsExW", SetLastError = true)]
    private static extern int ChangeDisplaySettingsExW(string? deviceName, ref DEVMODE devMode, IntPtr hwnd, uint flags, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "EnumDisplayDevicesW", SetLastError = true)]
    private static extern bool EnumDisplayDevicesW(string? device, uint devNum, ref DISPLAY_DEVICE displayDevice, uint flags);

    private static bool TryGetCurrent(out DEVMODE mode)
    {
        mode = new DEVMODE { dmSize = (ushort)Marshal.SizeOf<DEVMODE>() };
        return EnumDisplaySettingsW(null, EnumCurrentSettings, ref mode);
    }

    private static void ReadDeviceNames(out string adapter, out string monitor, out string deviceName)
    {
        adapter = "NVIDIA display adapter";
        monitor = "Internal display";
        deviceName = "";

        try
        {
            var dd = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
            if (EnumDisplayDevicesW(null, 0, ref dd, 0))
            {
                if (!string.IsNullOrWhiteSpace(dd.DeviceString)) adapter = dd.DeviceString.Trim();
                deviceName = dd.DeviceName ?? "";
                var mon = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
                if (EnumDisplayDevicesW(dd.DeviceName, 0, ref mon, 0) && !string.IsNullOrWhiteSpace(mon.DeviceString))
                    monitor = mon.DeviceString.Trim();
            }
        }
        catch { /* keep defaults */ }
    }

    public static DisplayState GetState()
    {
        TryGetCurrent(out var current);
        ReadDeviceNames(out string adapter, out string monitor, out string deviceName);

        var modes = new List<DisplayMode>();
        var seen = new HashSet<(int, int, int)>();
        var dm = new DEVMODE { dmSize = (ushort)Marshal.SizeOf<DEVMODE>() };
        for (int i = 0; i < 4096; i++)
        {
            if (!EnumDisplaySettingsW(null, i, ref dm)) break;
            if (dm.dmBitsPerPel != 32 || dm.dmPelsWidth < 640 || dm.dmPelsHeight < 480 || dm.dmDisplayFrequency < 30) continue;
            var key = ((int)dm.dmPelsWidth, (int)dm.dmPelsHeight, (int)dm.dmDisplayFrequency);
            if (seen.Add(key))
                modes.Add(new DisplayMode(key.Item1, key.Item2, key.Item3));
        }

        modes.Sort((a, b) =>
        {
            int c = (b.Width * b.Height).CompareTo(a.Width * a.Height);
            if (c != 0) return c;
            c = b.RefreshRate.CompareTo(a.RefreshRate);
            return c != 0 ? c : a.Width.CompareTo(b.Width);
        });

        int curW = (int)current.dmPelsWidth, curH = (int)current.dmPelsHeight, curHz = (int)current.dmDisplayFrequency, curBpp = (int)current.dmBitsPerPel;
        if (modes.Count == 0 && curW > 0)
        {
            modes.Add(new DisplayMode(curW, curH, curHz));
        }
        if (curW > 0 && !modes.Any(m => m.Width == curW && m.Height == curH && m.RefreshRate == curHz))
            modes.Insert(0, new DisplayMode(curW, curH, curHz));

        return new DisplayState
        {
            Width = curW,
            Height = curH,
            RefreshRate = curHz,
            BitsPerPixel = curBpp,
            AdapterName = adapter,
            MonitorName = monitor,
            DeviceName = deviceName,
            Modes = modes,
        };
    }

    public static DisplayChangeResult Apply(int width, int height, int refreshRate)
    {
        if (!TryGetCurrent(out var dm))
            return new DisplayChangeResult(false, Loc.T("Unable to read the current display mode"));

        dm.dmPelsWidth = (uint)width;
        dm.dmPelsHeight = (uint)height;
        dm.dmDisplayFrequency = (uint)refreshRate;
        dm.dmBitsPerPel = 32;
        dm.dmFields = DmPelsWidth | DmPelsHeight | DmDisplayFrequency | DmBitsPerPel;

        int test = ChangeDisplaySettingsExW(null, ref dm, IntPtr.Zero, CdsTest, IntPtr.Zero);
        if (test != 0) return new DisplayChangeResult(false, Describe(test));

        int result = ChangeDisplaySettingsExW(null, ref dm, IntPtr.Zero, CdsUpdateregistry, IntPtr.Zero);
        if (result != 0) return new DisplayChangeResult(false, Describe(result));

        return new DisplayChangeResult(true, Loc.F("Switched to {0} × {1} @ {2} Hz", width, height, refreshRate));
    }

    private static string Describe(int code) => code switch
    {
        0 => Loc.T("Success"),
        1 => Loc.T("A restart is required"),
        -1 => Loc.T("Display mode change failed: the driver rejected this mode"),
        -2 => Loc.T("The GPU does not support this display mode"),
        -3 => Loc.T("Unable to write display settings"),
        -4 => Loc.T("Invalid display flags"),
        -5 => Loc.T("Invalid display parameters"),
        -6 => Loc.T("Unable to update display settings in the registry"),
        -7 => Loc.T("Display mode validation failed"),
        _ => Loc.F("Display mode change failed (code {0})", code),
    };
}
