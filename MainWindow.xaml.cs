using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Media.Imaging;
using NvPanel.Views;
using Windows.Graphics;
using Windows.UI;
using WinRT.Interop;

namespace NvPanel;

public sealed partial class MainWindow : Window
{
    private OverviewPage _overview = null!;
    private DisplayPage _display = null!;
    private SettingsPage _settings = null!;
    private FanPage _fan = null!;
    private AboutPage _about = null!;
    private PanelSettingsPage _panel = null!;
    private readonly DispatcherTimer _timer;
    private Dictionary<string, Button> _nav = new();
    private readonly AppWindow _appWindow;
    private readonly FrameworkElement _fanNavIcon = Ui.FanIcon(16, Palette.TextSecondary);
    private TextBlock _fanNavText = null!;
    private string _currentTag = "";
    private bool _closed;
    private bool _exiting;
    private bool _trayHintShown;
    private TrayIcon? _tray;
    private Storyboard? _themeTransitionStoryboard;
    private SetupWizard? _wizard;
    private DispatcherTimer? _updateCheckTimer;
    private bool _updateChecked;
    private DispatcherTimer? _accentTransitionTimer;
    private ThemeManager.ThemeSnapshot? _accentFrom;
    private ThemeManager.ThemeSnapshot? _accentTo;
    private DateTime _accentStartUtc;
    private int _themeApplyVersion;
    private const double ThemeTransitionSeconds = 2.0;
    private IntPtr _hwnd;
    private WndProcDelegate? _wndProc;
    private IntPtr _originalWndProc;

