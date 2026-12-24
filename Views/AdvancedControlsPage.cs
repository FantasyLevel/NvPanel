using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using XEllipse = Microsoft.UI.Xaml.Shapes.Ellipse;

namespace NvPanel.Views;

/// <summary>
/// Phase-1 administrator-only Advanced Controls: read-only clocks/power capability, manual fan control
/// and a temperature-based fan curve. Driver-level clock/power writes are intentionally not included yet.
/// </summary>
public sealed class AdvancedControlsPage : UserControl
{
    private static readonly int[] CurveTemps = { 40, 55, 70, 85 };
    private static readonly int[] CurveDefaults = { 30, 45, 70, 100 };

    private readonly TextBlock _fanStatus = Ui.T("—", 12, Palette.TextSecondary);
    private readonly TextBlock _fanRpm = Ui.T("—", 22, Palette.TextPrimary, FontWeights.SemiBold, false);
    private readonly TextBlock _fanTemp = Ui.T("—", 22, Palette.TextPrimary, FontWeights.SemiBold, false);
    private readonly TextBlock _fanPercent = Ui.T("50%", 34, Palette.AccentBright, FontWeights.SemiBold, false);
    private readonly Slider _fanSlider = new() { Minimum = 30, Maximum = 100, StepFrequency = 1, Value = 50, IsThumbToolTipEnabled = false };
    private readonly Button _applyFanBtn;
    private readonly Button _autoFanBtn;
    private readonly Button _curveToggleBtn;
    private readonly TextBlock _curveStatus = Ui.T("", 11.5, Palette.TextTertiary);
    private readonly List<Slider> _curveSliders = new();
    private readonly List<TextBlock> _curveValues = new();
    private readonly InfoBar _info = new() { IsOpen = false, IsClosable = false, CornerRadius = new CornerRadius(10) };

    private readonly TextBlock _coreClock = Ui.T("—", 24, Palette.TextPrimary, FontWeights.SemiBold, false);
    private readonly TextBlock _memClock = Ui.T("—", 24, Palette.TextPrimary, FontWeights.SemiBold, false);
    private readonly TextBlock _procClock = Ui.T("—", 16, Palette.TextPrimary, FontWeights.SemiBold, false);
    private readonly TextBlock _videoClock = Ui.T("—", 16, Palette.TextPrimary, FontWeights.SemiBold, false);
    private readonly TextBlock _clocksCapability = Ui.T("—", 12, Palette.TextSecondary);

    private readonly TextBlock _powerValue = Ui.T("—", 24, Palette.TextPrimary, FontWeights.SemiBold, false);
    private readonly TextBlock _powerCapability = Ui.T("第一阶段尚未接入功耗读取；不是硬件检测结论。", 12, Palette.TextSecondary);

    private readonly DispatcherTimer _curveTimer;
    private bool _curveRunning;
    private bool _busy;
    private bool _curveBusy;
    private bool _loadingSlider;

    public AdvancedControlsPage()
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

        var adminBadge = Ui.H(8);
        adminBadge.Children.Add(new XEllipse { Width = 7, Height = 7, Fill = Palette.Amber, VerticalAlignment = VerticalAlignment.Center });
        adminBadge.Children.Add(Ui.T("ADMIN · EXPERIMENTAL", 12, Palette.TextSecondary, FontWeights.SemiBold, false));
        page.Children.Add(Ui.PageHeader("高级控制", "仅在管理员权限下显示；第一阶段提供风扇控制/曲线与频率、功耗只读能力检测。", Ui.Card(adminBadge, new Thickness(10, 4, 10, 4), radius: 8)));

