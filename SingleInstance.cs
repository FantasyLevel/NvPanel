using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace NvPanel;

/// <summary>Named-mutex single-instance guard; a second launch restores the existing window (best effort) and exits.</summary>
internal static class SingleInstance
{
    private const string MutexName = @"Local\NvPanelSingleInstance";
    private static Mutex? _mutex;
    private static bool _owned;

    public static bool TryAcquire()
    {
        long deadline = Environment.TickCount64 + 2500;
        while (true)
        {
            try
            {
                _mutex = new Mutex(true, MutexName, out _owned);
            }
            catch
            {
                _owned = true; // if the mutex cannot be created, allow the app to start rather than blocking it
                return true;
            }
            if (_owned) return true;
            _mutex.Dispose();
            _mutex = null;
            // A restarted instance (elevation / de-elevation / update) may overlap briefly with the old process exiting.
            if (Environment.TickCount64 >= deadline) break;
            Thread.Sleep(150);
        }
        RestoreExistingWindow();
        return false;
    }

    private static void RestoreExistingWindow()
    {
        try
        {
            var pids = new HashSet<uint>();
            foreach (var proc in Process.GetProcessesByName("NvPanel"))
            {
                if (proc.Id != Environment.ProcessId) pids.Add((uint)proc.Id);
            }
            if (pids.Count == 0) return;
            IntPtr found = IntPtr.Zero;
            EnumWindows((hwnd, _) =>
            {
                GetWindowThreadProcessId(hwnd, out uint pid);
                if (!pids.Contains(pid)) return true;
                var sb = new StringBuilder(128);
                GetClassNameW(hwnd, sb, sb.Capacity);
                if (sb.ToString().StartsWith("NvPanelTray_", StringComparison.Ordinal)) return true;
                var title = new StringBuilder(256);
                GetWindowTextW(hwnd, title, title.Capacity);
                if (title.Length == 0) return true;
                found = hwnd;
                return false;
            }, IntPtr.Zero);
            if (found != IntPtr.Zero)
            {
                ShowWindow(found, SW_RESTORE);
                ShowWindow(found, SW_SHOW);
                SetForegroundWindow(found);
            }
        }
        catch { /* best effort */ }
    }

    private const int SW_SHOW = 5;
    private const int SW_RESTORE = 9;
    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassNameW(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowTextW(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);
}
