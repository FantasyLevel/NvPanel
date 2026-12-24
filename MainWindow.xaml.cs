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
}
