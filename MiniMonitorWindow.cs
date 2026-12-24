using System.Runtime.InteropServices;
using NvPanel.Core;

namespace NvPanel;

/// <summary>
/// NVIDIA-App-style performance overlay: a native layered Win32 popup (transparent via colour key) that draws
/// floating text with a subtle shadow in the top-left corner of the work area. Normal mode shows temperature,
/// GPU usage, VRAM and core/memory clocks. When Advanced Controls are enabled it adds engine utilization,
/// processor / video-engine clocks, fan RPM and a power placeholder. Dragging works like a title bar;
/// transparent pixels are click-through; hide it from the tray menu or Panel Settings.
/// </summary>
public sealed class MiniMonitorWindow
{
    private const int OverlayWidth = 430;
    private const int NormalHeight = 88;
    private const int AdvancedHeight = 138;

    private static readonly uint KeyColor = Rgb(2, 3, 4);
    private static readonly uint ShadowColor = Rgb(0, 0, 0);
    private static readonly uint GreenColor = Rgb(155, 224, 42);
    private static readonly uint WhiteColor = Rgb(255, 255, 255);
    private static readonly uint SoftWhite = Rgb(232, 232, 232);
    private static readonly uint DimWhite = Rgb(200, 200, 200);

    private const int WS_POPUP = unchecked((int)0x80000000);
    private const int WS_EX_TOPMOST = 0x00000008;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_LAYERED = 0x00080000;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const uint LWA_COLORKEY = 0x00000001;
    private const int SW_SHOWNOACTIVATE = 4;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOZORDER = 0x0004;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint DT_LEFT_SINGLE = 0x0000 | 0x0020 | 0x0800; // DT_LEFT | DT_SINGLELINE | DT_NOPREFIX
    private const uint ANTIALIASED_QUALITY = 4;

    private const uint WM_PAINT = 0x000F;
    private const uint WM_ERASEBKGND = 0x0014;
    private const uint WM_NCHITTEST = 0x0084;
    private const uint WM_MOUSEACTIVATE = 0x0021;
    private const uint WM_DESTROY = 0x0002;
    private const int HTCAPTION = 2;
    private const int MA_NOACTIVATE = 3;

    private readonly WndProcDelegate _wndProc;
    private readonly string _className;
    private readonly IntPtr _hwnd;
    private bool _advanced;
    private bool _paused;
    private GpuTelemetry? _telemetry;
    private bool _disposed;

    private readonly IntPtr _fontTemp;
    private readonly IntPtr _fontStats;
    private readonly IntPtr _fontClocks;
    private readonly IntPtr _fontSmall;
    private readonly IntPtr _fontTitle;
    private readonly IntPtr _bgBrush;

    public MiniMonitorWindow()
    {
        _wndProc = WndProc;
        _className = "NvPanelOverlay_" + Guid.NewGuid().ToString("N");
        IntPtr hInstance = GetModuleHandleW(null);
        var wc = new WNDCLASSEXW
        {
            cbSize = (uint)Marshal.SizeOf<WNDCLASSEXW>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
            hInstance = hInstance,
            hbrBackground = IntPtr.Zero,
            lpszClassName = _className,
        };
        RegisterClassExW(ref wc);

        RECT wa = new() { Left = 0, Top = 0, Right = 1280, Bottom = 720 };
        SystemParametersInfoW(0x0030 /* SPI_GETWORKAREA */, 0, ref wa, 0);
        int x = wa.Left + 22;
        int y = wa.Top + 22;

        _hwnd = CreateWindowExW(
            WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_TOPMOST | WS_EX_NOACTIVATE,
            _className, "NV Panel Overlay", WS_POPUP,
            x, y, OverlayWidth, NormalHeight, IntPtr.Zero, IntPtr.Zero, hInstance, IntPtr.Zero);
        if (_hwnd != IntPtr.Zero)
        {
            SetLayeredWindowAttributes(_hwnd, KeyColor, 0, LWA_COLORKEY);
            ShowWindow(_hwnd, SW_SHOWNOACTIVATE);
        }

        _fontTemp = CreateFontW(-27, 0, 0, 0, 700, 0, 0, 0, 1, 0, 0, ANTIALIASED_QUALITY, 0, "Segoe UI");
        _fontStats = CreateFontW(-16, 0, 0, 0, 600, 0, 0, 0, 1, 0, 0, ANTIALIASED_QUALITY, 0, "Segoe UI");
        _fontClocks = CreateFontW(-13, 0, 0, 0, 600, 0, 0, 0, 1, 0, 0, ANTIALIASED_QUALITY, 0, "Segoe UI");
        _fontSmall = CreateFontW(-12, 0, 0, 0, 600, 0, 0, 0, 1, 0, 0, ANTIALIASED_QUALITY, 0, "Segoe UI");
        _fontTitle = CreateFontW(-10, 0, 0, 0, 600, 0, 0, 0, 1, 0, 0, ANTIALIASED_QUALITY, 0, "Segoe UI");
        _bgBrush = CreateSolidBrush(KeyColor);
    }

