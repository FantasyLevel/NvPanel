using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using NvPanel.Core;
using Windows.UI;

namespace NvPanel.Views;

public sealed class FanPage : UserControl
{
    private readonly Border _headerBadge = Ui.Badge("检测中", Palette.TextSecondary);
    private readonly TextBlock _headerBadgeText = Ui.T("检测中", 11.5, Palette.TextSecondary, FontWeights.SemiBold, false);

    private readonly Border _unsupportedCard;
    private readonly TextBlock _unsupportedTitle = Ui.T("当前显卡 / 驱动不支持风扇控制", 17, Palette.TextPrimary, FontWeights.SemiBold);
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
    private readonly TextBlock _scaleMin = Ui.T("最低 30%", 11.5, Palette.TextTertiary, null, false);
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

        page.Children.Add(Ui.PageHeader("风扇", "实时风扇转速与手动控制；只对驱动实际开放风扇接口的显卡生效", _headerBadge));

        // ---------- unsupported card ----------
        var unHead = Ui.H(12);
        var unTile = FanIconTile(Palette.TextSecondary, 44, 22);
        unHead.Children.Add(unTile);
        unHead.Children.Add(_unsupportedTitle);
        var unStack = Ui.V(8);
        unStack.Children.Add(unHead);
        unStack.Children.Add(_unsupportedDetail);
        unStack.Children.Add(_unsupportedDetect);
        var unNote = Ui.T("这在笔记本上非常常见：风扇由主板 EC（嵌入式控制器）管理，NVAPI 只暴露温度，不提供转速或手动控制。\n本页会自动检测：一旦驱动返回风扇转速或控制接口，下面的控制面板就会启用，无需修改设置。", 12, Palette.TextTertiary);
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
        stats.Children.Add(StatCard(0, "RPM", Palette.AccentBright, "当前转速", _fanRpm, "RPM"));
        stats.Children.Add(StatCard(1, "PWM", Palette.Blue, "当前档位", _fanLevel, "%"));
        stats.Children.Add(StatCard(2, "MODE", Palette.Amber, "控制模式", _fanMode, ""));
        stats.Children.Add(StatCard(3, "FAN", Palette.Purple, "风扇数量", _fanCount, "个"));
        supported.Children.Add(stats);

        // control card
        _applyButton = Ui.PrimaryButton("应用手动转速", "\uE73E");
        _applyButton.Click += ApplyButton_Click;
        _autoButton = Ui.GhostButton("恢复自动控制", "\uE777");
        _autoButton.Click += AutoButton_Click;
        _fanSlider.ValueChanged += Slider_ValueChanged;

        var controlStack = Ui.V(0);
        var controlHead = new Grid();
        controlHead.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        controlHead.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var headTexts = Ui.V(2);
        headTexts.Children.Add(Ui.T("风扇控制", 15, Palette.TextPrimary, FontWeights.SemiBold, false));
        headTexts.Children.Add(Ui.T("手动设定所有风扇的目标转速百分比", 11.5, Palette.TextTertiary, false));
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
        detailStack.Children.Add(Ui.T("风扇明细", 15, Palette.TextPrimary, FontWeights.SemiBold, false));
        detailStack.Children.Add(Ui.Divider(10, 4));
        detailStack.Children.Add(_fansPanel);
        supported.Children.Add(Ui.Card(detailStack, new Thickness(20, 16, 20, 12)));