        // ---------- capabilities ----------
        var capStack = Ui.V(0);
        capStack.Children.Add(SectionHead("SYS", Palette.Amber, "权限与能力检测", "高级控制仅对当前运行的管理员实例生效，退出后恢复驱动默认策略。"));
        capStack.Children.Add(Ui.Divider(10, 10));
        var capGrid = new Grid { ColumnSpacing = 12, RowSpacing = 8 };
        capGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        capGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        AddCapability(capGrid, 0, "当前权限", Loc.T("管理员"), Palette.AccentBright);
        // (engine labels: 3D / framebuffer (FB) / video / bus per NVAPI dynamic pstates semantics)
        AddCapability(capGrid, 1, "风扇控制（FanCoolers）", "—", Palette.TextSecondary, out var fanCapValue);
        AddCapability(capGrid, 2, "核心 / 显存频率", "—", Palette.TextSecondary, out var clockCapValue);
        AddCapability(capGrid, 3, "功耗上限（计划第二阶段）", Loc.T("第一阶段未接入"), Palette.TextSecondary, out var powerCapValue);
        _capFan = fanCapValue;
        _capClock = clockCapValue;
        _capPower = powerCapValue;
        capStack.Children.Add(capGrid);
        page.Children.Add(Ui.Card(capStack, new Thickness(20, 16, 20, 18)));

        // ---------- fan control + curve ----------
        var fanStack = Ui.V(0);
        fanStack.Children.Add(SectionHead("FAN", Palette.AccentBright, "风扇控制与温度曲线", "复用 NVAPI FanCoolers；驱动不提供控制接口时下方控件会禁用并说明原因。"));
        fanStack.Children.Add(Ui.Divider(10, 10));
        fanStack.Children.Add(_fanStatus);

        var statRow = Ui.H(26);
        statRow.Margin = new Thickness(0, 12, 0, 0);
        statRow.Children.Add(BuildSmallStat("RPM", _fanRpm));
        statRow.Children.Add(BuildSmallStat("TEMP", _fanTemp));
        fanStack.Children.Add(statRow);

        var manualHead = Ui.H(10);
        manualHead.Margin = new Thickness(0, 14, 0, 0);
        manualHead.Children.Add(Ui.T("手动转速", 13.5, Palette.TextPrimary, FontWeights.SemiBold, false));
        _fanPercent.VerticalAlignment = VerticalAlignment.Center;
        manualHead.Children.Add(_fanPercent);
        fanStack.Children.Add(manualHead);

        _fanSlider.Margin = new Thickness(-4, 6, -4, 0);
        _fanSlider.ValueChanged += (_, e) =>
        {
            int v = (int)Math.Round(e.NewValue);
            _fanPercent.Text = $"{v}%";
        };
        fanStack.Children.Add(_fanSlider);

        var fanButtons = Ui.H(10);
        fanButtons.Margin = new Thickness(0, 10, 0, 0);
        _applyFanBtn = Ui.PrimaryButton("应用手动转速", "\uE73E");
        _applyFanBtn.Height = 36;
        _applyFanBtn.Padding = new Thickness(14, 0, 14, 0);
        _applyFanBtn.Click += ApplyManualFan_Click;
        fanButtons.Children.Add(_applyFanBtn);
        _autoFanBtn = Ui.GhostButton("恢复自动控制", "\uE7A7");
        _autoFanBtn.Height = 36;
        _autoFanBtn.Padding = new Thickness(14, 0, 14, 0);
        _autoFanBtn.Click += RestoreAutoFan_Click;
        fanButtons.Children.Add(_autoFanBtn);
        fanStack.Children.Add(fanButtons);

        fanStack.Children.Add(Ui.Divider(14, 12));
        fanStack.Children.Add(Ui.T("温度曲线", 13.5, Palette.TextPrimary, FontWeights.SemiBold, false));
        var curveNote = Ui.T("按当前 GPU 温度在下列节点之间线性插值，每 2 秒写入一次手动转速；温度达到 85°C 会立即恢复自动控制。曲线不会保存，退出后恢复驱动默认。", 11.5, Palette.TextTertiary);
        curveNote.Margin = new Thickness(0, 2, 0, 0);
        fanStack.Children.Add(curveNote);

