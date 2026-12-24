using System.Runtime.InteropServices;
using System.Text;

namespace NvPanel.Core;

public sealed class NvApiException : Exception
{
    public int Status { get; }
    public NvApiException(string message, int status) : base($"{Loc.T(message)} (NVAPI {Loc.T("status")} {status})") { Status = status; }
}

public sealed record GpuInfo(
    string Name,
    uint DriverVersionNumber,
    string DriverVersion,
    string DriverBranch,
    string VbiosVersion,
    uint DeviceId,
    uint SubsystemId,
    uint RevisionId,
    uint ExternalDeviceId)
{
    /// <summary>Some drivers already return a name starting with "NVIDIA", older ones do not.</summary>
    public string DisplayName => Name.StartsWith("NVIDIA", StringComparison.OrdinalIgnoreCase) ? Name.Trim() : "NVIDIA " + Name.Trim();
}

public sealed record FanInfo(uint CoolerId, uint Rpm, int MinLevel, int MaxLevel, int Level);

public sealed class GpuTelemetry
{
    public int TemperatureC { get; set; }
    public int TemperatureMin { get; set; }
    public int TemperatureMax { get; set; } = 100;
    public bool HasTemperature { get; set; }

    public int MemoryUsedMB { get; set; }
    public int MemoryTotalMB { get; set; }
    public int SharedMemoryMB { get; set; }
    public bool HasMemory { get; set; }

    public double GpuUtilization { get; set; }
    public double MemoryUtilization { get; set; }
    public double VideoUtilization { get; set; }
    public double BusUtilization { get; set; }
    public bool HasUtilization { get; set; }

    public int CoreClockMHz { get; set; }
    public int MemoryClockMHz { get; set; }
    public int ProcessorClockMHz { get; set; }
    public int VideoClockMHz { get; set; }
    public bool HasClocks { get; set; }
    public bool HasVideoClock { get; set; }

    public bool HasFan { get; set; }
    public uint FanRpm { get; set; }
    public List<FanInfo> Fans { get; set; } = new();
    public int FanCount { get; set; }
    public int FanLevel { get; set; }
    public int FanMinLevel { get; set; }
    public int FanMaxLevel { get; set; } = 100;
    public bool CanControlFan { get; set; }
    public bool FanIsManual { get; set; }
    public string FanBackend { get; set; } = "";
}

public sealed class NvDisplayInfo
{
    public int Index { get; init; }
    public string Name { get; init; } = "";
    public bool DvcAvailable { get; set; }
    public int DvcCurrent { get; set; }
    public int DvcMin { get; set; }
    public int DvcMax { get; set; } = 100;
    public int DvcDefault { get; set; } = 50;
}