    private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
    private const int GWLP_WNDPROC = -4;
    private const uint WM_SIZE = 0x0005;
    private const uint WM_CLOSE = 0x0010;
    private const int SIZE_MINIMIZED = 1;
    private const int SW_HIDE = 0;
    private const int SW_SHOW = 5;
    private const int SW_RESTORE = 9;

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll", EntryPoint = "CallWindowProcW")]
    private static extern IntPtr CallWindowProc(IntPtr lpPrevWndFunc, IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    public MainWindow(bool startHidden = false)
    {
        InitializeComponent();

        NvContext.Initialize();
        _appWindow = ConfigureWindow();
        _hwnd = WindowNative.GetWindowHandle(this);
        InstallWindowHook();
        _tray = new TrayIcon(RestoreFromTray, ExitFromTray, Loc.T("NV Panel · 实时监控"));
        ThemeManager.Apply(AppSettings.Current.ThemeMode, AppSettings.Current.AccentColor, AppSettings.Current.ColorfulPalette);
        ApplyThemeToShell();

        // Fan nav content is built in code because it uses the custom vector icon.
        var fanNavContent = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        fanNavContent.Children.Add(_fanNavIcon);
        _fanNavText = new TextBlock { Text = "风扇", FontSize = 14, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        fanNavContent.Children.Add(_fanNavText);
        NavFan.Content = fanNavContent;

        _nav = new Dictionary<string, Button>
        {
            ["overview"] = NavOverview,
            ["display"] = NavDisplay,
            ["settings"] = NavSettings,
            ["fan"] = NavFan,
            ["about"] = NavAbout,
            ["panel"] = NavPanelSettings,
        };

        ApplyChromeText();
        CreatePages();
        ApplyVisibilitySettings();
        SelectPage("overview", force: true);

        NvContext.Updated += UpdateTelemetry;
        UpdateTelemetry();
        AppSettings.LanguageChanged += OnLanguageChanged;
        AppSettings.VisibilityChanged += OnVisibilityChanged;
        AppSettings.ThemeChanged += OnThemeChanged;
        AppSettings.MonitoringChanged += OnMonitoringChanged;

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(AppSettings.GetMonitoringIntervalMs()) };
        _timer.Tick += (_, _) => { NvContext.Refresh(); CheckSystemTheme(); };
        _timer.Start();

        if (startHidden)
        {
            ShowWindow(_hwnd, SW_HIDE);
        }
        else
        {
            ScheduleUpdateCheck();
        }

        Closed += (_, _) =>
        {
            _closed = true;
            _timer.Stop();
            _updateCheckTimer?.Stop();
            StopThemeTransition();
            RemoveWindowHook();
            _tray?.Dispose();
            _tray = null;
            NvContext.Updated -= UpdateTelemetry;
            AppSettings.LanguageChanged -= OnLanguageChanged;
            AppSettings.VisibilityChanged -= OnVisibilityChanged;
            AppSettings.ThemeChanged -= OnThemeChanged;
            AppSettings.MonitoringChanged -= OnMonitoringChanged;
            NvContext.RestoreFanOnExit();
            NvContext.Api?.Dispose();
        };
    }

    /// <summary>Closes the window for a relaunch (elevation / de-elevation / update) without hiding to the tray.</summary>
    public void ExitForRestart()
    {
        _exiting = true;
        Close();
    }

    /// <summary>Hides the window immediately when launched by the Windows startup entry (no desktop window, tray only).</summary>
    public void HideOnStartup()
    {
        if (_hwnd != IntPtr.Zero) ShowWindow(_hwnd, SW_HIDE);
        _trayHintShown = true; // startup should not pop the first-hide balloon
    }

    public void ShowSetupWizard()
    {
        if (_wizard != null || _closed) return;
        _wizard = new SetupWizard(FinishSetupWizard);
        Grid.SetRowSpan(_wizard, 2);
        RootGrid.Children.Add(_wizard);
    }

    private void FinishSetupWizard(SetupWizard.Result result)
    {
        if (_wizard != null)
        {
            RootGrid.Children.Remove(_wizard);
            _wizard = null;
        }
        AppSettings.CompleteSetup(result.Language, result.ThemeMode, result.Colorful, result.RunAsAdmin);
        StartupManager.SetEnabled(result.StartWithTray);

        if (result.RunAsAdmin && !Elevation.IsAdministrator())
        {
            if (Elevation.TryStartElevated(out _, out _))
            {
                App.ShutdownForRestart();
                return;
            }
            AppSettings.SetRunAsAdministrator(false);
        }

        ThemeManager.Apply(AppSettings.Current.ThemeMode, AppSettings.Current.AccentColor, AppSettings.Current.ColorfulPalette);
        ApplyThemeToShell();
        ApplyChromeText();
        RebuildPagesForTheme();
        ScheduleUpdateCheck();
    }

    private void ScheduleUpdateCheck()
    {
        if (_closed || _updateChecked || !AppSettings.Current.SetupCompleted || AppSettings.Current.UpdatesDisabled) return;
        if (_updateCheckTimer == null)
        {
            _updateCheckTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
            _updateCheckTimer.Tick += OnUpdateCheckTick;
        }
        _updateCheckTimer.Start();
    }

    private async void OnUpdateCheckTick(object? sender, object e)
    {
        _updateCheckTimer?.Stop();
        if (_closed || _updateChecked || _hwnd == IntPtr.Zero || !IsWindowVisible(_hwnd)) return;
        if (!AppSettings.Current.SetupCompleted || AppSettings.Current.UpdatesDisabled) return;
        _updateChecked = true;
        await UpdateUI.CheckAsync(RootGrid.XamlRoot, manual: false);
    }

    private void InstallWindowHook()
    {
        if (_hwnd == IntPtr.Zero) return;
        _wndProc = MainWndProc;
        _originalWndProc = SetWindowLongPtr(_hwnd, GWLP_WNDPROC, Marshal.GetFunctionPointerForDelegate(_wndProc));
    }

    private void RemoveWindowHook()
    {
        if (_hwnd != IntPtr.Zero && _originalWndProc != IntPtr.Zero)
        {
            SetWindowLongPtr(_hwnd, GWLP_WNDPROC, _originalWndProc);
            _originalWndProc = IntPtr.Zero;
        }
        GC.KeepAlive(_wndProc);
    }

    private IntPtr MainWndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        // Closing the window sends it to the tray instead of exiting, unless the user chose Exit.
        if (msg == WM_CLOSE && !_exiting)
        {
            HideToTray();
            return IntPtr.Zero;
        }
        IntPtr result = CallWindowProc(_originalWndProc, hWnd, msg, wParam, lParam);
        // Minimizing also sends the window to the tray; the app keeps monitoring in the background.
        if (msg == WM_SIZE && wParam.ToInt32() == SIZE_MINIMIZED && !_exiting)
        {
            HideToTray();
        }
        return result;
    }

