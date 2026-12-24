using System.Runtime.InteropServices;
using System.Text;

namespace NvPanel.Core;

public sealed record DrsOption(string Label, uint Value);

public sealed class DrsSettingDef
{
    public required string Key { get; init; }
    public required string Group { get; init; }
    public required string Name { get; init; }
    public required string Description { get; init; }
    public required uint Id { get; init; }
    public uint DefaultValue { get; init; }
    public Dictionary<uint, DrsOption> Options { get; init; } = new();
    public uint? CompanionId { get; init; }
    public Func<uint, uint>? PrimaryValue { get; init; }
    public Func<uint, uint?>? CompanionValue { get; init; }
    public Func<uint, uint, uint>? ReadValue { get; init; }
}

public sealed record DrsReadValue(uint Value, bool IsLocal);

public sealed class DrsProfileInfo
{
    public string Name { get; init; } = "";
    public bool IsPredefined { get; init; }
    public int AppCount { get; init; }
    public int SettingCount { get; init; }
    public List<string> Apps { get; init; } = new();
    public string DisplayApps => Apps.Count == 0 ? "—" : string.Join("  ·  ", Apps.Take(2).Select(Path.GetFileName)) + (Apps.Count > 2 ? $"  +{Apps.Count - 2}" : "");
    public string Subtitle => IsPredefined ? Loc.T("NVIDIA preset profile") + " · " + DisplayApps : Loc.T("Custom profile") + " · " + DisplayApps;
    public string SearchText => (Name + " " + string.Join(" ", Apps)).ToLowerInvariant();
}

public static class DrsCatalog
{
    private static DrsOption O(string label, uint value) => new(label, value);
    private static Dictionary<uint, DrsOption> Map(params DrsOption[] options) => options.ToDictionary(o => o.Value);

    public static readonly IReadOnlyList<DrsSettingDef> All = Build();

