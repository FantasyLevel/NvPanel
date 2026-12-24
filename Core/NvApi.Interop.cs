using System.Runtime.InteropServices;
using System.Text;

namespace NvPanel.Core;

public sealed partial class NvApi
{
    private const string NvApiDll = "nvapi64.dll";
    private const int MaxPhysicalGpus = 64;
    private const int MaxDisplays = 16;

    [DllImport(NvApiDll, EntryPoint = "nvapi_QueryInterface", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr QueryInterface(uint id);

    // ---- delegates ----
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int F_Initialize();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int F_Unload();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int F_EnumPhysicalGPUs([Out] IntPtr[] handles, out uint count);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Ansi)] private delegate int F_GetFullName(IntPtr gpu, StringBuilder name);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Ansi)] private delegate int F_GetVbios(IntPtr gpu, StringBuilder name);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int F_GetPciIds(IntPtr gpu, out uint dev, out uint sub, out uint rev, out uint ext);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int F_GetDriverVersion(out uint version, [Out] byte[] branch);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int F_GetThermal(IntPtr gpu, uint sensor, IntPtr settings);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int F_GetPstates(IntPtr gpu, IntPtr info);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int F_GetClocks(IntPtr gpu, IntPtr info);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int F_GetMemoryInfo(IntPtr gpu, IntPtr info);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int F_EnumDisplay(uint index, out IntPtr display);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Ansi)] private delegate int F_GetDisplayName(IntPtr display, StringBuilder name);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int F_GetDvc(IntPtr display, uint outputId, IntPtr info);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int F_SetDvc(IntPtr display, uint outputId, IntPtr info);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int F_GetHue(IntPtr display, uint outputId, IntPtr info);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int F_GetTach(IntPtr gpu, out uint rpm);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int F_FanGetStatus(IntPtr gpu, IntPtr status);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int F_FanGetControl(IntPtr gpu, IntPtr control);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int F_FanSetControl(IntPtr gpu, IntPtr control);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int F_RestoreCoolerSettings(IntPtr gpu, IntPtr indexes, uint count);

    // ---- native structure layouts (mirrors nvapi.h; verified against driver 389.08) ----
    [StructLayout(LayoutKind.Sequential, Pack = 8)]
    private struct ThermalSensor { public uint Controller; public int Min; public int Max; public int Current; public uint Target; }

    [StructLayout(LayoutKind.Sequential, Pack = 8)]
    private struct ThermalSettings
    {
        public uint Version;
        public uint Count;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 3)] public ThermalSensor[] Sensors;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 8)]
    private struct UtilizationDomain { public uint Present; public uint Percent; }

    [StructLayout(LayoutKind.Sequential, Pack = 8)]
    private struct PstatesInfo
    {
        public uint Version;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)] public UtilizationDomain[] Domains;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 8)]
    private struct ClockDomain { public uint Present; public uint Khz; }

    [StructLayout(LayoutKind.Sequential, Pack = 8)]
    private struct ClockFreqs
    {
        public uint Version;
        public uint ClockType;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public ClockDomain[] Clocks;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 8)]
    private struct MemInfo
    {
        public uint Version;
        public uint DedicatedKb;
        public uint AvailableKb;
        public uint SystemKb;
        public uint SharedKb;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 8)]
    private struct DvcInfo
    {
        public uint Version;
        public int Current;
        public int Min;
        public int Max;
        public int Default;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 8)]
    private struct HueInfo { public uint Version; public int Current; public int Default; }

    // NVAPI_GPU_ClientFanCoolersGetStatus / GetControl / SetControl (version 1; sizes 1704 / 1452 bytes)
    [StructLayout(LayoutKind.Sequential, Pack = 8)]
    private struct FanStatusItem
    {
        public uint CoolerId, Rpm, MinLevel, MaxLevel, Level;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)] public uint[] Reserved;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 8)]
    private struct FanCoolersStatus
    {
        public uint Version, Count;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)] public uint[] Reserved;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public FanStatusItem[] Items;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 8)]
    private struct FanControlItem
    {
        public uint CoolerId, Level, ControlMode;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)] public uint[] Reserved;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 8)]
    private struct FanCoolersControl
    {
        public uint Version, Reserved, Count;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)] public uint[] Reserved2;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public FanControlItem[] Items;
    }

    private static FanCoolersStatus NewFanStatus()
    {
        var s = new FanCoolersStatus
        {
            Version = Ver<FanCoolersStatus>(1), Count = 0, Reserved = new uint[8], Items = new FanStatusItem[32],
        };
        for (int i = 0; i < s.Items.Length; i++) s.Items[i] = new FanStatusItem { Reserved = new uint[8] };
        return s;
    }

    private static FanCoolersControl NewFanControl()
    {
        var c = new FanCoolersControl
        {
            Version = Ver<FanCoolersControl>(1), Reserved = 0, Count = 0, Reserved2 = new uint[8], Items = new FanControlItem[32],
        };
        for (int i = 0; i < c.Items.Length; i++) c.Items[i] = new FanControlItem { Reserved = new uint[8] };
        return c;
    }
    private static string DecodeAnsi(byte[] bytes)
    {
        int len = Array.IndexOf(bytes, (byte)0);
        if (len < 0) len = bytes.Length;
        return Encoding.ASCII.GetString(bytes, 0, len).Trim();
    }

    private static IntPtr Alloc<T>(T value) where T : struct
    {
        IntPtr ptr = Marshal.AllocHGlobal(Marshal.SizeOf<T>());
        Marshal.StructureToPtr(value, ptr, false);
        return ptr;
    }

    private static uint Ver<T>(int version) where T : struct =>
        (uint)(Marshal.SizeOf<T>() | (version << 16));
}