    /// <summary>Shows the overlay without stealing focus (new window is created visible).</summary>
    public void Activate()
    {
        if (!_disposed && _hwnd != IntPtr.Zero) ShowWindow(_hwnd, SW_SHOWNOACTIVATE);
    }

    public void SetAdvancedEnabled(bool enabled)
    {
        if (_advanced == enabled || _disposed) return;
        _advanced = enabled;
        if (_hwnd != IntPtr.Zero)
        {
            SetWindowPos(_hwnd, IntPtr.Zero, 0, 0, OverlayWidth, enabled ? AdvancedHeight : NormalHeight, SWP_NOMOVE | SWP_NOZORDER | SWP_NOACTIVATE);
            InvalidateRect(_hwnd, IntPtr.Zero, false);
        }
    }

    public void UpdateTelemetry(GpuTelemetry? t, bool paused)
    {
        _telemetry = t;
        _paused = paused;
        if (!_disposed && _hwnd != IntPtr.Zero) InvalidateRect(_hwnd, IntPtr.Zero, false);
    }

    public void RefreshLanguage()
    {
        if (!_disposed && _hwnd != IntPtr.Zero) InvalidateRect(_hwnd, IntPtr.Zero, false);
    }

    public void RefreshTheme()
    {
        // Always the white / NVIDIA-green floating overlay style, independent of the app theme.
    }

