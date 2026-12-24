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
}
