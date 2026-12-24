using System.Runtime.InteropServices;
using System.Text;

namespace NvPanel.Core;

public sealed partial class NvApi
{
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
}
