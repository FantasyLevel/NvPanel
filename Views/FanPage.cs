using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using NvPanel.Core;
using Windows.UI;

namespace NvPanel.Views;

public sealed class FanPage : UserControl
{
    private readonly Border _headerBadge = Ui.Badge("Detecting", Palette.TextSecondary);
    private readonly TextBlock _headerBadgeText = Ui.T("Detecting", 11.5, Palette.TextSecondary, FontWeights.SemiBold, false);

    private readonly Border _unsupportedCard;
    private readonly TextBlock _unsupportedTitle = Ui.T("Fan control is not supported by this GPU / driver", 17, Palette.TextPrimary, FontWeights.SemiBold);
    private readonly TextBlock _unsupportedDetail = Ui.T("", 12.5, Palette.TextSecondary);
    private readonly TextBlock _unsupportedDetect = Ui.T("", 12, Palette.TextTertiary);
    private readonly Border _supportedPanel;
    private readonly TextBlock _fanRpm = Ui.T("—", 26, Palette.TextPrimary, FontWeights.SemiBold, false);
    private readonly TextBlock _fanLevel = Ui.T("—", 26, Palette.TextPrimary, FontWeights.SemiBold, false);
    private readonly TextBlock _fanMode = Ui.T("—", 22, Palette.TextPrimary, FontWeights.SemiBold, false);
    private readonly TextBlock _fanCount = Ui.T("—", 26, Palette.TextPrimary, FontWeights.SemiBold, false);
    private readonly Border _modeBadgeHost = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _fanPercent = Ui.T("50%", 38, Palette.AccentBright, FontWeights.SemiBold, false);
    private readonly TextBlock _fanDesc = Ui.T("", 12.5, Palette.TextSecondary);
    private readonly Slider _fanSlider = new() { Minimum = 30, Maximum = 100, StepFrequency = 1, IsThumbToolTipEnabled = false };
    private readonly TextBlock _scaleMin = Ui.T("Min 30%", 11.5, Palette.TextTertiary, null, false);
    private readonly TextBlock _scaleMax = Ui.T("100%", 11.5, Palette.TextTertiary, null, false);
    private readonly Button _applyButton;
    private readonly Button _autoButton;
    private readonly InfoBar _infoBar = new() { IsOpen = false, IsClosable = false, CornerRadius = new CornerRadius(10), IsIconVisible = true };
    private readonly StackPanel _fansPanel = Ui.V(0);
    private readonly TextBlock _controlHint = Ui.T("", 12, Palette.TextTertiary);

    private bool _loadingSlider;
    private bool _dirty;
    private bool _busy;

    public FanPage()
    {
        var root = new Grid();
        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Padding = new Thickness(28, 14, 28, 28),
        };
        root.Children.Add(scroll);
        var page = Ui.V(14);
        scroll.Content = page;

        page.Children.Add(Ui.PageHeader("Fan", "Live fan speed and manual control; only available when the driver exposes fan control", _headerBadge));

        // ---------- unsupported card ----------
        var unHead = Ui.H(12);
        var unTile = FanIconTile(Palette.TextSecondary, 44, 22);
        unHead.Children.Add(unTile);
        unHead.Children.Add(_unsupportedTitle);
        var unStack = Ui.V(8);
        unStack.Children.Add(unHead);
        unStack.Children.Add(_unsupportedDetail);
        unStack.Children.Add(_unsupportedDetect);
        var unNote = Ui.T("This is very common on laptops: the fan is managed by the motherboard EC (embedded controller), and NVAPI only exposes temperature, not fan speed or manual control.\nThis page detects capabilities automatically; as soon as the driver returns fan speed or control interfaces, the controls below become available without any settings change.", 12, Palette.TextTertiary);
        unNote.Margin = new Thickness(0, 4, 0, 0);
        unStack.Children.Add(unNote);
        _unsupportedCard = Ui.Card(unStack, new Thickness(22, 20, 22, 20));
        page.Children.Add(_unsupportedCard);