    private void HideToTray()
    {
        if (_closed) return;
        ShowWindow(_hwnd, SW_HIDE);
        if (!_trayHintShown)
        {
            _trayHintShown = true;
            _tray?.ShowBalloon("NV Panel", Loc.T("NV Panel 仍在后台实时监控，右键托盘图标可退出。"));
        }
    }

    private void RestoreFromTray()
    {
        if (_closed || _hwnd == IntPtr.Zero) return;
        ShowWindow(_hwnd, SW_RESTORE);
        ShowWindow(_hwnd, SW_SHOW);
        SetForegroundWindow(_hwnd);
        Activate();
        ScheduleUpdateCheck();
    }

    private void ExitFromTray()
    {
        if (_closed) return;
        _exiting = true;
        Close();
    }

    private void CreatePages()
    {
        PageHost.Children.Clear();
        _overview = new OverviewPage(NavigateTo);
        _display = new DisplayPage();
        _settings = new SettingsPage();
        _fan = new FanPage();
        _about = new AboutPage();
        _panel = new PanelSettingsPage();
        foreach (var page in new FrameworkElement[] { _overview, _display, _settings, _fan, _about, _panel })
        {
            page.Visibility = Visibility.Collapsed;
            PageHost.Children.Add(page);
        }
    }

    private void ApplyChromeText()
    {
        Title = Loc.T("NV Panel — NVIDIA 控制面板");
        TitleBarBadgeText.Text = Loc.T("NVIDIA 显卡控制台");
        SideHeaderText.Text = Loc.T("控制中心");
        NavOverviewText.Text = Loc.T("概览");
        NavDisplayText.Text = Loc.T("显示");
        NavSettingsText.Text = Loc.T("3D 设置");
        _fanNavText.Text = Loc.T("风扇");
        NavAboutText.Text = Loc.T("驱动程序");
        NavPanelSettingsText.Text = Loc.T("面板设置");
        SideFooterText.Text = BuildFooterText();
        _tray?.SetTooltip(Loc.T("NV Panel · 实时监控"));
    }

    private static string BuildFooterText()
    {
        string interval = AppSettings.Current.MonitoringSpeed switch
        {
            "slow" => Loc.T("2 秒"),
            "fast" => Loc.T("0.5 秒"),
            _ => Loc.T("1 秒"),
        };
        return Loc.F("v1.8.0 · 实时监控（每 {0}）", interval);
    }

    private void OnMonitoringChanged()
    {
        if (_closed) return;
        _timer.Interval = TimeSpan.FromMilliseconds(AppSettings.GetMonitoringIntervalMs());
        SideFooterText.Text = BuildFooterText();
    }

    private void OnLanguageChanged()
    {
        if (_closed) return;
        string previous = _currentTag;
        ApplyChromeText();
        CreatePages();
        ApplyVisibilitySettings();
        _currentTag = "";
        if (!IsPageAvailable(previous)) previous = "overview";
        SelectPage(previous, force: true);
        UpdateTelemetry();
    }

