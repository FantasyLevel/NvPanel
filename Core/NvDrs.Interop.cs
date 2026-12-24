using System.Runtime.InteropServices;
using System.Text;

namespace NvPanel.Core;

public static partial class NvDrs
{
    private const string Dll = "nvapi64.dll";
    [DllImport(Dll, EntryPoint = "nvapi_QueryInterface", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr QueryInterface(uint id);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int F_CreateSession(out IntPtr s);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int F_LoadSettings(IntPtr s);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int F_SaveSettings(IntPtr s);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int F_DestroySession(IntPtr s);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int F_GetGlobal(IntPtr s, out IntPtr p);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int F_GetNumProfiles(IntPtr s, out uint c);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int F_EnumProfiles(IntPtr s, uint idx, out IntPtr p);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int F_GetProfileInfo(IntPtr s, IntPtr p, IntPtr info);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int F_CreateProfile(IntPtr s, IntPtr info, out IntPtr p);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int F_DeleteProfile(IntPtr s, IntPtr p);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int F_GetSetting(IntPtr s, IntPtr p, uint id, IntPtr setting);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int F_SetSetting(IntPtr s, IntPtr p, IntPtr setting);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int F_DeleteSetting(IntPtr s, IntPtr p, uint id);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int F_CreateApplication(IntPtr s, IntPtr p, IntPtr app);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int F_EnumApplications(IntPtr s, IntPtr p, uint idx, ref uint count, IntPtr apps);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int F_FindProfile(IntPtr s, IntPtr name, out IntPtr p);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int F_EnumAvailableSettingIds(IntPtr ids, ref uint count);

    private static F_CreateSession? _createSession;
    private static F_LoadSettings? _load;
    private static F_SaveSettings? _save;
    private static F_DestroySession? _destroy;
    private static F_GetGlobal? _getGlobal;
    private static F_GetNumProfiles? _getNum;
    private static F_EnumProfiles? _enumProfiles;
    private static F_GetProfileInfo? _getInfo;
    private static F_CreateProfile? _createProfile;
    private static F_DeleteProfile? _deleteProfile;
    private static F_GetSetting? _getSetting;
    private static F_SetSetting? _setSetting;
    private static F_DeleteSetting? _deleteSetting;
    private static F_CreateApplication? _createApp;
    private static F_EnumApplications? _enumApps;
    private static F_FindProfile? _findProfile;
    private static F_EnumAvailableSettingIds? _enumAvailableIds;
    private static string? _initError;

    private static readonly object Sync = new();

    static NvDrs()
    {
        var missing = new List<string>();
        _createSession = TryD<F_CreateSession>(0x0694D52E, "CreateSession", missing);
        _load = TryD<F_LoadSettings>(0x375DBD6B, "LoadSettings", missing);
        _save = TryD<F_SaveSettings>(0xFCBC7E14, "SaveSettings", missing);
        _destroy = TryD<F_DestroySession>(0xDAD9CFF8, "DestroySession", missing);
        _getGlobal = TryD<F_GetGlobal>(0x617BFF9F, "GetBaseProfile", missing);
        _getNum = TryD<F_GetNumProfiles>(0x1DAE4FBC, "GetNumProfiles", missing);
        _enumProfiles = TryD<F_EnumProfiles>(0xBC371EE0, "EnumProfiles", missing);
        _getInfo = TryD<F_GetProfileInfo>(0x61CD6FD6, "GetProfileInfo", missing);
        _createProfile = TryD<F_CreateProfile>(0xCC176068, "CreateProfile", missing);
        _deleteProfile = TryD<F_DeleteProfile>(0x17093206, "DeleteProfile", missing);
        _getSetting = TryD<F_GetSetting>(0x73BF8338, "GetSetting", missing);
        _setSetting = TryD<F_SetSetting>(0x577DD202, "SetSetting", missing);
        _deleteSetting = TryD<F_DeleteSetting>(0xE4A26362, "DeleteSetting", missing);
        _createApp = TryD<F_CreateApplication>(0x4347A9DE, "CreateApplication", missing);
        _enumApps = TryD<F_EnumApplications>(0x7FA2173A, "EnumApplications", missing);
        _findProfile = TryD<F_FindProfile>(0x7E4A9A0B, "FindProfile", missing);
        _enumAvailableIds = TryD<F_EnumAvailableSettingIds>(0xF020614A, "EnumAvailableSettingIds", missing);
        _initError = missing.Count == 0 ? null : Loc.T("Current driver is missing DRS interfaces:") + " " + string.Join(", ", missing);
        if (_initError != null) Logger.Error(_initError);
    }

    private static T? TryD<T>(uint id, string name, List<string> missing) where T : Delegate
    {
        try
        {
            IntPtr ptr = QueryInterface(id);
            if (ptr == IntPtr.Zero)
            {
                missing.Add(name);
                return null;
            }
            return Marshal.GetDelegateForFunctionPointer<T>(ptr);
        }
        catch
        {
            missing.Add(name);
            return null;
        }
    }

    /// <summary>Throws a readable NvApiException instead of crashing with TypeInitializationException when the driver lacks DRS.</summary>
    private static void EnsureAvailable()
    {
        if (_initError != null) throw new NvApiException(_initError, -2);
    }

    [StructLayout(LayoutKind.Sequential, Pack = 8, CharSet = CharSet.Unicode)]
    private struct DRSProfileV1
    {
        public uint Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 2048)] public string Name;
        public uint GpuSupport, IsPredefined, NumApps, NumSettings;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 8, CharSet = CharSet.Unicode)]
    private struct DRSSettingV1
    {
        public uint Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 2048)] public string Name;
        public uint Id, Type, Location, IsCurrentPredefined, IsPredefinedValid;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 4100)] public byte[] Predefined;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 4100)] public byte[] Current;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 8, CharSet = CharSet.Unicode)]
    private struct DRSApplicationV1
    {
        public uint Version, IsPredefined;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 2048)] public string AppName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 2048)] public string FriendlyName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 2048)] public string LauncherName;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct UniStr
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 2048)] public string Value;
    }

    private static readonly uint ProfileVer = (uint)(Marshal.SizeOf<DRSProfileV1>() | (1 << 16));
    private static readonly uint SettingVer = (uint)(Marshal.SizeOf<DRSSettingV1>() | (1 << 16));
    private static readonly uint AppVer = (uint)(Marshal.SizeOf<DRSApplicationV1>() | (1 << 16));

    private sealed class Session : IDisposable
    {
        public IntPtr Handle;
        private Session(IntPtr handle) { Handle = handle; }
        public static Session Open()
        {
            EnsureAvailable();
            int st = _createSession!(out IntPtr s);
            if (st != 0) throw new NvApiException("Unable to open an NVIDIA driver settings session", st);
            st = _load!(s);
            if (st != 0) { _destroy!(s); throw new NvApiException("Unable to read NVIDIA driver settings", st); }
            return new Session(s);
        }
        public void Dispose() { if (Handle != IntPtr.Zero) { _destroy!(Handle); Handle = IntPtr.Zero; } }
    }

    private static IntPtr FindProfile(IntPtr session, string? profileName)
    {
        if (profileName == null)
        {
            int st = _getGlobal!(session, out IntPtr g);
            if (st != 0 || g == IntPtr.Zero) throw new NvApiException("Unable to get the global settings profile", st);
            return g;
        }
        IntPtr ptr = Marshal.AllocHGlobal(Marshal.SizeOf<UniStr>());
        try
        {
            Marshal.StructureToPtr(new UniStr { Value = profileName }, ptr, false);
            int st = _findProfile!(session, ptr, out IntPtr p);
            if (st != 0 || p == IntPtr.Zero) throw new NvApiException(Loc.F("Program profile “{0}” not found", profileName), st);
            return p;
        }
        finally { Marshal.FreeHGlobal(ptr); }
    }

    private static DRSProfileV1 GetInfo(IntPtr session, IntPtr profile)
    {
        var info = new DRSProfileV1 { Version = ProfileVer, Name = "", GpuSupport = 0, IsPredefined = 0, NumApps = 0, NumSettings = 0 };
        IntPtr ptr = Marshal.AllocHGlobal(Marshal.SizeOf<DRSProfileV1>());
        try
        {
            Marshal.StructureToPtr(info, ptr, false);
            int st = _getInfo!(session, profile, ptr);
            if (st != 0) throw new NvApiException("Unable to read profile information", st);
            return Marshal.PtrToStructure<DRSProfileV1>(ptr);
        }
        finally { Marshal.FreeHGlobal(ptr); }
    }

    private static (uint? Value, uint Location) GetDword(IntPtr session, IntPtr profile, uint id)
    {
        var s = new DRSSettingV1 { Version = SettingVer, Name = "", Predefined = new byte[4100], Current = new byte[4100] };
        IntPtr ptr = Marshal.AllocHGlobal(Marshal.SizeOf<DRSSettingV1>());
        try
        {
            Marshal.StructureToPtr(s, ptr, false);
            int st = _getSetting!(session, profile, id, ptr);
            if (st == -160) return (null, 3);
            if (st != 0) throw new NvApiException(Loc.F("Failed to read 3D setting 0x{0:X8}", id), st);
            s = Marshal.PtrToStructure<DRSSettingV1>(ptr);
            return (BitConverter.ToUInt32(s.Current, 0), s.Location);
        }
        finally { Marshal.FreeHGlobal(ptr); }
    }

    private static void DeleteSetting(IntPtr session, IntPtr profile, uint id)
    {
        int st = _deleteSetting!(session, profile, id);
        if (st != 0 && st != -160) throw new NvApiException(Loc.F("Failed to delete 3D setting 0x{0:X8}", id), st);
    }

    private static void SetDword(IntPtr session, IntPtr profile, uint id, uint? value)
    {
        if (!value.HasValue) { DeleteSetting(session, profile, id); return; }

        var s = new DRSSettingV1
        {
            Version = SettingVer, Name = "", Id = id, Type = 0, Location = 0, IsCurrentPredefined = 0, IsPredefinedValid = 0,
            Predefined = new byte[4100], Current = new byte[4100],
        };
        Array.Copy(BitConverter.GetBytes(value.Value), s.Current, 4);
        IntPtr ptr = Marshal.AllocHGlobal(Marshal.SizeOf<DRSSettingV1>());
        try
        {
            Marshal.StructureToPtr(s, ptr, false);
            int st = _setSetting!(session, profile, ptr);
            if (st != 0) throw new NvApiException(Loc.F("Failed to write 3D setting 0x{0:X8}", id), st);
        }
        finally { Marshal.FreeHGlobal(ptr); }
    }

    private static void Save(IntPtr session)
    {
        int st = _save!(session);
        if (st != 0) throw new NvApiException("Failed to save NVIDIA driver settings", st);
    }
}
