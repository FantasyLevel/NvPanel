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
    private MonitorPage _monitor = null!;
    private DisplayPage _display = null!;
    private SettingsPage _settings = null!;
    private FanPage _fan = null!;
    private AboutPage _about = null!;
    private AdvancedControlsPage _advanced = null!;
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
    private MiniMonitorWindow? _mini;
    private bool _monitoringPaused;
    private bool _tickRunning;
    private string _lastTrayTooltip = "";
    private readonly bool _startHidden;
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
        _startHidden = startHidden;

        NvContext.Initialize();
        _appWindow = ConfigureWindow();
        _hwnd = WindowNative.GetWindowHandle(this);
        InstallWindowHook();
        _tray = new TrayIcon(new TrayMenuActions
        {
            Open = RestoreFromTray,
            OpenPanelSettings = OpenPanelSettingsFromTray,
            ToggleMiniMonitor = () => AppSettings.SetShowMiniMonitor(!AppSettings.Current.ShowMiniMonitor),
            MiniMonitorVisible = () => _mini != null,
            SetThemeMode = mode => AppSettings.SetThemeMode(mode),
            GetThemeMode = () => AppSettings.Current.ThemeMode,
            TogglePauseMonitoring = TogglePauseMonitoring,
            IsMonitoringPaused = () => _monitoringPaused,
            CheckForUpdates = CheckForUpdatesFromTray,
            Exit = ExitFromTray,
        }, Loc.T("NV Panel · Live monitoring"));
        ThemeManager.Apply(AppSettings.Current.ThemeMode, AppSettings.Current.AccentColor, AppSettings.Current.ColorfulPalette);
        ApplyThemeToShell();

        // Fan nav content is built in code because it uses the custom vector icon.
        var fanNavContent = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        fanNavContent.Children.Add(_fanNavIcon);
        _fanNavText = new TextBlock { Text = "Fan", FontSize = 14, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        fanNavContent.Children.Add(_fanNavText);
        NavFan.Content = fanNavContent;

        _nav = new Dictionary<string, Button>
        {
            ["overview"] = NavOverview,
            ["monitor"] = NavMonitor,
            ["display"] = NavDisplay,
            ["settings"] = NavSettings,
            ["fan"] = NavFan,
            ["about"] = NavAbout,
            ["advanced"] = NavAdvanced,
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
        AppSettings.MiniMonitorChanged += OnMiniMonitorChanged;
        AppSettings.AdvancedMenuChanged += OnAdvancedMenuChanged;

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(AppSettings.GetMonitoringIntervalMs()) };
        _timer.Tick += async (_, _) =>
        {
            if (_tickRunning) return;
            _tickRunning = true;
            try
            {
                await NvContext.RefreshAsync();
                CheckSystemTheme();
            }
            finally { _tickRunning = false; }
        };
        _timer.Start();

        RootGrid.Loaded += (_, _) =>
        {
            if (!_startHidden && AppSettings.Current.SetupCompleted) ApplyMiniMonitorSetting();
        };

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
            _advanced?.StopAdvancedControls();
            StopThemeTransition();
            RemoveWindowHook();
            _tray?.Dispose();
            _tray = null;
            if (_mini != null)
            {
                var mini = _mini;
                _mini = null;
                mini.ForceClose();
            }
            NvContext.Updated -= UpdateTelemetry;
            AppSettings.LanguageChanged -= OnLanguageChanged;
            AppSettings.VisibilityChanged -= OnVisibilityChanged;
            AppSettings.ThemeChanged -= OnThemeChanged;
            AppSettings.MonitoringChanged -= OnMonitoringChanged;
            AppSettings.MiniMonitorChanged -= OnMiniMonitorChanged;
            AppSettings.AdvancedMenuChanged -= OnAdvancedMenuChanged;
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
            _tray?.ShowBalloon("NV Panel", Loc.T("NV Panel is still monitoring in the background. Right-click the tray icon to exit."));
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
        if (AppSettings.Current.SetupCompleted) ApplyMiniMonitorSetting();
    }

    private void OpenPanelSettingsFromTray()
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            RestoreFromTray();
            SelectPage("panel");
        });
    }

    private void CheckForUpdatesFromTray()
    {
        DispatcherQueue.TryEnqueue(async () =>
        {
            RestoreFromTray();
            await Task.Delay(250);
            await UpdateUI.CheckAsync(RootGrid.XamlRoot, true);
        });
    }

    private void TogglePauseMonitoring()
    {
        if (_closed) return;
        _monitoringPaused = !_monitoringPaused;
        if (_monitoringPaused)
        {
            // Safety: never leave a manual fan / fan curve running without the 85°C watchdog.
            _advanced?.StopAdvancedControls();
            _timer.Stop();
            SideStatusText.Text = Loc.T("Live monitoring paused");
            _lastTrayTooltip = "NV Panel · " + Loc.T("Paused");
            _tray?.SetTooltip(_lastTrayTooltip);
            _mini?.UpdateTelemetry(null, true);
        }
        else
        {
            _timer.Start();
            NvContext.Refresh();
            UpdateTelemetry();
        }
        SideFooterText.Text = BuildFooterText();
    }

    private void OnMiniMonitorChanged()
    {
        DispatcherQueue.TryEnqueue(ApplyMiniMonitorSetting);
    }

    private void OnAdvancedMenuChanged()
    {
        OnVisibilityChanged();
        _mini?.SetAdvancedEnabled(Elevation.IsAdministrator() && AppSettings.Current.AdvancedMenuEnabled);
    }

    private void ApplyMiniMonitorSetting()
    {
        if (_closed) return;
        bool want = AppSettings.Current.ShowMiniMonitor;
        if (want && _mini == null)
        {
            _mini = new MiniMonitorWindow();
            _mini.SetAdvancedEnabled(Elevation.IsAdministrator() && AppSettings.Current.AdvancedMenuEnabled);
            _mini.Activate();
            UpdateTelemetry();
        }
        else if (!want && _mini != null)
        {
            var mini = _mini;
            _mini = null;
            mini.ForceClose();
        }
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
        _monitor = new MonitorPage();
        _display = new DisplayPage();
        _settings = new SettingsPage();
        _fan = new FanPage();
        _about = new AboutPage();
        _advanced = new AdvancedControlsPage();
        _panel = new PanelSettingsPage();
        foreach (var page in new FrameworkElement[] { _overview, _monitor, _display, _settings, _fan, _about, _advanced, _panel })
        {
            page.Visibility = Visibility.Collapsed;
            PageHost.Children.Add(page);
        }
    }

    private void ApplyChromeText()
    {
        Title = Loc.T("NV Panel — NVIDIA Control Panel");
        TitleBarBadgeText.Text = Loc.T("NVIDIA Control Panel");
        SideHeaderText.Text = Loc.T("Control Center");
        NavOverviewText.Text = Loc.T("Overview");
        NavMonitorText.Text = Loc.T("Monitor");
        NavDisplayText.Text = Loc.T("Display");
        NavSettingsText.Text = Loc.T("3D Settings");
        _fanNavText.Text = Loc.T("Fan");
        NavAboutText.Text = Loc.T("Driver");
        NavAdvancedText.Text = Loc.T("Advanced Controls");
        NavPanelSettingsText.Text = Loc.T("Panel Settings");
        SideFooterText.Text = BuildFooterText();
        _lastTrayTooltip = "";
    }

    private string BuildFooterText()
    {
        if (_monitoringPaused) return $"v{AppVersion.Display} · {Loc.T("Live monitoring paused")}";
        string interval = AppSettings.Current.MonitoringSpeed switch
        {
            "slow" => Loc.T("2 s"),
            "fast" => Loc.T("0.5 s"),
            _ => Loc.T("1 s"),
        };
        return $"v{AppVersion.Display} · {Loc.F("Live monitoring (every {0})", interval)}";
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
        _mini?.RefreshLanguage();
    }

    private async void OnThemeChanged()
    {
        if (_closed) return;
        StopThemeTransition();
        bool oldLight = Palette.IsLight;
        bool newLight = ThemeManager.ResolveIsLight(AppSettings.Current.ThemeMode);
        bool visible = _hwnd != IntPtr.Zero && IsWindowVisible(_hwnd);

        if (oldLight != newLight)
        {
            if (!visible)
            {
                ApplyThemeAndRebuild();
                return;
            }
            int version = ++_themeApplyVersion;
            // Light <-> dark: capture the old window pixels first, apply the new theme underneath,
            // then cross-fade the real old snapshot out over ~2 s (no blank/black intermediate state).
            SoftwareBitmapSource? snapshot = null;
            try { snapshot = await WindowSnapshot.CaptureAsync(_hwnd); }
            catch { snapshot = null; }
            if (_closed || version != _themeApplyVersion) return;
            ApplyThemeAndRebuild();
            StartBackdropFade(snapshot, oldLight);
            return;
        }

        if (!visible)
        {
            ApplyThemeColors();
            RebuildPagesForTheme();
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
        _mini?.RefreshTheme();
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
        if (!IsPageAvailable("advanced")) _advanced?.StopAdvancedControls();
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
        "advanced" => Elevation.IsAdministrator() && AppSettings.Current.AdvancedMenuEnabled,
        _ => true,
    };

    private void ApplyVisibilitySettings()
    {
        var cfg = AppSettings.Current;
        NavDisplay.SetVisible(cfg.ShowDisplayPage);
        NavSettings.SetVisible(cfg.Show3DPage);
        NavFan.SetVisible(cfg.ShowFanPage);
        NavAbout.SetVisible(cfg.ShowDriverPage);
        NavAdvanced.SetVisible(IsPageAvailable("advanced"));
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
        _monitor.SetVisible(tag == "monitor");
        _display.SetVisible(tag == "display");
        _settings.SetVisible(tag == "settings");
        _fan.SetVisible(tag == "fan");
        _about.SetVisible(tag == "about");
        _advanced.SetVisible(tag == "advanced");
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
            case "monitor": _monitor.OnActivated(); break;
            case "display": _display.OnActivated(); break;
            case "settings": _settings.OnActivated(); break;
            case "fan": _fan.OnActivated(); break;
            case "about": _about.OnActivated(); break;
            case "advanced": _advanced.OnActivated(); break;
        }
    }

    private void UpdateTelemetry()
    {
        var api = NvContext.Api;
        if (api == null)
        {
            SideGpuName.Text = Loc.T("No NVIDIA GPU detected");
            SideStatusDot.Fill = Palette.Red;
            SideStatusText.Text = Loc.T("NVAPI unavailable");
            SideStatusText.Foreground = Palette.Red;
            SideTempText.Text = "—";
            SideUtilText.Text = NvContext.Error ?? Loc.T("NVAPI unavailable");
            UpdateLiveSurfaces("—", "GPU —", "VRAM —");
            return;
        }

        SideGpuName.Text = api.Info.DisplayName;
        SideStatusDot.Fill = Palette.AccentBright;
        SideStatusText.Text = Loc.T("NVAPI connected") + " · " + api.Info.DriverVersion;
        SideStatusText.Foreground = Palette.AccentBright;

        var t = NvContext.Telemetry;
        if (!_monitoringPaused) MonitorHistory.Record(t);
        string temp = t.HasTemperature ? $"{t.TemperatureC}°C" : "—";
        SideTempText.Text = temp;
        SideUtilText.Text = t.HasUtilization
            ? Loc.F("GPU {0}%  ·  VRAM {1} MB", t.GpuUtilization.ToString("0"), t.MemoryUsedMB)
            : t.HasMemory ? Loc.F("VRAM {0} / {1} MB", t.MemoryUsedMB, t.MemoryTotalMB) : Loc.T("Monitoring active");

        string util = t.HasUtilization ? $"GPU {t.GpuUtilization:0}%" : "GPU —";
        string vram = t.HasMemory ? $"VRAM {t.MemoryUsedMB} MB" : "VRAM —";
        UpdateLiveSurfaces(temp, util, vram);
    }

    private void UpdateLiveSurfaces(string temp, string util, string vram)
    {
        if (_monitoringPaused)
        {
            _mini?.UpdateTelemetry(null, true);
            return;
        }
        string tip = $"NV Panel · {temp} · {util} · {vram}";
        if (tip != _lastTrayTooltip)
        {
            _lastTrayTooltip = tip;
            _tray?.SetTooltip(tip);
        }
        _mini?.UpdateTelemetry(NvContext.Api != null ? NvContext.Telemetry : null, false);
    }
}