    public void ForceClose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_hwnd != IntPtr.Zero) DestroyWindow(_hwnd);
        foreach (IntPtr obj in new[] { _fontTemp, _fontStats, _fontClocks, _fontSmall, _fontTitle, _bgBrush })
        {
            if (obj != IntPtr.Zero) DeleteObject(obj);
        }
        UnregisterClassW(_className, GetModuleHandleW(null));
        GC.KeepAlive(_wndProc);
    }

    private IntPtr WndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        switch (msg)
        {
            case WM_NCHITTEST:
                return (IntPtr)HTCAPTION; // drag anywhere on the floating text; colour-key pixels are click-through
            case WM_MOUSEACTIVATE:
                return (IntPtr)MA_NOACTIVATE;
            case WM_ERASEBKGND:
                return (IntPtr)1;
            case WM_PAINT:
                Paint(hwnd);
                return IntPtr.Zero;
            case WM_DESTROY:
                return IntPtr.Zero; // never PostQuitMessage: the WinUI main message loop owns the thread
        }
        return DefWindowProcW(hwnd, msg, wParam, lParam);
    }

    private void Paint(IntPtr hwnd)
    {
        IntPtr hdc = BeginPaint(hwnd, out PAINTSTRUCT ps);
        if (hdc == IntPtr.Zero) return;
        try
        {
            var full = new RECT { Left = 0, Top = 0, Right = OverlayWidth + 64, Bottom = 220 };
            FillRect(hdc, ref full, _bgBrush);
            SetBkMode(hdc, 1); // TRANSPARENT

            var t = _telemetry;
            bool paused = _paused || t == null;

            // Title
            DrawText(hdc, "NV PANEL", 10, 3, DimWhite, _fontTitle);

            string temp = paused ? "—" : (t!.HasTemperature ? $"{t.TemperatureC}°C" : "—");
            string stats = paused
                ? Loc.T("Paused")
                : $"GPU {(t!.HasUtilization ? $"{t.GpuUtilization:0}%" : "—")}   VRAM {(t.HasMemory ? $"{t.MemoryUsedMB} MB" : "—")}";
            string clocks = paused
                ? "CORE —   MEM —"
                : $"CORE {(t!.HasClocks ? $"{t.CoreClockMHz} MHz" : "—")}   MEM {(t.HasClocks ? $"{t.MemoryClockMHz} MHz" : "—")}";

            int tempX = 10, tempY = 16;
            DrawText(hdc, temp, tempX, tempY, GreenColor, _fontTemp);
            int tempWidth = MeasureText(hdc, temp, _fontTemp);
            DrawText(hdc, stats, tempX + tempWidth + 12, tempY + 12, WhiteColor, _fontStats);
            DrawText(hdc, clocks, 10, 52, SoftWhite, _fontClocks);

            if (_advanced)
            {
                string engines = paused
                    ? "3D —   FB —   VID —   BUS —"
                    : (t!.HasUtilization
                        ? $"3D {t.GpuUtilization:0}%   FB {t.MemoryUtilization:0}%   VID {t.VideoUtilization:0}%   BUS {t.BusUtilization:0}%"
                        : "3D —   FB —   VID —   BUS —");
                string advClocks = paused
                    ? "PROC —   VCLK —"
                    : $"PROC {(t!.HasClocks && t.ProcessorClockMHz > 0 ? $"{t.ProcessorClockMHz} MHz" : "—")}   VCLK {(t.HasVideoClock && t.VideoClockMHz > 0 ? $"{t.VideoClockMHz} MHz" : "—")}";
                string fanPower = paused
                    ? "FAN —   POWER —"
                    : $"FAN {(t!.HasFan && t.FanRpm > 0 ? $"{t.FanRpm} RPM" : "—")}   POWER —";
                DrawText(hdc, engines, 10, 73, SoftWhite, _fontSmall);
                DrawText(hdc, advClocks, 10, 92, SoftWhite, _fontSmall);
                DrawText(hdc, fanPower, 10, 111, SoftWhite, _fontSmall);
            }
        }
        finally
        {
            EndPaint(hwnd, ref ps);
        }
    }

    private static int MeasureText(IntPtr hdc, string text, IntPtr font)
    {
        IntPtr old = SelectObject(hdc, font);
        GetTextExtentPoint32W(hdc, text, text.Length, out SIZE size);
        SelectObject(hdc, old);
        return size.cx;
    }

    private static void DrawText(IntPtr hdc, string text, int x, int y, uint color, IntPtr font)
    {
        IntPtr oldFont = SelectObject(hdc, font);
        // Subtle dark shadow for readability on bright wallpapers
        var shadowRect = new RECT { Left = x + 1, Top = y + 1, Right = x + 1200, Bottom = y + 80 };
        SetTextColor(hdc, ShadowColor);
        DrawTextW(hdc, text, -1, ref shadowRect, DT_LEFT_SINGLE);
        var rect = new RECT { Left = x, Top = y, Right = x + 1200, Bottom = y + 80 };
        SetTextColor(hdc, color);
        DrawTextW(hdc, text, -1, ref rect, DT_LEFT_SINGLE);
        SelectObject(hdc, oldFont);
    }

    private static uint Rgb(byte r, byte g, byte b) => (uint)(r | (g << 8) | (b << 16));

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct SIZE { public int cx, cy; }

    [StructLayout(LayoutKind.Sequential)]
    private struct PAINTSTRUCT
    {
        public IntPtr hdc;
        public int fErase;
        public RECT rcPaint;
        public int fRestore;
        public int fIncUpdate;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public byte[] rgbReserved;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WNDCLASSEXW
    {
        public uint cbSize;
        public uint style;
        public IntPtr lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        [MarshalAs(UnmanagedType.LPWStr)] public string? lpszMenuName;
        [MarshalAs(UnmanagedType.LPWStr)] public string lpszClassName;
        public IntPtr hIconSm;
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandleW(string? lpModuleName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern ushort RegisterClassExW(ref WNDCLASSEXW lpWndClass);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool UnregisterClassW(string lpClassName, IntPtr hInstance);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowExW(int dwExStyle, string lpClassName, string lpWindowName, int dwStyle,
        int x, int y, int nWidth, int nHeight, IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr DefWindowProcW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    private static extern bool InvalidateRect(IntPtr hWnd, IntPtr lpRect, bool bErase);

    [DllImport("user32.dll")]
    private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);

    [DllImport("user32.dll")]
    private static extern bool SystemParametersInfoW(uint uiAction, uint uiParam, ref RECT pvParam, uint fWinIni);

    [DllImport("user32.dll")]
    private static extern IntPtr BeginPaint(IntPtr hWnd, out PAINTSTRUCT lpPaint);

    [DllImport("user32.dll")]
    private static extern bool EndPaint(IntPtr hWnd, ref PAINTSTRUCT lpPaint);

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateFontW(int cHeight, int cWidth, int cEscapement, int cOrientation, int cWeight,
        uint bItalic, uint bUnderline, uint bStrikeOut, uint iCharSet, uint iOutPrecision, uint iClipPrecision,
        uint iQuality, uint iPitchAndFamily, string pszFaceName);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateSolidBrush(uint crColor);

    [DllImport("user32.dll")]
    private static extern int FillRect(IntPtr hDC, ref RECT lprc, IntPtr hbr);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr hdc, IntPtr h);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr hObject);

    [DllImport("gdi32.dll")]
    private static extern int SetBkMode(IntPtr hdc, int mode);

    [DllImport("gdi32.dll")]
    private static extern uint SetTextColor(IntPtr hdc, uint color);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int DrawTextW(IntPtr hdc, string lpchText, int cchText, ref RECT lprc, uint format);

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetTextExtentPoint32W(IntPtr hdc, string lpString, int c, out SIZE psizl);
}