        var safety = Ui.V(6);
        var safetyHead = Ui.H(8);
        safetyHead.Children.Add(Ui.Icon("\uE7BA", 14, Palette.Amber));
        safetyHead.Children.Add(Ui.T("风扇控制的安全机制", 13.5, Palette.TextPrimary, FontWeights.SemiBold, false));
        safety.Children.Add(safetyHead);
        safety.Children.Add(Ui.T("· 手动档位最低限制为 30%（若驱动要求更高则取驱动下限），避免低转速导致过热。\n· 手动风扇仅在本次 NV Panel 运行期间生效；正常退出程序或点击“恢复自动控制”时，会恢复驱动默认风扇策略。\n· 当 GPU 温度达到 85°C 时，看门狗会自动恢复自动风扇控制，并在本页提示。\n· 如果程序被任务管理器强制结束或崩溃，驱动可能保留手动设置；此时重新打开 NV Panel 点击“恢复自动控制”，或重启电脑即可恢复。", 12, Palette.TextSecondary));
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
            t.FanBackend.Length > 0 ? t.FanBackend : (api == null ? "NVAPI 不可用" : "未检测到风扇"),
            t.FanBackend.Length > 0 ? Palette.AccentBright : Palette.TextSecondary);

        _unsupportedCard.SetVisible(!canControl);
        _supportedPanel.SetVisible(canControl);

        if (!canControl)
        {
            _unsupportedTitle.Text = t.HasFan ? Loc.T("当前驱动只允许读取风扇转速") : Loc.T("当前显卡 / 驱动不支持风扇控制");
            _unsupportedDetail.Text = api == null
                ? Loc.F("NVAPI 初始化失败：{0}", NvContext.Error ?? Loc.T("未知错误"))
                : t.HasFan
                    ? Loc.F("已检测到风扇转速来源：{0}，当前 {1} RPM，但驱动没有开放手动转速控制接口（NVAPI FanCoolers GetControl / SetControl 不可用）。", t.FanBackend, t.FanRpm)
                    : Loc.T("NVAPI 没有返回风扇转速，也没有开放风扇控制接口。");
            _unsupportedDetect.Text = api == null
                ? ""
                : Loc.F("能力检测：转速读取 {0}  ·  控制接口 {1}  ·  NVIDIA FanCoolers {2} 个风扇",
                    t.HasFan ? Loc.F("可用（{0} RPM）", t.FanRpm) : Loc.T("不可用"),
                    t.CanControlFan ? Loc.T("可用") : Loc.T("不可用"),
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
        _fanDesc.Text = NvContext.FanManualActive ? Loc.T("手动设定值（未应用更改）") : _dirty ? Loc.T("手动设定值（点击“应用手动转速”生效）") : Loc.T("当前风扇目标档位");
        if (!_dirty) _fanDesc.Text = NvContext.FanManualActive ? Loc.F("本程序手动控制中（{0}%）", NvContext.FanManualLevel) : Loc.T("当前由驱动自动控制");
        _scaleMin.Text = Loc.F("最低 {0}%", min);
        _scaleMax.Text = $"{max}%";

        _fanRpm.Text = t.FanRpm.ToString();
        _fanLevel.Text = $"{t.FanLevel}%";
        _fanMode.Text = t.FanIsManual ? Loc.T("手动") : Loc.T("自动");
        _fanMode.Foreground = t.FanIsManual ? Palette.Amber : Palette.AccentBright;
        _fanCount.Text = t.FanCount.ToString();

        _modeBadgeHost.Child = t.FanIsManual ? Ui.Badge("当前：手动控制", Palette.Amber) : Ui.Badge("当前：自动控制", Palette.AccentBright);
        _controlHint.Text = NvContext.FanManualActive
            ? Loc.F("本程序已接管风扇：手动 {0}%。正常退出 NV Panel 或点击“恢复自动控制”会恢复驱动默认策略。", NvContext.FanManualLevel)
            : Loc.T("当前为自动控制。拖动滑块并点击“应用手动转速”可临时接管风扇；退出程序时会自动恢复。");
        _applyButton.IsEnabled = !_busy;
        _autoButton.IsEnabled = !_busy && (t.FanIsManual || NvContext.FanManualActive);

        // per-fan list
        _fansPanel.Children.Clear();
        if (t.Fans.Count == 0)
        {
            var none = Ui.T("驱动没有返回逐风扇明细，仅提供汇总转速。", 12, Palette.TextTertiary);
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
                name.Children.Add(Ui.T(Loc.F("风扇 #{0}", f.CoolerId + 1), 13, Palette.TextPrimary, FontWeights.SemiBold, false));
                name.Children.Add(Ui.T(Loc.F("驱动档位范围 {0}–{1}%  ·  当前 {2}%", f.MinLevel, f.MaxLevel, f.Level), 11.5, Palette.TextTertiary, null, false));
                Grid.SetColumn(name, 1);
                row.Children.Add(name);
                var rpm = Ui.T(f.Rpm > 0 ? $"{f.Rpm} RPM" : Loc.T("0 RPM（可能停转）"), 13, Palette.AccentBright, FontWeights.SemiBold, false);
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
        _fanDesc.Text = Loc.T("手动设定值（点击“应用手动转速”生效）");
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
            ShowInfo(Loc.F("已应用手动风扇转速：{0}%（仅在本次运行期间生效）", level), InfoBarSeverity.Success);
            NvContext.Refresh();
            RefreshUi();
        }
        else
        {
            ShowInfo(Loc.F("设置失败：{0}", result.msg), InfoBarSeverity.Error);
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
