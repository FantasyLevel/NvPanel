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
    public string Subtitle => IsPredefined ? Loc.T("NVIDIA 预设配置") + " · " + DisplayApps : Loc.T("自定义配置") + " · " + DisplayApps;
    public string SearchText => (Name + " " + string.Join(" ", Apps)).ToLowerInvariant();
}

public static class DrsCatalog
{
    private static DrsOption O(string label, uint value) => new(label, value);
    private static Dictionary<uint, DrsOption> Map(params DrsOption[] options) => options.ToDictionary(o => o.Value);

    public static readonly IReadOnlyList<DrsSettingDef> All = Build();

    private static List<DrsSettingDef> Build()
    {
        const string perf = "性能与延迟";
        const string aa = "抗锯齿";
        const string tex = "纹理过滤";
        const string ao = "环境光遮蔽";

        var list = new List<DrsSettingDef>
        {
            new()
            {
                Key = "vsync", Group = perf, Name = "垂直同步", Id = 0x00A879CF, DefaultValue = 0x60925292,
                Description = "同步游戏帧率与显示器刷新率，消除画面撕裂。关闭可获得更低延迟，但可能出现撕裂。",
                Options = Map(
                    O("使用 3D 应用程序设置", 0x60925292), O("开", 0x47814940), O("关", 0x08416747),
                    O("Fast Sync", 0x18888888), O("1/2 刷新率", 0x32610244), O("1/3 刷新率", 0x71271021), O("1/4 刷新率", 0x13245256)),
            },
            new()
            {
                Key = "prerender", Group = perf, Name = "最大预渲染帧数", Id = 0x007BA09E, DefaultValue = 0,
                Description = "CPU 预先渲染并排队等待 GPU 的帧数。较低的值能减少输入延迟，较高的值让帧生成更平滑。",
                Options = Map(O("使用 3D 应用程序设置", 0), O("1", 1), O("2", 2), O("3", 3), O("4", 4)),
            },
            new()
            {
                Key = "power", Group = perf, Name = "电源管理模式", Id = 0x1057EB71, DefaultValue = 0,
                Description = "决定显卡在运行 3D 程序时如何平衡性能与功耗。最高性能优先可减少降频，但会增加发热与耗电。",
                Options = Map(O("自适应", 0), O("最高性能优先", 1), O("最佳功耗", 5)),
            },
            new()
            {
                Key = "refresh", Group = perf, Name = "首选刷新率", Id = 0x0064B541, DefaultValue = 0,
                Description = "在支持高刷新率的显示器上，选择 3D 应用程序可用的最高刷新率。",
                Options = Map(O("使用 3D 应用程序设置", 0), O("最高可用", 1)),
            },
            new()
            {
                Key = "triple", Group = perf, Name = "三重缓冲", Id = 0x20FDD1F9, DefaultValue = 0,
                Description = "为 OpenGL 程序启用三重缓冲，可改善垂直同步开启时的帧率波动。",
                Options = Map(O("关", 0), O("开", 1)),
            },
            new()
            {
                Key = "thread", Group = perf, Name = "线程优化", Id = 0x20C1221E, DefaultValue = 0,
                Description = "自动管理多核 CPU 上的驱动程序工作线程。大多数情况下保持“自动”即可。",
                Options = Map(O("自动", 0), O("开", 1), O("关", 2)),
            },
            new()
            {
                Key = "shader_cache", Group = perf, Name = "着色器缓存", Id = 0x00198FFF, DefaultValue = 1,
                Description = "缓存已编译的着色器，减少游戏再次加载或遇到新场景时的卡顿。",
                Options = Map(O("开", 1), O("关", 0)),
            },

            new()
            {
                Key = "aa_mode", Group = aa, Name = "抗锯齿 - 模式", Id = 0x107EFC5B, DefaultValue = 0,
                Description = "选择由应用程序还是驱动程序控制多重采样抗锯齿 (MSAA)。",
                Options = Map(O("应用程序控制", 0), O("覆盖任何应用程序设置", 1), O("增强应用程序设置", 2)),
            },
            new()
            {
                Key = "aa_setting", Group = aa, Name = "抗锯齿 - 设置", Id = 0x10D773D2, DefaultValue = 0,
                Description = "设置 MSAA / CSAA 采样级别。只有把上方“抗锯齿 - 模式”设为“覆盖”或“增强”后才会生效。",
                Options = Map(
                    O("应用程序控制 / 关闭", 0), O("2x", 0x0E), O("2xQ", 0x0F), O("4x", 0x10),
                    O("8x (CSAA)", 0x26), O("16x (CSAA)", 0x27), O("8xQ", 0x25), O("16xQ", 0x28), O("32x (CSAA)", 0x1D)),
            },
            new()
            {
                Key = "fxaa", Group = aa, Name = "FXAA", Id = 0x1074C972, DefaultValue = 0,
                Description = "驱动程序级快速近似抗锯齿，以很小的性能开销平滑几何边缘。",
                Options = Map(O("关", 0), O("开", 1)),
            },
            new()
            {
                Key = "transparency", Group = aa, Name = "抗锯齿 - 透明度", Id = 0x10D48A85, DefaultValue = 0,
                Description = "控制透明纹理边缘（如草地、栅栏）的抗锯齿方式。超采样效果更好，但更消耗性能。",
                Options = Map(
                    O("关闭 / 多重采样", 0), O("超采样", 0x23), O("2x 超采样", 0x14), O("4x 超采样", 0x24), O("8x 超采样", 0x34),
                    O("2x 稀疏网格超采样", 0x18), O("4x 稀疏网格超采样", 0x28), O("8x 稀疏网格超采样", 0x38)),
            },

            new()
            {
                Key = "aniso", Group = tex, Name = "各向异性过滤", Id = 0x10D2BB16, DefaultValue = 0,
                CompanionId = 0x101E61A9,
                Description = "提高倾斜视角下纹理的清晰度。级别越高，远处地面和墙面越清晰，性能开销也越大。",
                Options = Map(O("应用程序控制", 0), O("关", 1), O("2x", 2), O("4x", 3), O("8x", 4), O("16x", 5)),
                PrimaryValue = v => v == 0 ? 0u : 1u,
                CompanionValue = v => v switch { 1 => 0u, 2 => 2u, 3 => 4u, 4 => 8u, 5 => 16u, _ => 0u },
                ReadValue = (primary, level) => primary == 0 ? 0u : level == 2 ? 2u : level == 4 ? 3u : level == 8 ? 4u : level == 16 ? 5u : 1u,
            },
            new()
            {
                Key = "tex_quality", Group = tex, Name = "纹理过滤 - 质量", Id = 0x00CE2691, DefaultValue = 0,
                Description = "在纹理过滤质量与性能之间取舍。“高质量”启用三线性过滤与各向异性采样优化。",
                Options = Map(O("高质量", 0xFFFFFFF6), O("质量", 0), O("性能", 0x0A), O("高性能", 0x14)),
            },
            new()
            {
                Key = "trilinear_opt", Group = tex, Name = "纹理过滤 - 三线性优化", Id = 0x002ECAF2, DefaultValue = 0,
                Description = "启用后可以提升纹理过滤性能，但可能轻微降低画面质量。",
                Options = Map(O("关", 0), O("开", 1)),
            },
            new()
            {
                Key = "neg_lod", Group = tex, Name = "纹理过滤 - 负 LOD 偏移", Id = 0x0019BB68, DefaultValue = 0,
                Description = "允许负 LOD 偏移让纹理更锐利，但可能增加闪烁和锯齿。“锁定”更保守。",
                Options = Map(O("允许", 0), O("锁定", 1)),
            },

            new()
            {
                Key = "ao", Group = ao, Name = "环境光遮蔽", Id = 0x00667329, DefaultValue = 0,
                CompanionId = 0x00664339,
                Description = "在物体接触处和角落添加柔和阴影，增强画面立体感。会明显增加显卡负担。",
                Options = Map(O("关", 0), O("低", 1), O("中", 2), O("高", 3)),
                PrimaryValue = v => v,
                CompanionValue = v => v == 0 ? null : 1u,
            },
        };
        return list;
    }