    private async void OnThemeChanged()
    {
        if (_closed) return;
        StopThemeTransition();
        bool oldLight = Palette.IsLight;
        bool newLight = ThemeManager.ResolveIsLight(AppSettings.Current.ThemeMode);

        if (oldLight != newLight)
        {
            int version = ++_themeApplyVersion;
            // Light <-> dark: capture the old window pixels first, apply the new theme underneath,
            // then cross-fade the real old snapshot out over ~2 s (no blank/black intermediate state).
            SoftwareBitmapSource? snapshot = null;
            if (_hwnd != IntPtr.Zero && IsWindowVisible(_hwnd))
            {
                try { snapshot = await WindowSnapshot.CaptureAsync(_hwnd); }
                catch { snapshot = null; }
            }
            if (_closed || version != _themeApplyVersion) return;
            ApplyThemeAndRebuild();
            StartBackdropFade(snapshot, oldLight);
            return;
        }

        // Same light/dark mode (accent colour or colorful/single palette switch):
        // interpolate every shared theme brush in place over ~2 s, then rebuild pages once.
        var from = ThemeManager.CaptureSnapshot();
        ApplyThemeColors();
        var to = ThemeManager.CaptureSnapshot();
        if (ThemeManager.SnapshotsEqual(from, to))
        {
            RebuildPagesForTheme();
            return;
        }
        _accentFrom = from;
        _accentTo = to;
        _accentStartUtc = DateTime.UtcNow;
        ThemeManager.BlendSnapshots(from, to, 0);
        _accentTransitionTimer ??= CreateAccentTransitionTimer();
        _accentTransitionTimer.Start();
    }

