using System.Runtime.InteropServices;
using System.Text;

namespace NvPanel.Core;

public sealed partial class NvApi
{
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
}
