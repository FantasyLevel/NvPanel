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
}
