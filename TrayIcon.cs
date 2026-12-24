using System.Runtime.InteropServices;

namespace NvPanel;

/// <summary>Callbacks and state providers used to build the dynamic tray context menu.</summary>
internal sealed class TrayMenuActions
{
    public required Action Open { get; init; }
    public required Action OpenPanelSettings { get; init; }
    public required Action ToggleMiniMonitor { get; init; }
    public required Func<bool> MiniMonitorVisible { get; init; }
    public required Action<string> SetThemeMode { get; init; }
    public required Func<string> GetThemeMode { get; init; }
    public required Action TogglePauseMonitoring { get; init; }
    public required Func<bool> IsMonitoringPaused { get; init; }
    public required Action CheckForUpdates { get; init; }
    public required Action Exit { get; init; }
}

/// <summary>
/// Win32 notification-area icon with a right-click menu (Open / Panel Settings / Mini Monitor /
/// Theme / Pause monitoring / Check for updates / Exit), used while the main window is hidden to the tray.
/// </summary>
internal sealed class TrayIcon : IDisposable
{
    private const int WM_TRAYICON = 0x8000 + 0x101;
    private const uint WM_LBUTTONUP = 0x0202;
    private const uint WM_LBUTTONDBLCLK = 0x0203;
    private const uint WM_RBUTTONUP = 0x0205;
    private const uint WM_CONTEXTMENU = 0x007B;

    private const uint NIM_ADD = 0;
    private const uint NIM_MODIFY = 1;
    private const uint NIM_DELETE = 2;
    private const uint NIF_MESSAGE = 0x01;
    private const uint NIF_ICON = 0x02;
    private const uint NIF_TIP = 0x04;
    private const uint NIF_INFO = 0x10;
    private const uint NIIF_INFO = 0x01;

    private const uint MF_STRING = 0x0000;
    private const uint MF_SEPARATOR = 0x0800;
    private const uint MF_CHECKED = 0x0008;
    private const uint MF_POPUP = 0x0010;
    private const uint TPM_RETURNCMD = 0x0100;
    private const uint TPM_RIGHTBUTTON = 0x0002;
    private const uint TPM_BOTTOMALIGN = 0x0020;

    private const int ID_OPEN = 1;
    private const int ID_SETTINGS = 2;
    private const int ID_MINIBAR = 3;
    private const int ID_PAUSE = 4;
    private const int ID_CHECK_UPDATES = 5;
    private const int ID_EXIT = 6;
    private const int ID_THEME_AUTO = 101;
    private const int ID_THEME_LIGHT = 102;
    private const int ID_THEME_DARK = 103;

    private readonly TrayMenuActions _actions;
    private readonly string _className;
    private readonly WndProcDelegate _wndProc;
    private readonly IntPtr _hwnd;
    private readonly uint _taskbarCreatedMessage;
    private readonly uint _uID = 1;
    private IntPtr _smallIcon;
    private IntPtr _largeIcon;
    private string _tooltip;
    private bool _disposed;

    public TrayIcon(TrayMenuActions actions, string tooltip)
    {
        _actions = actions;
        _tooltip = tooltip;
        _className = "NvPanelTray_" + Guid.NewGuid().ToString("N");
        _wndProc = WndProc;
        _taskbarCreatedMessage = RegisterWindowMessageW("TaskbarCreated");

        IntPtr hInstance = GetModuleHandleW(null);
        var wc = new WNDCLASSEXW
        {
            cbSize = (uint)Marshal.SizeOf<WNDCLASSEXW>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
            hInstance = hInstance,
            lpszClassName = _className,
        };
        RegisterClassExW(ref wc);
        _hwnd = CreateWindowExW(0, _className, "NvPanelTray", 0, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, hInstance, IntPtr.Zero);

        LoadIcon();
        AddIcon();
    }

    public void SetTooltip(string tooltip)
    {
        _tooltip = tooltip;
        if (_disposed || _hwnd == IntPtr.Zero) return;
        var nid = BuildData(NIF_TIP, 0);
        Shell_NotifyIconW(NIM_MODIFY, ref nid);
    }