/// <summary>
/// Managed wrapper over the NVAPI entry points used by NV Panel.
/// All handles and delegates are kept alive for the lifetime of the instance.
/// </summary>
public sealed class NvApi : IDisposable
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

    private static readonly uint[] Ids =
    {
        0x0150E828, // Initialize
        0xD22BDD7E, // Unload
        0xE5AC921F, // EnumPhysicalGPUs
        0xCEEE8E9F, // GPU GetFullName
        0xA561FD7D, // GPU GetVbiosVersionString
        0x2DDFB66E, // GPU GetPCIIdentifiers
        0x2926AAAD, // SYS GetDriverAndBranchVersion
        0xE3640A56, // GPU GetThermalSettings
        0x60DED2ED, // GPU GetDynamicPstatesInfoEx
        0xDCB616C3, // GPU GetAllClockFrequencies
        0x07F9B368, // GPU GetMemoryInfo
        0x9ABDD40D, // EnumNvidiaDisplayHandle
        0x22A78B05, // GetAssociatedNvidiaDisplayName
        0x0E45002D, // GetDVCInfoEx
        0x4A82C2B1, // SetDVCLevelEx
        0x95B64341, // GetHUEInfo
        0x5F608315, // GPU GetTachReading
    };

    private readonly IntPtr[] _functions = new IntPtr[Ids.Length];
    private readonly F_Initialize _initialize;
    private readonly F_Unload _unload;
    private readonly F_EnumPhysicalGPUs _enumGpus;
    private readonly F_GetFullName _getFullName;
    private readonly F_GetVbios _getVbios;
    private readonly F_GetPciIds _getPciIds;
    private readonly F_GetDriverVersion _getDriverVersion;
    private readonly F_GetThermal _getThermal;
    private readonly F_GetPstates _getPstates;
    private readonly F_GetClocks _getClocks;
    private readonly F_GetMemoryInfo _getMemoryInfo;
    private readonly F_EnumDisplay _enumDisplay;
    private readonly F_GetDisplayName _getDisplayName;
    private readonly F_GetDvc _getDvc;
    private readonly F_SetDvc _setDvc;
    private readonly F_GetHue _getHue;
    private readonly F_GetTach _getTach;
    private readonly F_FanGetStatus? _fanGetStatus;
    private readonly F_FanGetControl? _fanGetControl;
    private readonly F_FanSetControl? _fanSetControl;
    private readonly F_RestoreCoolerSettings? _restoreCoolerSettings;

    private IntPtr _gpu;
    private bool _initialized;
    private readonly List<NvDisplayInfo> _displays = new();

    public GpuInfo Info { get; }
    public IReadOnlyList<NvDisplayInfo> Displays => _displays;
    public NvDisplayInfo? PrimaryDisplay => _displays.Count > 0 ? _displays[0] : null;

    public NvApi()
    {
        if (!Environment.Is64BitProcess) throw new PlatformNotSupportedException("NV Panel requires a 64-bit process.");

        for (int i = 0; i < Ids.Length; i++)
        {
            _functions[i] = QueryInterface(Ids[i]);
            if (_functions[i] == IntPtr.Zero)
                throw new NvApiException(Loc.F("Interface 0x{0:X8} not found in nvapi64.dll", Ids[i]), -2);
        }

        _initialize = Get<F_Initialize>(0);
        _unload = Get<F_Unload>(1);
        _enumGpus = Get<F_EnumPhysicalGPUs>(2);
        _getFullName = Get<F_GetFullName>(3);
        _getVbios = Get<F_GetVbios>(4);
        _getPciIds = Get<F_GetPciIds>(5);
        _getDriverVersion = Get<F_GetDriverVersion>(6);
        _getThermal = Get<F_GetThermal>(7);
        _getPstates = Get<F_GetPstates>(8);
        _getClocks = Get<F_GetClocks>(9);
        _getMemoryInfo = Get<F_GetMemoryInfo>(10);
        _enumDisplay = Get<F_EnumDisplay>(11);
        _getDisplayName = Get<F_GetDisplayName>(12);
        _getDvc = Get<F_GetDvc>(13);
        _setDvc = Get<F_SetDvc>(14);
        _getHue = Get<F_GetHue>(15);
        _getTach = Get<F_GetTach>(16);

        // Optional interfaces: not every GPU / driver exposes fan control.
        _fanGetStatus = TryGet<F_FanGetStatus>(0x35AED5E8);
        _fanGetControl = TryGet<F_FanGetControl>(0x814B209F);
        _fanSetControl = TryGet<F_FanSetControl>(0xA58971A5);
        _restoreCoolerSettings = TryGet<F_RestoreCoolerSettings>(0x8F6ED0FB);

        int status = _initialize();
        if (status != 0) throw new NvApiException("NVAPI initialization failed: no usable NVIDIA GPU or driver found", status);
        _initialized = true;

        try
        {
            var handles = new IntPtr[MaxPhysicalGpus];
            status = _enumGpus(handles, out uint count);
            if (status != 0 || count == 0) throw new NvApiException("No NVIDIA physical GPU found", status);
            _gpu = handles[0];

            var name = new StringBuilder(128);
            status = _getFullName(_gpu, name);
            string fullName = status == 0 ? name.ToString().Trim() : "NVIDIA GPU";

            var vbios = new StringBuilder(128);
            status = _getVbios(_gpu, vbios);
            string vbiosText = status == 0 ? vbios.ToString().Trim() : "—";

            uint dev = 0, sub = 0, rev = 0, ext = 0;
            status = _getPciIds(_gpu, out dev, out sub, out rev, out ext);

            uint drvNum = 0;
            var branchBytes = new byte[64];
            status = _getDriverVersion(out drvNum, branchBytes);
            string branch = DecodeAnsi(branchBytes);
            string driver = drvNum > 0 ? (drvNum / 100).ToString() + "." + (drvNum % 100).ToString("00") : "—";

            Info = new GpuInfo(fullName, drvNum, driver, branch, vbiosText, dev, sub, rev, ext);

            EnumerateDisplays();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private T Get<T>(int index) where T : Delegate =>
        Marshal.GetDelegateForFunctionPointer<T>(_functions[index]);

    private static T? TryGet<T>(uint id) where T : Delegate
    {
        IntPtr ptr = QueryInterface(id);
        return ptr == IntPtr.Zero ? null : Marshal.GetDelegateForFunctionPointer<T>(ptr);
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

    private void EnumerateDisplays()
    {
        _displays.Clear();
        for (uint i = 0; i < MaxDisplays; i++)
        {
            int status = _enumDisplay(i, out IntPtr handle);
            if (status != 0) break;

            var name = new StringBuilder(64);
            _getDisplayName(handle, name);
            string displayName = name.ToString().Trim();
            if (string.IsNullOrEmpty(displayName)) displayName = $"DISPLAY{i + 1}";

            var info = new NvDisplayInfo { Index = (int)i, Name = displayName };
            var dvc = new DvcInfo { Version = Ver<DvcInfo>(1) };
            IntPtr ptr = Alloc(dvc);
            try
            {
                if (_getDvc(handle, 0, ptr) == 0)
                {
                    dvc = Marshal.PtrToStructure<DvcInfo>(ptr);
                    info.DvcAvailable = true;
                    info.DvcCurrent = dvc.Current;
                    info.DvcMin = dvc.Min;
                    info.DvcMax = dvc.Max > 0 ? dvc.Max : 100;
                    info.DvcDefault = dvc.Default;
                }
            }
            finally { Marshal.FreeHGlobal(ptr); }
            _displays.Add(info);
        }
    }

    public GpuTelemetry ReadTelemetry()
    {
        var t = new GpuTelemetry();
        if (!_initialized) return t;

        // Temperature
        for (int ver = 2; ver >= 1; ver--)
        {
            var ts = new ThermalSettings
            {
                Version = Ver<ThermalSettings>(ver),
                Count = 0,
                Sensors = new ThermalSensor[3],
            };
            IntPtr ptr = Alloc(ts);
            try
            {
                if (_getThermal(_gpu, 0, ptr) == 0)
                {
                    ts = Marshal.PtrToStructure<ThermalSettings>(ptr);
                    int idx = 0;
                    for (int i = 0; i < ts.Count && i < ts.Sensors.Length; i++)
                    {
                        if (ts.Sensors[i].Target == 1) { idx = i; break; }
                    }
                    var s = ts.Sensors[idx];
                    t.TemperatureC = s.Current;
                    t.TemperatureMin = s.Min > 0 && s.Min < s.Current ? s.Min : 30;
                    t.TemperatureMax = s.Max > s.Current && s.Max <= 150 ? s.Max : 100;
                    t.HasTemperature = t.TemperatureC > 0 && t.TemperatureC < 150;
                    break;
                }
            }
            finally { Marshal.FreeHGlobal(ptr); }
        }

        // Memory
        var mi = new MemInfo { Version = Ver<MemInfo>(1) };
        IntPtr mptr = Alloc(mi);
        try
        {
            if (_getMemoryInfo(_gpu, mptr) == 0)
            {
                mi = Marshal.PtrToStructure<MemInfo>(mptr);
                t.MemoryTotalMB = (int)(mi.DedicatedKb / 1024);
                t.MemoryUsedMB = (int)((mi.DedicatedKb > mi.AvailableKb ? mi.DedicatedKb - mi.AvailableKb : 0) / 1024);
                t.SharedMemoryMB = (int)(mi.SharedKb / 1024);
                t.HasMemory = t.MemoryTotalMB > 0;
            }
        }
        finally { Marshal.FreeHGlobal(mptr); }

        // Utilization
        var ps = new PstatesInfo
        {
            Version = Ver<PstatesInfo>(1),
            Flags = 0,
            Domains = new UtilizationDomain[8],
        };
        IntPtr pptr = Alloc(ps);
        try
        {
            if (_getPstates(_gpu, pptr) == 0)
            {
                ps = Marshal.PtrToStructure<PstatesInfo>(pptr);
                if (ps.Domains[0].Present != 0)
                {
                    t.GpuUtilization = ps.Domains[0].Percent;
                    t.MemoryUtilization = ps.Domains[1].Present != 0 ? ps.Domains[1].Percent : 0;
                    t.VideoUtilization = ps.Domains[2].Present != 0 ? ps.Domains[2].Percent : 0;
                    t.BusUtilization = ps.Domains[3].Present != 0 ? ps.Domains[3].Percent : 0;
                    t.HasUtilization = true;
                }
            }
        }
        finally { Marshal.FreeHGlobal(pptr); }

        // Clocks (v2 first, fall back to v1)
        for (int ver = 2; ver >= 1; ver--)
        {
            var cf = new ClockFreqs
            {
                Version = Ver<ClockFreqs>(ver),
                ClockType = 0,
                Clocks = new ClockDomain[32],
            };
            IntPtr cptr = Alloc(cf);
            try
            {
                if (_getClocks(_gpu, cptr) == 0)
                {
                    cf = Marshal.PtrToStructure<ClockFreqs>(cptr);
                    t.CoreClockMHz = (int)(cf.Clocks[0].Khz / 1000);
                    t.MemoryClockMHz = (int)(cf.Clocks[4].Khz / 1000);
                    t.ProcessorClockMHz = (int)(cf.Clocks[7].Khz / 1000);
                    t.VideoClockMHz = (int)(cf.Clocks[8].Khz / 1000);
                    t.HasClocks = cf.Clocks[0].Present != 0;
                    t.HasVideoClock = cf.Clocks[8].Present != 0;
                    break;
                }
            }
            finally { Marshal.FreeHGlobal(cptr); }
        }

        ReadFans(t);
        return t;
    }

    private void ReadFans(GpuTelemetry t)
    {
        // Modern interface (Turing / RTX and newer drivers): per-fan RPM, level and manual/auto mode.
        if (_fanGetStatus != null)
        {
            IntPtr ptr = IntPtr.Zero;
            try
            {
                var status = NewFanStatus();
                ptr = Alloc(status);
                if (_fanGetStatus(_gpu, ptr) == 0)
                {
                    status = Marshal.PtrToStructure<FanCoolersStatus>(ptr);
                    int count = Math.Min((int)status.Count, 32);
                    t.Fans.Clear();
                    for (int i = 0; i < count; i++)
                    {
                        var it = status.Items[i];
                        t.Fans.Add(new FanInfo(it.CoolerId, it.Rpm, (int)it.MinLevel, (int)it.MaxLevel, (int)it.Level));
                    }
                    if (count > 0)
                    {
                        t.HasFan = true;
                        t.FanCount = count;
                        t.FanBackend = "NVIDIA FanCoolers";
                        t.FanRpm = t.Fans[0].Rpm;
                        t.FanLevel = t.Fans[0].Level;
                        t.FanMinLevel = t.Fans.Max(f => f.MinLevel);
                        t.FanMaxLevel = 100;
                        t.CanControlFan = _fanGetControl != null && _fanSetControl != null;

                        if (t.CanControlFan)
                        {
                            IntPtr cptr = IntPtr.Zero;
                            try
                            {
                                cptr = Alloc(NewFanControl());
                                if (_fanGetControl!(_gpu, cptr) == 0)
                                {
                                    var control = Marshal.PtrToStructure<FanCoolersControl>(cptr);
                                    int cc = Math.Min((int)control.Count, 32);
                                    if (cc == 0) t.CanControlFan = false;
                                    for (int i = 0; i < cc; i++)
                                    {
                                        if (control.Items[i].ControlMode == 1) { t.FanIsManual = true; break; }
                                    }
                                }
                                else
                                {
                                    t.CanControlFan = false;
                                }
                            }
                            finally { if (cptr != IntPtr.Zero) Marshal.FreeHGlobal(cptr); }
                        }
                    }
                }
            }
            catch { /* optional interface failed; fall back below */ }
            finally { if (ptr != IntPtr.Zero) Marshal.FreeHGlobal(ptr); }
        }

        // Legacy single tachometer (also works on many older cards).
        if (!t.HasFan)
        {
            try
            {
                if (_getTach(_gpu, out uint rpm) == 0)
                {
                    t.FanRpm = rpm;
                    t.HasFan = true;
                    t.FanBackend = "Tachometer";
                }
            }
            catch { /* leave HasFan false */ }
        }
    }

    /// <summary>Sets every controllable fan to a fixed duty cycle (percent).</summary>
    public bool SetFanManual(int level, out int status, out string message)
    {
        status = -8;
        message = "";
        if (!_initialized) { message = Loc.T("NVAPI not initialized"); return false; }
        if (_fanGetControl == null || _fanSetControl == null)
        {
            status = -104;
            message = Loc.T("The current driver does not expose the NVAPI fan control interface");
            return false;
        }

        // Hard safety floor: even non-UI callers cannot stop a fan (30% minimum, same as the UI sliders).
        level = Math.Clamp(level, 30, 100);
        IntPtr ptr = IntPtr.Zero;
        IntPtr outPtr = IntPtr.Zero;
        try
        {
            ptr = Alloc(NewFanControl());
            status = _fanGetControl(_gpu, ptr);
            if (status != 0) { message = Loc.F("Failed to read fan control state: {0}", FanStatusText(status)); return false; }

            var control = Marshal.PtrToStructure<FanCoolersControl>(ptr);
            int count = Math.Min((int)control.Count, 32);
            if (count <= 0) { status = -104; message = Loc.T("No controllable fans detected"); return false; }
            for (int i = 0; i < count; i++)
            {
                control.Items[i].Level = (uint)level;
                control.Items[i].ControlMode = 1; // manual
            }

            outPtr = Alloc(control);
            status = _fanSetControl(_gpu, outPtr);
            if (status != 0) { message = Loc.F("Failed to set fan speed: {0}", FanStatusText(status)); return false; }
            message = Loc.F("Set {0} fan(s) to manual {1}%", count, level);
            return true;
        }
        catch (Exception ex)
        {
            status = -1;
            message = Loc.F("Failed to set fan speed: {0}", ex.Message);
            return false;
        }
        finally
        {
            if (outPtr != IntPtr.Zero) Marshal.FreeHGlobal(outPtr);
            if (ptr != IntPtr.Zero) Marshal.FreeHGlobal(ptr);
        }
    }

    /// <summary>Returns fans to automatic (firmware / driver) control.</summary>
    public bool RestoreAutoFan(out int status, out string message)
    {
        status = -8;
        message = "";
        if (!_initialized) { message = Loc.T("NVAPI not initialized"); return false; }

        if (_fanGetControl != null && _fanSetControl != null)
        {
            IntPtr ptr = IntPtr.Zero;
            IntPtr outPtr = IntPtr.Zero;
            try
            {
                ptr = Alloc(NewFanControl());
                status = _fanGetControl(_gpu, ptr);
                if (status == 0)
                {
                    var control = Marshal.PtrToStructure<FanCoolersControl>(ptr);
                    int count = Math.Min((int)control.Count, 32);
                    for (int i = 0; i < count; i++) control.Items[i].ControlMode = 0; // auto
                    outPtr = Alloc(control);
                    status = _fanSetControl(_gpu, outPtr);
                    if (status == 0)
                    {
                        message = Loc.T("Automatic fan control restored");
                        return true;
                    }
                }
            }
            catch { /* fall through to legacy restore */ }
            finally
            {
                if (outPtr != IntPtr.Zero) Marshal.FreeHGlobal(outPtr);
                if (ptr != IntPtr.Zero) Marshal.FreeHGlobal(ptr);
            }
        }

        if (_restoreCoolerSettings != null)
        {
            try
            {
                status = _restoreCoolerSettings(_gpu, IntPtr.Zero, 0);
                if (status == 0)
                {
                    message = Loc.T("Driver default fan control restored");
                    return true;
                }
            }
            catch { status = -1; }
        }

        message = Loc.F("Failed to restore automatic fan control: {0}", FanStatusText(status));
        return false;
    }

    private static string FanStatusText(int status) => status switch
    {
        -5 => Loc.T("Invalid parameter"),
        -8 => Loc.T("Invalid GPU handle"),
        -104 => Loc.T("Not supported by this GPU or driver"),
        -137 => Loc.T("Access denied (try running as administrator)"),
        -3 => Loc.T("Not implemented by the driver"),
        -1 => Loc.T("Unknown driver error"),
        _ => Loc.F("NVAPI status {0}", status),
    };

    /// <summary>Sets the NVIDIA Digital Vibrance level (0-100) for the primary NVIDIA display.</summary>
    public bool SetDigitalVibrance(int level, out int status)
    {
        status = -8;
        if (!_initialized || _displays.Count == 0) return false;
        if (!_displays[0].DvcAvailable) { status = -104; return false; }

        // Use the raw handle again rather than storing it in the public info record.
        status = _enumDisplay(0, out IntPtr handle);
        if (status != 0) return false;

        var display = _displays[0];
        var dvc = new DvcInfo
        {
            Version = Ver<DvcInfo>(1),
            Current = level,
            Min = display.DvcMin,
            Max = display.DvcMax,
            Default = display.DvcDefault,
        };
        IntPtr ptr = Alloc(dvc);
        try
        {
            status = _setDvc(handle, 0, ptr);
            if (status != 0) return false;
            if (_getDvc(handle, 0, ptr) == 0)
            {
                dvc = Marshal.PtrToStructure<DvcInfo>(ptr);
                _displays[0].DvcCurrent = dvc.Current;
            }
            return true;
        }
        finally { Marshal.FreeHGlobal(ptr); }
    }

    public void Dispose()
    {
        if (_initialized)
        {
            try { _unload(); } catch { /* ignore */ }
            _initialized = false;
        }
        GC.KeepAlive(_functions);
    }
}