    public static readonly IReadOnlyList<string> Groups = new[] { "性能与延迟", "抗锯齿", "纹理过滤", "环境光遮蔽" };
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
        _initError = missing.Count == 0 ? null : "当前驱动缺少 DRS 接口：" + string.Join(", ", missing);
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
            if (st != 0) throw new NvApiException("无法打开 NVIDIA 驱动设置会话", st);
            st = _load!(s);
            if (st != 0) { _destroy!(s); throw new NvApiException("无法读取 NVIDIA 驱动设置", st); }
            return new Session(s);
        }
        public void Dispose() { if (Handle != IntPtr.Zero) { _destroy!(Handle); Handle = IntPtr.Zero; } }
    }

    private static IntPtr FindProfile(IntPtr session, string? profileName)
    {
        if (profileName == null)
        {
            int st = _getGlobal!(session, out IntPtr g);
            if (st != 0 || g == IntPtr.Zero) throw new NvApiException("无法获取全局设置配置", st);
            return g;
        }
        IntPtr ptr = Marshal.AllocHGlobal(Marshal.SizeOf<UniStr>());
        try
        {
            Marshal.StructureToPtr(new UniStr { Value = profileName }, ptr, false);
            int st = _findProfile!(session, ptr, out IntPtr p);
            if (st != 0 || p == IntPtr.Zero) throw new NvApiException(Loc.F("找不到程序配置“{0}”", profileName), st);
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
            if (st != 0) throw new NvApiException("无法读取配置信息", st);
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
            if (st != 0) throw new NvApiException(Loc.F("读取 3D 设置 0x{0:X8} 失败", id), st);
            s = Marshal.PtrToStructure<DRSSettingV1>(ptr);
            return (BitConverter.ToUInt32(s.Current, 0), s.Location);
        }
        finally { Marshal.FreeHGlobal(ptr); }
    }

    private static void DeleteSetting(IntPtr session, IntPtr profile, uint id)
    {
        int st = _deleteSetting!(session, profile, id);
        if (st != 0 && st != -160) throw new NvApiException(Loc.F("清除 3D 设置 0x{0:X8} 失败", id), st);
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
            if (st != 0) throw new NvApiException(Loc.F("写入 3D 设置 0x{0:X8} 失败", id), st);
        }
        finally { Marshal.FreeHGlobal(ptr); }
    }

    private static void Save(IntPtr session)
    {
        int st = _save!(session);
        if (st != 0) throw new NvApiException("保存 NVIDIA 驱动设置失败", st);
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
                    if (st != 0) throw new NvApiException("无法读取驱动支持的 3D 设置列表", st);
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
                if (st != 0) throw new NvApiException("无法枚举 NVIDIA 程序配置", st);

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
                if (string.IsNullOrWhiteSpace(baseName)) baseName = "新程序";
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
                    if (st != 0 || created == IntPtr.Zero) throw new NvApiException("创建程序配置失败", st);

                    var app = new DRSApplicationV1
                    {
                        Version = AppVer, IsPredefined = 0, AppName = exePath,
                        FriendlyName = Path.GetFileNameWithoutExtension(exePath), LauncherName = "",
                    };
                    appPtr = Marshal.AllocHGlobal(Marshal.SizeOf<DRSApplicationV1>());
                    Marshal.StructureToPtr(app, appPtr, false);
                    st = _createApp!(s.Handle, created, appPtr);
                    if (st != 0) throw new NvApiException("无法将程序添加到配置", st);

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
                if (info.IsPredefined != 0) throw new NvApiException("NVIDIA 预设配置不能删除", -158);
                int st = _deleteProfile!(s.Handle, p);
                if (st != 0) throw new NvApiException("删除程序配置失败", st);
                Save(s.Handle);
            }
        });
    }
}
