using System.Runtime.InteropServices;
using System.Text;

namespace NvPanel.Core;

public static partial class NvDrs
{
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