    private DispatcherTimer CreateAccentTransitionTimer()
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(15) };
        timer.Tick += (_, _) =>
        {
            if (_closed || _accentFrom == null || _accentTo == null)
            {
                timer.Stop();
                return;
            }
            double p = Math.Clamp((DateTime.UtcNow - _accentStartUtc).TotalSeconds / ThemeTransitionSeconds, 0, 1);
            double t = p < 0.5 ? 4 * p * p * p : 1 - Math.Pow(-2 * p + 2, 3) / 2; // ease-in-out cubic
            ThemeManager.BlendSnapshots(_accentFrom, _accentTo, t);
            if (p >= 1)
            {
                timer.Stop();
                _accentFrom = null;
                _accentTo = null;
                RebuildPagesForTheme();
            }
        };
        return timer;
    }

    private void ApplyThemeColors()
    {
        ThemeManager.Apply(AppSettings.Current.ThemeMode, AppSettings.Current.AccentColor, AppSettings.Current.ColorfulPalette);
        ApplyThemeToShell();
    }

    private void ApplyThemeAndRebuild()
    {
        ApplyThemeColors();
        RebuildPagesForTheme();
    }

    private void RebuildPagesForTheme()
    {
        string previous = _currentTag;
        CreatePages();
        ApplyVisibilitySettings();
        _currentTag = "";
        if (!IsPageAvailable(previous)) previous = "overview";
        SelectPage(previous, force: true);
        UpdateTelemetry();
    }

    private void StartBackdropFade(SoftwareBitmapSource? snapshot, bool oldLight)
    {
        ThemeTransitionImage.Source = snapshot;
        // If the capture failed (e.g. composition surface unavailable), at least dissolve the old backdrop colour.
        ThemeTransitionOverlay.Background = snapshot == null
            ? ThemeManager.CreateFallbackBackground(oldLight)
            : new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        ThemeTransitionOverlay.Visibility = Visibility.Visible;
        ThemeTransitionOverlay.Opacity = 1;
        var anim = new DoubleAnimation
        {
            From = 1,
            To = 0,
            Duration = TimeSpan.FromSeconds(ThemeTransitionSeconds),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut },
        };
        Storyboard.SetTarget(anim, ThemeTransitionOverlay);
        Storyboard.SetTargetProperty(anim, "Opacity");
        var sb = new Storyboard();
        sb.Children.Add(anim);
        _themeTransitionStoryboard = sb;
        sb.Completed += (_, _) =>
        {
            if (ReferenceEquals(_themeTransitionStoryboard, sb)) StopThemeTransition();
        };
        sb.Begin();
    }

    private void StopThemeTransition()
    {
        if (_themeTransitionStoryboard != null)
        {
            var sb = _themeTransitionStoryboard;
            _themeTransitionStoryboard = null;
            try { sb.Stop(); } catch { /* already stopped */ }
        }
        _accentTransitionTimer?.Stop();
        _accentFrom = null;
        _accentTo = null;
        ThemeTransitionOverlay.Visibility = Visibility.Collapsed;
        ThemeTransitionOverlay.Opacity = 0;
        ThemeTransitionImage.Source = null;
    }

    /// <summary>In Auto mode, follow Windows light/dark changes while the app is open.</summary>
    private void CheckSystemTheme()
    {
        if (_closed) return;
        bool resolved = ThemeManager.ResolveIsLight(AppSettings.Current.ThemeMode);
        if (resolved != Palette.IsLight) AppSettings.NotifyThemeChanged();
    }

    private void ApplyThemeToShell()
    {
        bool light = Palette.IsLight;
        RootGrid.RequestedTheme = light ? ElementTheme.Light : ElementTheme.Dark;

        bool micaApplied = false;
        if (Environment.OSVersion.Version.Build >= 22000)
        {
            try
            {
                SystemBackdrop = new MicaBackdrop();
                micaApplied = true;
            }
            catch { micaApplied = false; }
        }
        RootGrid.Background = micaApplied
            ? new SolidColorBrush(Microsoft.UI.Colors.Transparent)
            : ThemeManager.CreateFallbackBackground(light);

        LogoText.Foreground = Palette.OnAccent;
        TitleBarBadge.Background = Palette.Tint(0x10);
        TitleBarBadge.BorderBrush = Palette.Tint(0x20);
        SidebarBorder.Background = Palette.SidebarSurface;
        SidebarBorder.BorderBrush = Palette.Tint(0x10);
        SideStatusCard.Background = Palette.Tint(0x0C);
        SideStatusCard.BorderBrush = Palette.Tint(0x18);
        SideStatusDivider.Background = Palette.Tint(0x14);
        NavDivider.Background = Palette.Tint(0x12);

        try
        {
            var titleBar = _appWindow.TitleBar;
            titleBar.ButtonBackgroundColor = Microsoft.UI.Colors.Transparent;
            titleBar.ButtonInactiveBackgroundColor = Microsoft.UI.Colors.Transparent;
            titleBar.ButtonForegroundColor = light ? Color.FromArgb(255, 24, 32, 21) : Color.FromArgb(255, 247, 249, 244);
            titleBar.ButtonInactiveForegroundColor = light ? Color.FromArgb(255, 125, 135, 123) : Color.FromArgb(255, 111, 120, 105);
            titleBar.ButtonHoverBackgroundColor = light ? Color.FromArgb(24, 0, 0, 0) : Color.FromArgb(30, 255, 255, 255);
            titleBar.ButtonHoverForegroundColor = light ? Color.FromArgb(255, 0, 0, 0) : Microsoft.UI.Colors.White;
            titleBar.ButtonPressedBackgroundColor = light ? Color.FromArgb(40, 0, 0, 0) : Color.FromArgb(48, 255, 255, 255);
            titleBar.ButtonPressedForegroundColor = light ? Color.FromArgb(255, 0, 0, 0) : Microsoft.UI.Colors.White;
            titleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
        }
        catch { /* keep default title bar colors */ }
    }

    private void OnVisibilityChanged()
    {
        if (_closed) return;
        ApplyVisibilitySettings();
        if (!IsPageAvailable(_currentTag))
        {
            _currentTag = "";
            SelectPage("overview", force: true);
        }
    }

    private static bool IsPageAvailable(string tag) => tag switch
    {
        "display" => AppSettings.Current.ShowDisplayPage,
        "settings" => AppSettings.Current.Show3DPage,
        "fan" => AppSettings.Current.ShowFanPage,
        "about" => AppSettings.Current.ShowDriverPage,
        _ => true,
    };

    private void ApplyVisibilitySettings()
    {
        var cfg = AppSettings.Current;
        NavDisplay.SetVisible(cfg.ShowDisplayPage);
        NavSettings.SetVisible(cfg.Show3DPage);
        NavFan.SetVisible(cfg.ShowFanPage);
        NavAbout.SetVisible(cfg.ShowDriverPage);
        _overview.ApplyVisibilitySettings(cfg);
    }

    private AppWindow ConfigureWindow()
    {
        IntPtr hwnd = WindowNative.GetWindowHandle(this);
        WindowId windowId = Win32Interop.GetWindowIdFromWindow(hwnd);
        AppWindow appWindow = AppWindow.GetFromWindowId(windowId);

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(TitleBarDragRegion);

        const int width = 1220, height = 800;
        try
        {
            var area = DisplayArea.GetFromWindowId(windowId, DisplayAreaFallback.Primary);
            var wa = area.WorkArea;
            int w = Math.Min(width, wa.Width - 40);
            int h = Math.Min(height, wa.Height - 40);
            appWindow.MoveAndResize(new RectInt32(wa.X + (wa.Width - w) / 2, wa.Y + (wa.Height - h) / 2, w, h));
        }
        catch
        {
            appWindow.Resize(new SizeInt32(width, height));
        }

        return appWindow;
    }

    private void NavigateTo(string tag) => SelectPage(tag);

    private void OnNavClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is string tag) SelectPage(tag);
    }

    private void SelectPage(string tag, bool force = false)
    {
        if (!IsPageAvailable(tag)) tag = "overview";
        if (!force && _currentTag == tag) return;
        _currentTag = tag;

        _overview.SetVisible(tag == "overview");
        _display.SetVisible(tag == "display");
        _settings.SetVisible(tag == "settings");
        _fan.SetVisible(tag == "fan");
        _about.SetVisible(tag == "about");
        _panel.SetVisible(tag == "panel");

        var transparent = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        foreach (var kv in _nav)
        {
            bool selected = kv.Key == tag;
            kv.Value.Background = selected ? Palette.AccentSoft : transparent;
            kv.Value.BorderBrush = selected ? Palette.AccentBorder : transparent;
            kv.Value.Foreground = selected ? Palette.AccentBright : Palette.TextSecondary;
            if (kv.Key == "fan") Ui.SetFanIconBrush(_fanNavIcon, selected ? Palette.AccentBright : Palette.TextSecondary);
        }

        switch (tag)
        {
            case "overview": _overview.OnActivated(); break;
            case "display": _display.OnActivated(); break;
            case "settings": _settings.OnActivated(); break;
            case "fan": _fan.OnActivated(); break;
            case "about": _about.OnActivated(); break;
        }
    }

    private void UpdateTelemetry()
    {
        var api = NvContext.Api;
        if (api == null)
        {
            SideGpuName.Text = Loc.T("未检测到 NVIDIA 显卡");
            SideStatusDot.Fill = Palette.Red;
            SideStatusText.Text = Loc.T("NVAPI 不可用");
            SideStatusText.Foreground = Palette.Red;
            SideTempText.Text = "—";
            SideUtilText.Text = NvContext.Error ?? Loc.T("NVAPI 不可用");
            return;
        }

        SideGpuName.Text = api.Info.DisplayName;
        SideStatusDot.Fill = Palette.AccentBright;
        SideStatusText.Text = Loc.T("NVAPI 已连接") + " · " + api.Info.DriverVersion;
        SideStatusText.Foreground = Palette.AccentBright;

        var t = NvContext.Telemetry;
        SideTempText.Text = t.HasTemperature ? $"{t.TemperatureC}°C" : "—";
        SideUtilText.Text = t.HasUtilization
            ? Loc.F("GPU {0}%  ·  显存 {1} MB", t.GpuUtilization.ToString("0"), t.MemoryUsedMB)
            : t.HasMemory ? Loc.F("显存 {0} / {1} MB", t.MemoryUsedMB, t.MemoryTotalMB) : Loc.T("实时监控运行中");
    }
}
