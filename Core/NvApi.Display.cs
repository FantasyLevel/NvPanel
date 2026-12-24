using System.Runtime.InteropServices;
using System.Text;

namespace NvPanel.Core;

public sealed partial class NvApi
{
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
}