    public void ShowBalloon(string title, string text)
    {
        if (_disposed || _hwnd == IntPtr.Zero) return;
        var nid = BuildData(NIF_INFO, 0);
        nid.szInfoTitle = Truncate(title, 63);
        nid.szInfo = Truncate(text, 255);
        nid.dwInfoFlags = NIIF_INFO;
        Shell_NotifyIconW(NIM_MODIFY, ref nid);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_hwnd != IntPtr.Zero)
        {
            var nid = BuildData(0, 0);
            Shell_NotifyIconW(NIM_DELETE, ref nid);
            DestroyWindow(_hwnd);
        }
        if (_smallIcon != IntPtr.Zero) DestroyIcon(_smallIcon);
        if (_largeIcon != IntPtr.Zero) DestroyIcon(_largeIcon);
        _smallIcon = IntPtr.Zero;
        _largeIcon = IntPtr.Zero;
        if (!string.IsNullOrEmpty(_className)) UnregisterClassW(_className, GetModuleHandleW(null));
        GC.KeepAlive(_wndProc);
    }

    private void LoadIcon()
    {
        string? exe = Environment.ProcessPath;
        if (!string.IsNullOrEmpty(exe))
        {
            ExtractIconExW(exe, 0, out _largeIcon, out _smallIcon, 1);
        }
        if (_smallIcon == IntPtr.Zero) _smallIcon = LoadIconW(IntPtr.Zero, (IntPtr)32512); // IDI_APPLICATION fallback
    }

    private NOTIFYICONDATAW BuildData(uint flags, uint callbackMessage)
    {
        return new NOTIFYICONDATAW
        {
            cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATAW>(),
            hWnd = _hwnd,
            uID = _uID,
            uFlags = flags,
            uCallbackMessage = callbackMessage,
            hIcon = _smallIcon,
            szTip = Truncate(_tooltip, 127),
        };
    }

    private void AddIcon()
    {
        if (_hwnd == IntPtr.Zero) return;
        var nid = BuildData(NIF_MESSAGE | NIF_ICON | NIF_TIP, WM_TRAYICON);
        Shell_NotifyIconW(NIM_ADD, ref nid);
    }

    private static string Truncate(string? value, int max)
    {
        value ??= "";
        return value.Length <= max ? value : value[..max];
    }

    private IntPtr WndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == WM_TRAYICON)
        {
            uint ev = (uint)(lParam.ToInt64() & 0xFFFF);
            if (ev == WM_RBUTTONUP || ev == WM_CONTEXTMENU)
            {
                ShowMenu(hwnd);
                return IntPtr.Zero;
            }
            if (ev == WM_LBUTTONUP || ev == WM_LBUTTONDBLCLK)
            {
                _actions.Open();
                return IntPtr.Zero;
            }
        }
        else if (_taskbarCreatedMessage != 0 && msg == _taskbarCreatedMessage)
        {
            // Explorer restarted: re-register the icon.
            AddIcon();
            return IntPtr.Zero;
        }
        return DefWindowProcW(hwnd, msg, wParam, lParam);
    }

    private void ShowMenu(IntPtr hwnd)
    {
        if (_disposed) return;
        IntPtr menu = CreatePopupMenu();
        if (menu == IntPtr.Zero) return;

        bool paused = _actions.IsMonitoringPaused();
        bool miniVisible = _actions.MiniMonitorVisible();
        string theme = _actions.GetThemeMode();

        IntPtr themeMenu = CreatePopupMenu();
        if (themeMenu != IntPtr.Zero)
        {
            AppendMenuW(themeMenu, MF_STRING | (theme == "auto" ? MF_CHECKED : 0), (UIntPtr)ID_THEME_AUTO, Loc.T("Auto"));
            AppendMenuW(themeMenu, MF_STRING | (theme == "light" ? MF_CHECKED : 0), (UIntPtr)ID_THEME_LIGHT, Loc.T("Light"));
            AppendMenuW(themeMenu, MF_STRING | (theme == "dark" ? MF_CHECKED : 0), (UIntPtr)ID_THEME_DARK, Loc.T("Dark"));
        }

        AppendMenuW(menu, MF_STRING, (UIntPtr)ID_OPEN, Loc.T("Open NV Panel"));
        AppendMenuW(menu, MF_STRING, (UIntPtr)ID_SETTINGS, Loc.T("Panel Settings"));
        AppendMenuW(menu, MF_STRING | (miniVisible ? MF_CHECKED : 0), (UIntPtr)ID_MINIBAR, Loc.T("Show mini monitor"));
        AppendMenuW(menu, MF_SEPARATOR, UIntPtr.Zero, null);
        if (themeMenu != IntPtr.Zero)
            AppendMenuW(menu, MF_POPUP, (UIntPtr)themeMenu.ToInt64(), Loc.T("Theme mode"));
        AppendMenuW(menu, MF_STRING | (paused ? MF_CHECKED : 0), (UIntPtr)ID_PAUSE, paused ? Loc.T("Resume monitoring") : Loc.T("Pause monitoring"));
        AppendMenuW(menu, MF_STRING, (UIntPtr)ID_CHECK_UPDATES, Loc.T("Check for updates…"));
        AppendMenuW(menu, MF_SEPARATOR, UIntPtr.Zero, null);
        AppendMenuW(menu, MF_STRING, (UIntPtr)ID_EXIT, Loc.T("Exit"));

        GetCursorPos(out POINT pt);
        SetForegroundWindow(hwnd);
        int cmd = TrackPopupMenuEx(menu, TPM_RETURNCMD | TPM_RIGHTBUTTON | TPM_BOTTOMALIGN, pt.X, pt.Y, hwnd, IntPtr.Zero);
        PostMessageW(hwnd, 0, IntPtr.Zero, IntPtr.Zero);
        DestroyMenu(menu);

        switch (cmd)
        {
            case ID_OPEN: _actions.Open(); break;
            case ID_SETTINGS: _actions.OpenPanelSettings(); break;
            case ID_MINIBAR: _actions.ToggleMiniMonitor(); break;
            case ID_PAUSE: _actions.TogglePauseMonitoring(); break;
            case ID_CHECK_UPDATES: _actions.CheckForUpdates(); break;
            case ID_EXIT: _actions.Exit(); break;
            case ID_THEME_AUTO: _actions.SetThemeMode("auto"); break;
            case ID_THEME_LIGHT: _actions.SetThemeMode("light"); break;
            case ID_THEME_DARK: _actions.SetThemeMode("dark"); break;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X; public int Y; }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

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

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATAW
    {
        public uint cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
        public uint dwState;
        public uint dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
        public uint uVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
        public uint dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern ushort RegisterClassExW(ref WNDCLASSEXW lpWndClass);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool UnregisterClassW(string lpClassName, IntPtr hInstance);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowExW(uint dwExStyle, string lpClassName, string lpWindowName, uint dwStyle,
        int x, int y, int nWidth, int nHeight, IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyWindow(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr DefWindowProcW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessageW(string lpString);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool PostMessageW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandleW(string? lpModuleName);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIconW(uint dwMessage, ref NOTIFYICONDATAW lpData);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern uint ExtractIconExW(string lpszFile, int nIconIndex, out IntPtr phiconLarge, out IntPtr phiconSmall, uint nIcons);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr LoadIconW(IntPtr hInstance, IntPtr lpIconName);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("user32.dll")]
    private static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool AppendMenuW(IntPtr hMenu, uint uFlags, UIntPtr uIDNewItem, string? lpNewItem);

    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(IntPtr hMenu);

    [DllImport("user32.dll")]
    private static extern int TrackPopupMenuEx(IntPtr hMenu, uint uFlags, int x, int y, IntPtr hwnd, IntPtr lptpm);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);
}