    private static List<DrsSettingDef> Build()
    {
        const string perf = "Performance & Latency";
        const string aa = "Anti-aliasing";
        const string tex = "Texture Filtering";
        const string ao = "Ambient occlusion";

        var list = new List<DrsSettingDef>
        {
            new()
            {
                Key = "vsync", Group = perf, Name = "Vertical sync", Id = 0x00A879CF, DefaultValue = 0x60925292,
                Description = "Synchronizes frame rate with the display refresh rate to prevent tearing. Off lowers latency but may tear.",
                Options = Map(
                    O("Use the 3D application setting", 0x60925292), O("On", 0x47814940), O("Off", 0x08416747),
                    O("Fast Sync", 0x18888888), O("1/2 refresh rate", 0x32610244), O("1/3 refresh rate", 0x71271021), O("1/4 refresh rate", 0x13245256)),
            },
            new()
            {
                Key = "prerender", Group = perf, Name = "Maximum pre-rendered frames", Id = 0x007BA09E, DefaultValue = 0,
                Description = "Number of frames the CPU may queue ahead of the GPU. Lower values reduce input latency; higher values can smooth frame pacing.",
                Options = Map(O("Use the 3D application setting", 0), O("1", 1), O("2", 2), O("3", 3), O("4", 4)),
            },
            new()
            {
                Key = "power", Group = perf, Name = "Power management mode", Id = 0x1057EB71, DefaultValue = 0,
                Description = "Controls how the GPU balances performance and power in 3D apps. Prefer maximum performance reduces downclocking but increases heat and power draw.",
                Options = Map(O("Adaptive", 0), O("Prefer maximum performance", 1), O("Optimal power", 5)),
            },
            new()
            {
                Key = "refresh", Group = perf, Name = "Preferred refresh rate", Id = 0x0064B541, DefaultValue = 0,
                Description = "On high-refresh displays, makes the highest available refresh rate available to 3D applications.",
                Options = Map(O("Use the 3D application setting", 0), O("Highest available", 1)),
            },
            new()
            {
                Key = "triple", Group = perf, Name = "Triple buffering", Id = 0x20FDD1F9, DefaultValue = 0,
                Description = "Enables triple buffering for OpenGL apps, smoothing frame pacing when V-Sync is on.",
                Options = Map(O("Off", 0), O("On", 1)),
            },
            new()
            {
                Key = "thread", Group = perf, Name = "Threaded optimization", Id = 0x20C1221E, DefaultValue = 0,
                Description = "Lets the driver manage worker threads on multi-core CPUs. Auto is recommended for most cases.",
                Options = Map(O("Auto", 0), O("On", 1), O("Off", 2)),
            },
            new()
            {
                Key = "shader_cache", Group = perf, Name = "Shader cache", Id = 0x00198FFF, DefaultValue = 1,
                Description = "Caches compiled shaders to reduce stutter when games reload or encounter new scenes.",
                Options = Map(O("On", 1), O("Off", 0)),
            },

            new()
            {
                Key = "aa_mode", Group = aa, Name = "Anti-aliasing - Mode", Id = 0x107EFC5B, DefaultValue = 0,
                Description = "Choose whether the application or the driver controls multisample anti-aliasing (MSAA).",
                Options = Map(O("Application-controlled", 0), O("Override any application setting", 1), O("Enhance the application setting", 2)),
            },
            new()
            {
                Key = "aa_setting", Group = aa, Name = "Anti-aliasing - Setting", Id = 0x10D773D2, DefaultValue = 0,
                Description = "Sets the MSAA / CSAA sample level. Only effective when Anti-aliasing - Mode is set to Override or Enhance.",
                Options = Map(
                    O("Application-controlled / Off", 0), O("2x", 0x0E), O("2xQ", 0x0F), O("4x", 0x10),
                    O("8x (CSAA)", 0x26), O("16x (CSAA)", 0x27), O("8xQ", 0x25), O("16xQ", 0x28), O("32x (CSAA)", 0x1D)),
            },
            new()
            {
                Key = "fxaa", Group = aa, Name = "FXAA", Id = 0x1074C972, DefaultValue = 0,
                Description = "Driver-level Fast Approximate Anti-Aliasing, smoothing geometric edges at very low performance cost.",
                Options = Map(O("Off", 0), O("On", 1)),
            },
            new()
            {
                Key = "transparency", Group = aa, Name = "Anti-aliasing - Transparency", Id = 0x10D48A85, DefaultValue = 0,
                Description = "Controls anti-aliasing for alpha-tested edges such as grass and fences. Supersampling looks better but costs more performance.",
                Options = Map(
                    O("Off / Multisample", 0), O("Supersampling", 0x23), O("2x Supersampling", 0x14), O("4x Supersampling", 0x24), O("8x Supersampling", 0x34),
                    O("2x Sparse Grid Supersampling", 0x18), O("4x Sparse Grid Supersampling", 0x28), O("8x Sparse Grid Supersampling", 0x38)),
            },

            new()
            {
                Key = "aniso", Group = tex, Name = "Anisotropic filtering", Id = 0x10D2BB16, DefaultValue = 0,
                CompanionId = 0x101E61A9,
                Description = "Improves texture clarity at oblique angles. Higher levels sharpen distant floors and walls at a higher performance cost.",
                Options = Map(O("Application-controlled", 0), O("Off", 1), O("2x", 2), O("4x", 3), O("8x", 4), O("16x", 5)),
                PrimaryValue = v => v == 0 ? 0u : 1u,
                CompanionValue = v => v switch { 1 => 0u, 2 => 2u, 3 => 4u, 4 => 8u, 5 => 16u, _ => 0u },
                ReadValue = (primary, level) => primary == 0 ? 0u : level == 2 ? 2u : level == 4 ? 3u : level == 8 ? 4u : level == 16 ? 5u : 1u,
            },
            new()
            {
                Key = "tex_quality", Group = tex, Name = "Texture filtering - Quality", Id = 0x00CE2691, DefaultValue = 0,
                Description = "Balances texture filtering quality and performance. High Quality enables trilinear and anisotropic sampling optimizations.",
                Options = Map(O("High quality", 0xFFFFFFF6), O("Quality", 0), O("Performance", 0x0A), O("High performance", 0x14)),
            },
            new()
            {
                Key = "trilinear_opt", Group = tex, Name = "Texture filtering - Trilinear optimization", Id = 0x002ECAF2, DefaultValue = 0,
                Description = "Improves texture filtering performance, with a possible slight reduction in image quality.",
                Options = Map(O("Off", 0), O("On", 1)),
            },
            new()
            {
                Key = "neg_lod", Group = tex, Name = "Texture filtering - Negative LOD bias", Id = 0x0019BB68, DefaultValue = 0,
                Description = "Allows negative LOD bias for sharper textures, which may increase shimmering and aliasing. Clamp is more conservative.",
                Options = Map(O("Allow", 0), O("Clamp", 1)),
            },

            new()
            {
                Key = "ao", Group = ao, Name = "Ambient occlusion", Id = 0x00667329, DefaultValue = 0,
                CompanionId = 0x00664339,
                Description = "Adds soft shadows where objects meet and in corners for more depth. Noticeably increases GPU load.",
                Options = Map(O("Off", 0), O("Low", 1), O("Medium", 2), O("High", 3)),
                PrimaryValue = v => v,
                CompanionValue = v => v == 0 ? null : 1u,
            },
        };
        return list;
    }