        // ---------- supported panel ----------
        var supported = Ui.V(14);
        _supportedPanel = new Border { Child = supported, Visibility = Visibility.Collapsed };
        page.Children.Add(_supportedPanel);

        // stats
        var stats = new Grid { ColumnSpacing = 14 };
        for (int i = 0; i < 4; i++) stats.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        stats.Children.Add(StatCard(0, "RPM", Palette.AccentBright, "Current speed", _fanRpm, "RPM"));
        stats.Children.Add(StatCard(1, "PWM", Palette.Blue, "Current duty", _fanLevel, "%"));
        stats.Children.Add(StatCard(2, "MODE", Palette.Amber, "Control mode", _fanMode, ""));
        stats.Children.Add(StatCard(3, "FAN", Palette.Purple, "Fan count", _fanCount, "fans"));
        supported.Children.Add(stats);

        // control card
        _applyButton = Ui.PrimaryButton("Apply manual speed", "\uE73E");
        _applyButton.Click += ApplyButton_Click;
        _autoButton = Ui.GhostButton("Restore automatic", "\uE777");
        _autoButton.Click += AutoButton_Click;
        _fanSlider.ValueChanged += Slider_ValueChanged;

        var controlStack = Ui.V(0);
        var controlHead = new Grid();
        controlHead.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        controlHead.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var headTexts = Ui.V(2);
        headTexts.Children.Add(Ui.T("Fan Control", 15, Palette.TextPrimary, FontWeights.SemiBold, false));
        headTexts.Children.Add(Ui.T("Set a target duty cycle for all fans", 11.5, Palette.TextTertiary, false));
        controlHead.Children.Add(headTexts);
        Grid.SetColumn(_modeBadgeHost, 1);
        controlHead.Children.Add(_modeBadgeHost);
        controlStack.Children.Add(controlHead);

        var valueRow = Ui.H(12);
        valueRow.Margin = new Thickness(0, 16, 0, 0);
        valueRow.Children.Add(_fanPercent);
        _fanDesc.VerticalAlignment = VerticalAlignment.Bottom;
        _fanDesc.Margin = new Thickness(0, 0, 0, 7);
        valueRow.Children.Add(_fanDesc);
        controlStack.Children.Add(valueRow);

        _fanSlider.Margin = new Thickness(-4, 12, -4, 0);
        controlStack.Children.Add(_fanSlider);

        var scale = new Grid();
        scale.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        scale.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        scale.Children.Add(_scaleMin);
        _scaleMax.HorizontalAlignment = HorizontalAlignment.Right;
        Grid.SetColumn(_scaleMax, 1);
        scale.Children.Add(_scaleMax);
        controlStack.Children.Add(scale);

        var btnRow = Ui.H(10);
        btnRow.Margin = new Thickness(0, 14, 0, 0);
        btnRow.Children.Add(_applyButton);
        btnRow.Children.Add(_autoButton);
        controlStack.Children.Add(btnRow);

        _controlHint.Margin = new Thickness(0, 10, 0, 0);
        controlStack.Children.Add(_controlHint);

        _infoBar.Margin = new Thickness(0, 10, 0, 0);
        controlStack.Children.Add(_infoBar);
        supported.Children.Add(Ui.Card(controlStack, new Thickness(20, 18, 20, 18)));

        // per-fan detail + safety
        var detailStack = Ui.V(0);
        detailStack.Children.Add(Ui.T("Fan Details", 15, Palette.TextPrimary, FontWeights.SemiBold, false));
        detailStack.Children.Add(Ui.Divider(10, 4));
        detailStack.Children.Add(_fansPanel);
        supported.Children.Add(Ui.Card(detailStack, new Thickness(20, 16, 20, 12)));