        var curveGrid = new Grid { ColumnSpacing = 10, RowSpacing = 4, Margin = new Thickness(0, 10, 0, 0) };
        curveGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(58) });
        curveGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        curveGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
        for (int i = 0; i < CurveTemps.Length; i++)
        {
            curveGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var tempLabel = Ui.T($"{CurveTemps[i]}°C", 12.5, Palette.TextSecondary, FontWeights.SemiBold, false);
            tempLabel.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetRow(tempLabel, i);
            Grid.SetColumn(tempLabel, 0);
            curveGrid.Children.Add(tempLabel);

            int idx = i;
            var slider = new Slider
            {
                Minimum = 30,
                Maximum = 100,
                StepFrequency = 1,
                Value = CurveDefaults[i],
                IsThumbToolTipEnabled = false,
                Margin = new Thickness(0, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
            };
            var valueText = Ui.T($"{CurveDefaults[i]}%", 12.5, Palette.TextPrimary, FontWeights.SemiBold, false);
            valueText.HorizontalAlignment = HorizontalAlignment.Right;
            slider.ValueChanged += (_, e) =>
            {
                int v = (int)Math.Round(e.NewValue);
                valueText.Text = $"{v}%";
                if (_curveRunning) UpdateCurveStatusPreview();
            };
            Grid.SetRow(slider, i);
            Grid.SetColumn(slider, 1);
            curveGrid.Children.Add(slider);
            Grid.SetRow(valueText, i);
            Grid.SetColumn(valueText, 2);
            curveGrid.Children.Add(valueText);
            _curveSliders.Add(slider);
            _curveValues.Add(valueText);
        }
        fanStack.Children.Add(curveGrid);

        var curveActions = Ui.H(10);
        curveActions.Margin = new Thickness(0, 12, 0, 0);
        _curveToggleBtn = Ui.GhostButton("启用风扇曲线", "\uE9D9");
        _curveToggleBtn.Height = 36;
        _curveToggleBtn.Padding = new Thickness(14, 0, 14, 0);
        _curveToggleBtn.Click += ToggleCurve_Click;
        curveActions.Children.Add(_curveToggleBtn);
        _curveStatus.VerticalAlignment = VerticalAlignment.Center;
        curveActions.Children.Add(_curveStatus);
        fanStack.Children.Add(curveActions);
        fanStack.Children.Add(_info);
        page.Children.Add(Ui.Card(fanStack, new Thickness(20, 16, 20, 18)));

        // ---------- clocks (read-only) ----------
        var clockStack = Ui.V(0);
        clockStack.Children.Add(SectionHead("CLK", Palette.Purple, "频率（只读）", "第一阶段仅显示当前核心 / 显存频率与能力检测；第二阶段将在支持的显卡上开放偏移写入。"));
        clockStack.Children.Add(Ui.Divider(10, 10));
        clockStack.Children.Add(_clocksCapability);
        var clockGrid = new Grid { ColumnSpacing = 14, RowSpacing = 10, Margin = new Thickness(0, 12, 0, 0) };
        clockGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        clockGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        clockGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        clockGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var coreBox = BuildReadonlyStat("核心频率", _coreClock);
        Grid.SetRow(coreBox, 0); Grid.SetColumn(coreBox, 0); clockGrid.Children.Add(coreBox);
        var memBox = BuildReadonlyStat("显存频率", _memClock);
        Grid.SetRow(memBox, 0); Grid.SetColumn(memBox, 1); clockGrid.Children.Add(memBox);
        var procBox = BuildReadonlyStat("处理器频率", _procClock);
        Grid.SetRow(procBox, 1); Grid.SetColumn(procBox, 0); clockGrid.Children.Add(procBox);
        var videoBox = BuildReadonlyStat("视频引擎频率（NVENC/NVDEC）", _videoClock);
        Grid.SetRow(videoBox, 1); Grid.SetColumn(videoBox, 1); clockGrid.Children.Add(videoBox);
        clockStack.Children.Add(clockGrid);
        page.Children.Add(Ui.Card(clockStack, new Thickness(20, 16, 20, 18)));

        // ---------- power (read-only capability) ----------
        var powerStack = Ui.V(0);
        powerStack.Children.Add(SectionHead("PWR", Palette.Amber, "功耗上限（计划第二阶段）", "第一阶段尚未接入功耗策略读取/写入；计划在第二阶段于支持的显卡（如 RTX 5060）上实测接入。"));
        powerStack.Children.Add(Ui.Divider(10, 10));
        var powerRow = new Grid();
        powerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        powerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var powerTexts = Ui.V(2);
        powerTexts.Children.Add(Ui.T("Power Limit", 13.5, Palette.TextPrimary, FontWeights.SemiBold, false));
        powerTexts.Children.Add(_powerCapability);
        powerRow.Children.Add(powerTexts);
        Grid.SetColumn(_powerValue, 1);
        powerRow.Children.Add(_powerValue);
        powerStack.Children.Add(powerRow);
        page.Children.Add(Ui.Card(powerStack, new Thickness(20, 16, 20, 18)));

        // ---------- safety note ----------
        var safety = Ui.T("安全说明：高级控制仅在管理员权限下可用；退出程序、撤销管理员授权或关闭“高级菜单”后会停止风扇曲线并恢复驱动默认风扇策略。频率偏移与功耗写入（第二阶段）尚未实现。", 11.5, Palette.TextTertiary);
        page.Children.Add(safety);
        Content = root;

        _curveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2000) };
        _curveTimer.Tick += async (_, _) => await ApplyCurveStepAsync();

        NvContext.Updated += OnUpdated;
        NvContext.FanAutoRestored += OnFanAutoRestored;
        Loaded += (_, _) =>
        {
            NvContext.Updated -= OnUpdated;
            NvContext.Updated += OnUpdated;
            NvContext.FanAutoRestored -= OnFanAutoRestored;
            NvContext.FanAutoRestored += OnFanAutoRestored;
            UpdateUi();
        };
        Unloaded += (_, _) =>
        {
            NvContext.Updated -= OnUpdated;
            NvContext.FanAutoRestored -= OnFanAutoRestored;
            StopAdvancedControls();
        };
        UpdateUi();
    }

    private TextBlock _capFan = null!;
    private TextBlock _capClock = null!;
    private TextBlock _capPower = null!;

    private static Grid SectionHead(string tile, SolidColorBrush accent, string title, string subtitle)
    {
        var head = Ui.H(10);
        head.Children.Add(Ui.IconTile(tile, accent, 32, 32, 9.5));
        var texts = Ui.V(1);
        texts.Children.Add(Ui.T(title, 15, Palette.TextPrimary, FontWeights.SemiBold, false));
        texts.Children.Add(Ui.T(subtitle, 11.5, Palette.TextTertiary, false));
        head.Children.Add(texts);
        var grid = new Grid();
        grid.Children.Add(head);
        return grid;
    }

    private static void AddCapability(Grid grid, int row, string label, string value, SolidColorBrush valueColor)
        => AddCapability(grid, row, label, value, valueColor, out _);

    private static void AddCapability(Grid grid, int row, string label, string value, SolidColorBrush valueColor, out TextBlock valueText)
    {
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var name = Ui.T(label, 12.5, Palette.TextSecondary, null, false);
        Grid.SetRow(name, row);
        Grid.SetColumn(name, 0);
        grid.Children.Add(name);
        valueText = Ui.T(value, 12.5, valueColor, FontWeights.SemiBold, false);
        valueText.HorizontalAlignment = HorizontalAlignment.Right;
        Grid.SetRow(valueText, row);
        Grid.SetColumn(valueText, 1);
        grid.Children.Add(valueText);
    }

    private static Border BuildSmallStat(string label, TextBlock value)
    {
        var stack = Ui.V(2);
        stack.Children.Add(Ui.T(label, 11, Palette.TextTertiary, null, false));
        stack.Children.Add(value);
        return Ui.Card(stack, new Thickness(16, 10, 16, 10), radius: 10);
    }

    private static Border BuildReadonlyStat(string label, TextBlock value)
    {
        var stack = Ui.V(3);
        stack.Children.Add(Ui.T(label, 12, Palette.TextSecondary, FontWeights.SemiBold, false));
        stack.Children.Add(value);
        return Ui.Card(stack, new Thickness(16, 12, 16, 12), radius: 10);
    }

    public void OnActivated() => UpdateUi();

    /// <summary>Stops the fan curve and restores the driver's automatic fan policy (best effort).</summary>
    public void StopAdvancedControls()
    {
        _curveTimer?.Stop();
        _curveRunning = false;
        try
        {
            var api = NvContext.Api;
            if (api != null && (NvContext.FanManualActive || NvContext.Telemetry.FanIsManual))
            {
                if (api.RestoreAutoFan(out _, out _))
                    NvContext.SetFanManualState(false, 0);
            }
        }
        catch { }
    }

    private void OnUpdated() => UpdateUi();

    private void OnFanAutoRestored(string message)
    {
        if (_curveRunning)
        {
            _curveTimer.Stop();
            _curveRunning = false;
        }
        ShowInfo(message, InfoBarSeverity.Warning);
        UpdateUi();
    }

    private void ShowInfo(string message, InfoBarSeverity severity)
    {
        _info.Severity = severity;
        _info.Message = message;
        _info.IsOpen = true;
    }

    private void UpdateUi()
    {
        var api = NvContext.Api;
        var t = NvContext.Telemetry;
        bool canControl = api != null && t.CanControlFan;

        _capFan.Text = canControl ? Loc.T("可用") : Loc.T("不支持");
        _capFan.Foreground = canControl ? Palette.AccentBright : Palette.TextSecondary;
        _capClock.Text = t.HasClocks ? Loc.T("只读可用") : Loc.T("不支持");
        _capClock.Foreground = t.HasClocks ? Palette.AccentBright : Palette.TextSecondary;
        _capPower.Text = Loc.T("第一阶段未接入");

        _fanRpm.Text = t.HasFan ? $"{t.FanRpm} RPM" : "—";
        _fanTemp.Text = t.HasTemperature ? $"{t.TemperatureC} °C" : "—";

        if (!canControl)
        {
            string backend = t.FanBackend.Length > 0 ? $" ({t.FanBackend})" : "";
            _fanStatus.Text = api == null
                ? Loc.F("NVAPI 初始化失败：{0}", NvContext.Error ?? Loc.T("未知错误"))
                : Loc.T("当前显卡 / 驱动不提供风扇控制接口（FanCoolers），无法应用手动转速或风扇曲线。");
            _fanStatus.Foreground = Palette.TextSecondary;
        }
        else if (_curveRunning)
        {
            _fanStatus.Text = Loc.T("风扇曲线运行中：按当前温度每 2 秒更新一次转速；点击“停止风扇曲线”或退出程序恢复自动控制。");
            _fanStatus.Foreground = Palette.AccentBright;
        }
        else if (NvContext.FanManualActive)
        {
            _fanStatus.Text = Loc.F("本程序已接管风扇：手动 {0}%。正常退出 NV Panel 或点击“恢复自动控制”会恢复驱动默认策略。", NvContext.FanManualLevel);
            _fanStatus.Foreground = Palette.AccentBright;
        }
        else
        {
            _fanStatus.Text = Loc.T("当前为自动控制。可应用手动转速或启用温度曲线；退出程序时会自动恢复。");
            _fanStatus.Foreground = Palette.TextSecondary;
        }

        if (t.CanControlFan)
        {
            double min = Math.Max(30, t.FanMinLevel > 0 ? t.FanMinLevel : 30);
            double max = t.FanMaxLevel > 0 ? t.FanMaxLevel : 100;
            if (min > max) min = max;
            if (!_loadingSlider)
            {
                _loadingSlider = true;
                _fanSlider.Minimum = min;
                _fanSlider.Maximum = max;
                _fanSlider.Value = Math.Clamp(_fanSlider.Value, min, max);
                foreach (var s in _curveSliders) { s.Minimum = min; s.Maximum = max; s.Value = Math.Clamp(s.Value, min, max); }
                _loadingSlider = false;
            }
        }

        _fanSlider.IsEnabled = canControl && !_curveRunning && !_busy;
        _applyFanBtn.IsEnabled = canControl && !_curveRunning && !_busy;
        _autoFanBtn.IsEnabled = canControl && !_busy && (t.FanIsManual || NvContext.FanManualActive || _curveRunning);
        _curveToggleBtn.IsEnabled = canControl && !_busy && !_curveBusy;
        _curveToggleBtn.Content = BuildButtonContent(_curveRunning ? "停止风扇曲线" : "启用风扇曲线", _curveRunning ? "\uE71A" : "\uE9D9", _curveRunning ? Palette.AccentBright : Palette.TextPrimary);
        foreach (var s in _curveSliders) s.IsEnabled = canControl && !_curveBusy;
        if (_curveRunning) UpdateCurveStatusPreview();
        else _curveStatus.Text = "";

        // read-only clocks
        _clocksCapability.Text = t.HasClocks
            ? Loc.T("当前显卡 / 驱动支持读取频率；偏移写入将在第二阶段按能力检测开放。")
            : Loc.T("当前显卡 / 驱动未提供频率信息。");
        _clocksCapability.Foreground = t.HasClocks ? Palette.TextSecondary : Palette.TextTertiary;
        _coreClock.Text = t.HasClocks ? $"{t.CoreClockMHz} MHz" : "—";
        _memClock.Text = t.HasClocks ? $"{t.MemoryClockMHz} MHz" : "—";
        _procClock.Text = t.HasClocks && t.ProcessorClockMHz > 0 ? $"{t.ProcessorClockMHz} MHz" : "—";
        _videoClock.Text = t.HasVideoClock && t.VideoClockMHz > 0 ? $"{t.VideoClockMHz} MHz" : Loc.T("驱动未报告");

        // read-only power capability
        _powerValue.Text = "—";
        _powerCapability.Text = Loc.T("第一阶段尚未接入功耗读取/写入；第二阶段将在支持的显卡上实测（如 RTX 5060）。");
    }

    private static StackPanel BuildButtonContent(string text, string glyph, SolidColorBrush fg)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7 };
        panel.Children.Add(Ui.Icon(glyph, 12, fg));
        panel.Children.Add(Ui.T(text, 12.5, fg, FontWeights.SemiBold, false));
        return panel;
    }

    private int CurveTarget(int temp)
    {
        int[] speeds = new int[CurveSliders];
        for (int i = 0; i < CurveSliders; i++) speeds[i] = (int)Math.Round(_curveSliders[i].Value);
        if (temp <= CurveTemps[0]) return speeds[0];
        for (int i = 1; i < CurveTemps.Length; i++)
        {
            if (temp <= CurveTemps[i])
            {
                double ratio = (double)(temp - CurveTemps[i - 1]) / (CurveTemps[i] - CurveTemps[i - 1]);
                return (int)Math.Round(speeds[i - 1] + (speeds[i] - speeds[i - 1]) * ratio);
            }
        }
        return speeds[^1];
    }

    private int CurveSliders => _curveSliders.Count;

    private void UpdateCurveStatusPreview()
    {
        int temp = NvContext.Telemetry.TemperatureC;
        int target = CurveTarget(temp);
        _curveStatus.Text = Loc.F("当前 {0}°C → 目标 {1}%", temp, target);
    }

    private async void ApplyManualFan_Click(object sender, RoutedEventArgs e)
    {
        var api = NvContext.Api;
        if (api == null || _busy) return;
        if (_curveRunning) { _curveTimer.Stop(); _curveRunning = false; }
        int level = (int)Math.Round(_fanSlider.Value);
        _busy = true;
        UpdateUi();
        var result = await Task.Run(() =>
        {
            bool ok = api.SetFanManual(level, out _, out string msg);
            return (ok, msg);
        });
        _busy = false;
        if (result.ok)
        {
            NvContext.SetFanManualState(true, level);
            ShowInfo(Loc.F("已应用手动风扇转速：{0}%（仅在本次运行期间生效）", level), InfoBarSeverity.Success);
            NvContext.Refresh();
        }
        else ShowInfo(Loc.F("设置失败：{0}", result.msg), InfoBarSeverity.Error);
        UpdateUi();
    }

    private async void RestoreAutoFan_Click(object sender, RoutedEventArgs e)
    {
        var api = NvContext.Api;
        if (api == null || _busy) return;
        await RestoreAutoInternalAsync();
    }

    private async Task RestoreAutoInternalAsync()
    {
        var api = NvContext.Api;
        if (api == null || _busy) return;
        _curveTimer.Stop();
        _curveRunning = false;
        _busy = true;
        UpdateUi();
        var result = await Task.Run(() =>
        {
            bool ok = api.RestoreAutoFan(out _, out string msg);
            return (ok, msg);
        });
        _busy = false;
        if (result.ok)
        {
            NvContext.SetFanManualState(false, 0);
            ShowInfo(result.msg, InfoBarSeverity.Success);
            NvContext.Refresh();
        }
        else ShowInfo(Loc.F("设置失败：{0}", result.msg), InfoBarSeverity.Error);
        UpdateUi();
    }

    private async void ToggleCurve_Click(object sender, RoutedEventArgs e)
    {
        if (_curveRunning)
        {
            await RestoreAutoInternalAsync();
            ShowInfo(Loc.T("风扇曲线已停止，已恢复自动控制。"), InfoBarSeverity.Success);
            return;
        }
        var api = NvContext.Api;
        if (api == null || _busy || !NvContext.Telemetry.CanControlFan) return;
        _curveRunning = true;
        bool ok = await ApplyCurveStepAsync();
        if (!ok)
        {
            _curveRunning = false;
            UpdateUi();
            return;
        }
        _curveTimer.Start();
        ShowInfo(Loc.T("风扇曲线已启用；退出程序或达到 85°C 会恢复自动控制。"), InfoBarSeverity.Success);
        UpdateUi();
    }

    private async Task<bool> ApplyCurveStepAsync()
    {
        var api = NvContext.Api;
        if (!_curveRunning || api == null || _curveBusy) return _curveRunning;
        var t = NvContext.Telemetry;
        if (!t.HasTemperature)
        {
            ShowInfo(Loc.T("无法读取 GPU 温度，风扇曲线已停止并恢复自动控制。"), InfoBarSeverity.Warning);
            await RestoreAutoInternalAsync();
            return false;
        }
        if (t.TemperatureC >= NvContext.FanWatchdogTemperatureC)
        {
            ShowInfo(Loc.F("GPU 温度达到 {0}°C，风扇曲线已停止并恢复自动控制。", t.TemperatureC), InfoBarSeverity.Warning);
            await RestoreAutoInternalAsync();
            return false;
        }
        int target = CurveTarget(t.TemperatureC);
        if (t.FanMinLevel > 0) target = Math.Max(target, t.FanMinLevel);
        if (t.FanMaxLevel > 0) target = Math.Min(target, t.FanMaxLevel);
        _curveBusy = true;
        try
        {
            var result = await Task.Run(() =>
            {
                bool ok = api.SetFanManual(target, out _, out string msg);
                return (ok, msg);
            });
            if (!result.ok)
            {
                ShowInfo(Loc.F("风扇曲线设置失败：{0}", result.msg), InfoBarSeverity.Error);
                _curveTimer.Stop();
                _curveRunning = false;
                UpdateUi();
                return false;
            }
            NvContext.SetFanManualState(true, target);
            _curveStatus.Text = Loc.F("当前 {0}°C → 目标 {1}%", t.TemperatureC, target);
            return true;
        }
        finally
        {
            _curveBusy = false;
        }
    }
}
