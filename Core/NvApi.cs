using System.Runtime.InteropServices;
using System.Text;

namespace NvPanel.Core;

public sealed partial class NvApi : IDisposable
{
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