        var safety = Ui.V(6);
        var safetyHead = Ui.H(8);
        safetyHead.Children.Add(Ui.Icon("\uE7BA", 14, Palette.Amber));
        safetyHead.Children.Add(Ui.T("Fan control safety", 13.5, Palette.TextPrimary, FontWeights.SemiBold, false));
        safety.Children.Add(safetyHead);
        safety.Children.Add(Ui.T("· Manual duty is limited to a minimum of 30% (or the driver's higher minimum) to avoid overheating.\n· Manual fan control is active only during this NV Panel session; exiting normally or clicking Restore Automatic returns to the driver's default fan policy.\n· If the GPU reaches 85°C, a watchdog automatically restores automatic control and shows a notice on this page.\n· If the app is force-closed or crashes, the driver may keep the manual setting; reopen NV Panel and click Restore Automatic, or restart the PC.", 12, Palette.TextSecondary));
        supported.Children.Add(Ui.Card(safety, new Thickness(20, 16, 20, 16)));

        Content = root;
        Loaded += (_, _) =>
        {
            NvContext.Updated -= OnUpdated;
            NvContext.Updated += OnUpdated;
            NvContext.FanAutoRestored -= OnAutoRestored;
            NvContext.FanAutoRestored += OnAutoRestored;
            RefreshUi();
        };
        Unloaded += (_, _) =>
        {
            NvContext.Updated -= OnUpdated;
            NvContext.FanAutoRestored -= OnAutoRestored;
        };
    }

    private static Border FanIconTile(SolidColorBrush accent, double size, double iconSize)
    {
        Color c = accent.Color;
        return new Border
        {
            Width = size,
            Height = size,
            CornerRadius = new CornerRadius(12),
            Background = new SolidColorBrush(Color.FromArgb(0x24, c.R, c.G, c.B)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x44, c.R, c.G, c.B)),
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Top,
            Child = Ui.FanIcon(iconSize, accent),
        };
    }

    private static Border StatCard(int column, string tile, SolidColorBrush accent, string label, TextBlock value, string unit)
    {
        var top = Ui.H(12);
        top.Children.Add(Ui.IconTile(tile, accent, 38, 38, 10));
        var texts = Ui.V(1);
        texts.Children.Add(Ui.T(label, 12, Palette.TextSecondary, FontWeights.SemiBold, false));
        var row = Ui.H(6);
        row.Children.Add(value);
        if (!string.IsNullOrEmpty(unit))
        {
            var u = Ui.T(unit, 12, Palette.TextTertiary, FontWeights.Normal, false);
            u.VerticalAlignment = VerticalAlignment.Bottom;
            u.Margin = new Thickness(0, 0, 0, 4);
            row.Children.Add(u);
        }
        texts.Children.Add(row);
        top.Children.Add(texts);
        var card = Ui.Card(top, new Thickness(18, 14, 18, 14));
        card.MinHeight = 104;
        Grid.SetColumn(card, column);
        return card;
    }

    public void OnActivated()
    {
        _dirty = false;
        RefreshUi();
    }

    private void OnUpdated()
    {
        if (Visibility == Visibility.Visible) RefreshUi();
    }

    private void OnAutoRestored(string message)
    {
        _dirty = false;
        if (Visibility == Visibility.Visible) RefreshUi();
        ShowInfo(message, InfoBarSeverity.Warning);
    }

    private void RefreshUi()
    {
        var api = NvContext.Api;
        var t = NvContext.Telemetry;
        bool canControl = api != null && t.CanControlFan;

        SetBadgeText(_headerBadge, _headerBadgeText,
            t.FanBackend.Length > 0 ? t.FanBackend : (api == null ? "NVAPI unavailable" : "No fan detected"),
            t.FanBackend.Length > 0 ? Palette.AccentBright : Palette.TextSecondary);

        _unsupportedCard.SetVisible(!canControl);
        _supportedPanel.SetVisible(canControl);

        if (!canControl)
        {
            _unsupportedTitle.Text = t.HasFan ? Loc.T("This driver only allows reading fan speed") : Loc.T("Fan control is not supported by this GPU / driver");
            _unsupportedDetail.Text = api == null
                ? Loc.F("NVAPI initialization failed: {0}", NvContext.Error ?? Loc.T("Unknown error"))
                : t.HasFan
                    ? Loc.F("Fan speed source: {0}, currently {1} RPM, but the driver does not expose manual fan control (NVAPI FanCoolers GetControl / SetControl unavailable).", t.FanBackend, t.FanRpm)
                    : Loc.T("NVAPI returned no fan speed and did not expose fan control.");
            _unsupportedDetect.Text = api == null
                ? ""
                : Loc.F("Capabilities: tachometer {0}  ·  control {1}  ·  NVIDIA FanCoolers: {2}",
                    t.HasFan ? Loc.F("Available ({0} RPM)", t.FanRpm) : Loc.T("Unavailable"),
                    t.CanControlFan ? Loc.T("Available") : Loc.T("Unavailable"),
                    t.FanCount);
            return;
        }

        // Supported path
        int min = Math.Max(30, t.FanMinLevel > 0 && t.FanMinLevel < 100 ? t.FanMinLevel : 30);
        int max = 100;
        _loadingSlider = true;
        if (Math.Abs(_fanSlider.Minimum - min) > 0.1) _fanSlider.Minimum = min;
        if (Math.Abs(_fanSlider.Maximum - max) > 0.1) _fanSlider.Maximum = max;
        if (!_dirty)
        {
            double current = Math.Clamp(t.FanLevel > 0 ? t.FanLevel : NvContext.FanManualActive ? NvContext.FanManualLevel : min, min, max);
            if (Math.Abs(_fanSlider.Value - current) > 0.1) _fanSlider.Value = current;
        }
        _loadingSlider = false;
        int shown = (int)Math.Round(_fanSlider.Value);
        _fanPercent.Text = $"{shown}%";
        _fanDesc.Text = NvContext.FanManualActive ? Loc.T("Manual target (not applied)") : _dirty ? Loc.T("Manual target (click Apply to take effect)") : Loc.T("Current fan target");
        if (!_dirty) _fanDesc.Text = NvContext.FanManualActive ? Loc.F("Manual control by NV Panel ({0}%)", NvContext.FanManualLevel) : Loc.T("Automatic control by the driver");
        _scaleMin.Text = Loc.F("Min {0}%", min);
        _scaleMax.Text = $"{max}%";

        _fanRpm.Text = t.FanRpm.ToString();
        _fanLevel.Text = $"{t.FanLevel}%";
        _fanMode.Text = t.FanIsManual ? Loc.T("Manual") : Loc.T("Auto");
        _fanMode.Foreground = t.FanIsManual ? Palette.Amber : Palette.AccentBright;
        _fanCount.Text = t.FanCount.ToString();

        _modeBadgeHost.Child = t.FanIsManual ? Ui.Badge("Current: Manual", Palette.Amber) : Ui.Badge("Current: Automatic", Palette.AccentBright);
        _controlHint.Text = NvContext.FanManualActive
            ? Loc.F("NV Panel is controlling the fans manually at {0}%. Exiting normally or clicking Restore Automatic returns to the driver default.", NvContext.FanManualLevel)
            : Loc.T("Automatic control is active. Drag the slider and click Apply Manual Speed to take over temporarily; exiting restores automatic control.");
        _applyButton.IsEnabled = !_busy;
        _autoButton.IsEnabled = !_busy && (t.FanIsManual || NvContext.FanManualActive);

        // per-fan list
        _fansPanel.Children.Clear();
        if (t.Fans.Count == 0)
        {
            var none = Ui.T("The driver did not return per-fan details; only a combined speed is available.", 12, Palette.TextTertiary);
            none.Margin = new Thickness(0, 6, 0, 6);
            _fansPanel.Children.Add(none);
        }
        else
        {
            for (int i = 0; i < t.Fans.Count; i++)
            {
                var f = t.Fans[i];
                var row = new Grid { Padding = new Thickness(0, 7, 0, 7), ColumnSpacing = 10 };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.Children.Add(new Microsoft.UI.Xaml.Shapes.Ellipse { Width = 7, Height = 7, Fill = Palette.AccentBright, VerticalAlignment = VerticalAlignment.Center });
                var name = Ui.V(1);
                name.Margin = new Thickness(2, 0, 0, 0);
                name.Children.Add(Ui.T(Loc.F("Fan #{0}", f.CoolerId + 1), 13, Palette.TextPrimary, FontWeights.SemiBold, false));
                name.Children.Add(Ui.T(Loc.F("Driver range {0}–{1}%  ·  current {2}%", f.MinLevel, f.MaxLevel, f.Level), 11.5, Palette.TextTertiary, null, false));
                Grid.SetColumn(name, 1);
                row.Children.Add(name);
                var rpm = Ui.T(f.Rpm > 0 ? $"{f.Rpm} RPM" : Loc.T("0 RPM (may be stopped)"), 13, Palette.AccentBright, FontWeights.SemiBold, false);
                Grid.SetColumn(rpm, 2);
                row.Children.Add(rpm);
                _fansPanel.Children.Add(row);
            }
        }
    }

    private static void SetBadgeText(Border badge, TextBlock text, string value, SolidColorBrush fg)
    {
        text.Text = Loc.T(value);
        text.Foreground = fg;
        badge.Child = text;
        badge.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(0x22, fg.Color.R, fg.Color.G, fg.Color.B));
        badge.BorderBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(0x50, fg.Color.R, fg.Color.G, fg.Color.B));
    }

    private void Slider_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        int value = (int)Math.Round(e.NewValue);
        _fanPercent.Text = $"{value}%";
        if (_loadingSlider) return;
        _dirty = true;
        _fanDesc.Text = Loc.T("Manual target (click Apply to take effect)");
    }

    private async void ApplyButton_Click(object sender, RoutedEventArgs e)
    {
        var api = NvContext.Api;
        if (api == null || _busy) return;
        int level = (int)Math.Round(_fanSlider.Value);
        _busy = true;
        _applyButton.IsEnabled = false;
        _autoButton.IsEnabled = false;
        var result = await Task.Run(() =>
        {
            bool ok = api.SetFanManual(level, out _, out string msg);
            return (ok, msg);
        });
        _busy = false;
        if (result.ok)
        {
            NvContext.SetFanManualState(true, level);
            _dirty = false;
            ShowInfo(Loc.F("Manual fan speed applied: {0}% (this session only)", level), InfoBarSeverity.Success);
            NvContext.Refresh();
            RefreshUi();
        }
        else
        {
            ShowInfo(Loc.F("Failed: {0}", result.msg), InfoBarSeverity.Error);
            RefreshUi();
        }
    }

    private async void AutoButton_Click(object sender, RoutedEventArgs e)
    {
        var api = NvContext.Api;
        if (api == null || _busy) return;
        _busy = true;
        _applyButton.IsEnabled = false;
        _autoButton.IsEnabled = false;
        var result = await Task.Run(() =>
        {
            bool ok = api.RestoreAutoFan(out _, out string msg);
            return (ok, msg);
        });
        _busy = false;
        if (result.ok)
        {
            NvContext.SetFanManualState(false, 0);
            _dirty = false;
            ShowInfo(result.msg, InfoBarSeverity.Success);
            NvContext.Refresh();
            RefreshUi();
        }
        else
        {
            ShowInfo(result.msg, InfoBarSeverity.Error);
            RefreshUi();
        }
    }

    private void ShowInfo(string message, InfoBarSeverity severity)
    {
        _infoBar.Severity = severity;
        _infoBar.Message = message;
        _infoBar.IsOpen = true;
    }
}