    public static readonly IReadOnlyList<string> Groups = new[] { "Performance & Latency", "Anti-aliasing", "Texture Filtering", "Ambient occlusion" };
}

/// <summary>Driver Settings (DRS) access: global 3D settings and per-application profiles.</summary>
public static class NvDrs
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

    // ---------- public async API ----------

    /// <summary>Returns the setting IDs that the installed NVIDIA driver actually supports.</summary>
    public static Task<HashSet<uint>> LoadAvailableSettingIdsAsync()
    {
        return Task.Run(() =>
        {
            EnsureAvailable();
            lock (Sync)
            {
                uint count = 65535;
                IntPtr buffer = Marshal.AllocHGlobal((int)count * 4);
                try
                {
                    int st = _enumAvailableIds!(buffer, ref count);
                    if (st != 0) throw new NvApiException("Unable to read the driver's supported 3D settings list", st);
                    var set = new HashSet<uint>();
                    for (uint i = 0; i < count; i++)
                        set.Add((uint)Marshal.ReadInt32(buffer, (int)i * 4));
                    return set;
                }
                finally { Marshal.FreeHGlobal(buffer); }
            }
        });
    }

    public static Task<Dictionary<string, DrsReadValue>> ReadSettingsAsync(string? profileName)
    {
        return Task.Run(() =>
        {
            lock (Sync)
            {
                using var s = Session.Open();
                IntPtr p = FindProfile(s.Handle, profileName);
                var result = new Dictionary<string, DrsReadValue>();
                foreach (var def in DrsCatalog.All)
                {
                    var (primaryVal, location) = GetDword(s.Handle, p, def.Id);
                    uint primary = primaryVal ?? def.DefaultValue;
                    bool isLocal = primaryVal.HasValue && location == 0;
                    uint companion = 0;
                    if (def.CompanionId.HasValue)
                        companion = GetDword(s.Handle, p, def.CompanionId.Value).Value ?? 0;
                    uint selected = def.ReadValue != null ? def.ReadValue(primary, companion) : primary;
                    result[def.Key] = new DrsReadValue(selected, isLocal);
                }
                return result;
            }
        });
    }

    public static Task WriteSettingAsync(string? profileName, DrsSettingDef def, uint value)
    {
        return Task.Run(() =>
        {
            lock (Sync)
            {
                using var s = Session.Open();
                IntPtr p = FindProfile(s.Handle, profileName);

                // Global profile: choosing the driver default removes the override.
                // Program profiles: always write the value explicitly so it overrides any global setting.
                bool deleteOverride = profileName == null && value == def.DefaultValue;
                if (deleteOverride)
                {
                    SetDword(s.Handle, p, def.Id, null);
                    if (def.CompanionId.HasValue) SetDword(s.Handle, p, def.CompanionId.Value, null);
                }
                else
                {
                    uint primary = def.PrimaryValue != null ? def.PrimaryValue(value) : value;
                    SetDword(s.Handle, p, def.Id, primary);
                    if (def.CompanionId.HasValue)
                    {
                        uint? companion = def.CompanionValue != null ? def.CompanionValue(value) : null;
                        SetDword(s.Handle, p, def.CompanionId.Value, companion);
                    }
                }
                Save(s.Handle);
            }
        });
    }

    public static Task ResetProfileAsync(string? profileName)
    {
        return Task.Run(() =>
        {
            lock (Sync)
            {
                using var s = Session.Open();
                IntPtr p = FindProfile(s.Handle, profileName);
                foreach (var def in DrsCatalog.All)
                {
                    DeleteSetting(s.Handle, p, def.Id);
                    if (def.CompanionId.HasValue) DeleteSetting(s.Handle, p, def.CompanionId.Value);
                }
                Save(s.Handle);
            }
        });
    }

    public static Task<List<DrsProfileInfo>> LoadProfilesAsync()
    {
        return Task.Run(() =>
        {
            lock (Sync)
            {
                using var s = Session.Open();
                int st = _getNum!(s.Handle, out uint count);
                if (st != 0) throw new NvApiException("Unable to enumerate NVIDIA program profiles", st);

                var list = new List<DrsProfileInfo>();
                for (uint i = 0; i < count; i++)
                {
                    if (_enumProfiles!(s.Handle, i, out IntPtr ph) != 0 || ph == IntPtr.Zero) continue;
                    DRSProfileV1 info;
                    try { info = GetInfo(s.Handle, ph); } catch { continue; }
                    if (info.IsPredefined != 0 && info.NumApps == 0) continue;
                    if (string.IsNullOrWhiteSpace(info.Name)) continue;

                    var apps = new List<string>();
                    if (info.NumApps > 0)
                    {
                        IntPtr appPtr = Marshal.AllocHGlobal(Marshal.SizeOf<DRSApplicationV1>());
                        try
                        {
                            for (uint a = 0; a < 64 && a < info.NumApps; a++)
                            {
                                uint cnt = 1;
                                var zero = new DRSApplicationV1 { Version = AppVer, AppName = "", FriendlyName = "", LauncherName = "" };
                                Marshal.StructureToPtr(zero, appPtr, false);
                                if (_enumApps!(s.Handle, ph, a, ref cnt, appPtr) != 0) break;
                                var app = Marshal.PtrToStructure<DRSApplicationV1>(appPtr);
                                if (!string.IsNullOrWhiteSpace(app.AppName)) apps.Add(app.AppName.Replace('/', '\\'));
                            }
                        }
                        finally { Marshal.FreeHGlobal(appPtr); }
                    }

                    list.Add(new DrsProfileInfo
                    {
                        Name = info.Name,
                        IsPredefined = info.IsPredefined != 0,
                        AppCount = (int)info.NumApps,
                        SettingCount = (int)info.NumSettings,
                        Apps = apps,
                    });
                }

                return list.OrderBy(p => p.IsPredefined ? 1 : 0).ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            }
        });
    }

    public static Task<string> CreateProfileForAppAsync(string exePath, string friendlyName)
    {
        return Task.Run(() =>
        {
            lock (Sync)
            {
                using var s = Session.Open();
                string baseName = string.IsNullOrWhiteSpace(friendlyName) ? Path.GetFileNameWithoutExtension(exePath) : friendlyName.Trim();
                if (string.IsNullOrWhiteSpace(baseName)) baseName = "New program";
                string name = baseName;
                for (int i = 2; i < 100 && FindProfileOrZero(s.Handle, name) != IntPtr.Zero; i++) name = $"{baseName} ({i})";

                IntPtr pi = Marshal.AllocHGlobal(Marshal.SizeOf<DRSProfileV1>());
                IntPtr created = IntPtr.Zero;
                IntPtr appPtr = IntPtr.Zero;
                try
                {
                    var np = new DRSProfileV1 { Version = ProfileVer, Name = name, GpuSupport = 7, IsPredefined = 0, NumApps = 0, NumSettings = 0 };
                    Marshal.StructureToPtr(np, pi, false);
                    int st = _createProfile!(s.Handle, pi, out created);
                    if (st != 0 || created == IntPtr.Zero) throw new NvApiException("Failed to create program profile", st);

                    var app = new DRSApplicationV1
                    {
                        Version = AppVer, IsPredefined = 0, AppName = exePath,
                        FriendlyName = Path.GetFileNameWithoutExtension(exePath), LauncherName = "",
                    };
                    appPtr = Marshal.AllocHGlobal(Marshal.SizeOf<DRSApplicationV1>());
                    Marshal.StructureToPtr(app, appPtr, false);
                    st = _createApp!(s.Handle, created, appPtr);
                    if (st != 0) throw new NvApiException("Unable to add the program to the profile", st);

                    Save(s.Handle);
                    return name;
                }
                catch
                {
                    if (created != IntPtr.Zero) { try { _deleteProfile!(s.Handle, created); Save(s.Handle); } catch { } }
                    throw;
                }
                finally
                {
                    if (appPtr != IntPtr.Zero) Marshal.FreeHGlobal(appPtr);
                    Marshal.FreeHGlobal(pi);
                }
            }
        });
    }

    private static IntPtr FindProfileOrZero(IntPtr session, string name)
    {
        IntPtr ptr = Marshal.AllocHGlobal(Marshal.SizeOf<UniStr>());
        try
        {
            Marshal.StructureToPtr(new UniStr { Value = name }, ptr, false);
            return _findProfile!(session, ptr, out IntPtr p) == 0 ? p : IntPtr.Zero;
        }
        finally { Marshal.FreeHGlobal(ptr); }
    }

    public static Task DeleteCustomProfileAsync(string name)
    {
        return Task.Run(() =>
        {
            lock (Sync)
            {
                using var s = Session.Open();
                IntPtr p = FindProfile(s.Handle, name);
                var info = GetInfo(s.Handle, p);
                if (info.IsPredefined != 0) throw new NvApiException("NVIDIA preset profiles cannot be deleted", -158);
                int st = _deleteProfile!(s.Handle, p);
                if (st != 0) throw new NvApiException("Failed to delete program profile", st);
                Save(s.Handle);
            }
        });
    }
}
