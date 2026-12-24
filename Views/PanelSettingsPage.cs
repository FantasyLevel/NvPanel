using Microsoft.UI.Input;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.UI;
using XEllipse = Microsoft.UI.Xaml.Shapes.Ellipse;
using XPath = Microsoft.UI.Xaml.Shapes.Path;

namespace NvPanel.Views;

/// <summary>Panel preferences: language and which pages / Overview components are shown.</summary>
public sealed class PanelSettingsPage : UserControl
{
    public PanelSettingsPage()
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

        var cfg = AppSettings.Current;
        AppSettings.UpdatesSettingChanged += OnUpdatesSettingChanged;
        AppSettings.MiniMonitorChanged += OnMiniMonitorSettingChanged;
        Unloaded += (_, _) =>
        {
            AppSettings.UpdatesSettingChanged -= OnUpdatesSettingChanged;
            AppSettings.MiniMonitorChanged -= OnMiniMonitorSettingChanged;
        };
        page.Children.Add(Ui.PageHeader("面板设置", "自定义主题与配色、界面语言、显示的页面与概览组件，修改会立即生效并自动保存", Ui.Badge("v" + AppVersion.Display, Palette.AccentBright)));

        // ---------- appearance: theme + accent colour ----------
        page.Children.Add(BuildAppearanceCard(cfg));

        // ---------- language ----------
        var langStack = Ui.V(0);
        langStack.Children.Add(SectionHead("LANG", Palette.AccentBright, "界面语言", "选择界面显示语言"));
        langStack.Children.Add(Ui.T("更改后界面会立即重建并应用新语言，布局会随文字长度自动调整。", 12, Palette.TextTertiary));
        var langRow = Ui.H(12);
        langRow.Margin = new Thickness(0, 14, 0, 0);
        langRow.Children.Add(LanguageButton("zh-CN", Loc.T("简体中文"), Loc.T("中文（简体）"), cfg.Language == "zh-CN"));
        langRow.Children.Add(LanguageButton("en-US", "English", Loc.T("English (United States)"), cfg.Language == "en-US"));
        langStack.Children.Add(langRow);
        page.Children.Add(Ui.Card(langStack, new Thickness(20, 16, 20, 18)));

        // ---------- visible pages ----------
        var pagesStack = Ui.V(0);
        pagesStack.Children.Add(SectionHead("PAGE", Palette.Blue, "显示的页面", "选择在侧边栏中显示的页面；概览和面板设置始终显示。"));
        pagesStack.Children.Add(Ui.Divider(8, 0));
        pagesStack.Children.Add(ToggleRow("ShowDisplayPage", "DISP", "显示页面", "分辨率、刷新率与数字振动", cfg.ShowDisplayPage, false));
        pagesStack.Children.Add(ToggleRow("Show3DPage", "3D", "3D 设置页面", "全局与按程序的 DRS 设置", cfg.Show3DPage, false));
        pagesStack.Children.Add(ToggleRow("ShowFanPage", "FAN", "风扇页面", "风扇转速与手动控制", cfg.ShowFanPage, false));
        pagesStack.Children.Add(ToggleRow("ShowDriverPage", "INFO", "驱动程序页面", "硬件信息与 NVAPI 能力检测", cfg.ShowDriverPage, true));
        page.Children.Add(Ui.Card(pagesStack, new Thickness(20, 16, 20, 6)));

        // ---------- overview components ----------
        var overviewStack = Ui.V(0);
        overviewStack.Children.Add(SectionHead("HOME", Palette.Purple, "概览页组件", "选择概览页中显示的内容。"));
        overviewStack.Children.Add(Ui.Divider(8, 0));
        overviewStack.Children.Add(ToggleRow("ShowOverviewStats", "GPU", "统计卡片", "GPU 占用、显存、核心与显存频率", cfg.ShowOverviewStats, false));
        overviewStack.Children.Add(ToggleRow("ShowDisplayCard", "16:9", "当前显示卡片", "当前分辨率、刷新率与数字振动", cfg.ShowDisplayCard, false));
        overviewStack.Children.Add(ToggleRow("ShowQuickActions", "⚡", "快捷操作卡片", "调整 3D 设置、恢复默认等快捷入口", cfg.ShowQuickActions, true));
        page.Children.Add(Ui.Card(overviewStack, new Thickness(20, 16, 20, 6)));

        // ---------- monitoring speed + elevation ----------
        page.Children.Add(BuildMonitoringCard());

        // ---------- updates + startup ----------
        page.Children.Add(BuildUpdatesCard(cfg));

        // ---------- admin-only advanced menu gate ----------
        if (Elevation.IsAdministrator()) page.Children.Add(BuildAdvancedGateCard(cfg));

        // ---------- data / reset ----------
        var dataStack = Ui.V(0);
        dataStack.Children.Add(SectionHead("CFG", Palette.Amber, "数据与恢复", "设置保存在当前用户目录："));
        var pathText = new TextBlock
        {
            Text = AppSettings.SettingsFilePath,
            FontFamily = new FontFamily("Consolas"),
            FontSize = 12,
            Foreground = Palette.TextSecondary,
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = true,
            Margin = new Thickness(0, 2, 0, 10),
        };
        dataStack.Children.Add(pathText);
        dataStack.Children.Add(Ui.T("外观与语言设置会立即保存；3D 设置和数字振动不在此文件中，它们由 NVIDIA 驱动保存。", 12, Palette.TextTertiary));
        var resetBtn = Ui.GhostButton("恢复默认设置", "\uE777");
        resetBtn.Margin = new Thickness(0, 14, 0, 0);
        resetBtn.Click += (_, _) => AppSettings.ResetToDefaults();
        dataStack.Children.Add(resetBtn);
        var resetNote = Ui.T("将语言恢复为英语（默认）、默认深色主题、彩色配置（NVIDIA 绿）、正常采样速度（1s/次），并重新显示所有页面与概览组件。", 12, Palette.TextTertiary);
        resetNote.Margin = new Thickness(0, 8, 0, 0);
        dataStack.Children.Add(resetNote);
        page.Children.Add(Ui.Card(dataStack, new Thickness(20, 16, 20, 18)));

        Content = root;
    }

    private static readonly (string Key, string Label)[] SpeedOptions =
    {
        ("slow", "慢速（2s/次）"), ("normal", "正常（1s/次）"), ("fast", "快速（0.5s/次）"),
    };

    private readonly Dictionary<string, Button> _speedButtons = new();
    private InfoBar? _adminInfo;
    private ToggleSwitch? _autoUpdateToggle;
    private ToggleSwitch? _miniMonitorToggle;
    private TextBlock? _ignoredVersionText;
    private Button? _stableChannelButton;
    private Button? _previewChannelButton;
    private InfoBar? _updatesInfo;
    private bool _syncingUpdateToggle;
    private bool _syncingMiniToggle;

    private static readonly (string Hex, string Name)[] AccentPresets =
    {
        ("#76B900", "NVIDIA 绿"), ("#3B82F6", "蓝色"), ("#8B5CF6", "紫色"), ("#EC4899", "粉色"),
        ("#EF4444", "红色"), ("#F97316", "橙色"), ("#14B8A6", "青色"), ("#64748B", "石板灰"),
    };

    private Border BuildAppearanceCard(AppSettings cfg)
    {
        var stack = Ui.V(0);
        stack.Children.Add(SectionHead("THEME", Palette.AccentBright, "主题与颜色", "选择浅色/深色模式，并用预设色块或色环自定义主题色。"));

        // Auto / Light / Dark
        var modeRow = Ui.H(10);
        modeRow.Margin = new Thickness(0, 14, 0, 0);
        modeRow.Children.Add(ThemeModeButton("auto", "自动", cfg.ThemeMode == "auto"));
        modeRow.Children.Add(ThemeModeButton("light", "浅色", cfg.ThemeMode == "light"));
        modeRow.Children.Add(ThemeModeButton("dark", "深色", cfg.ThemeMode == "dark"));
        stack.Children.Add(modeRow);
        var modeNote = Ui.T("自动：跟随 Windows 的浅色 / 深色设置；切换后立即生效。", 11.5, Palette.TextTertiary);
        modeNote.Margin = new Thickness(0, 8, 0, 0);
        stack.Children.Add(modeNote);

        stack.Children.Add(Ui.Divider(12, 10));

        // Colourful palette + accent presets
        stack.Children.Add(Ui.T("主题色与配色", 13, Palette.TextPrimary, FontWeights.SemiBold, false));
        stack.Children.Add(Ui.T("“彩色配置”保留蓝 / 橙 / 紫等分类色；选择任意颜色（包括 NVIDIA 绿）则整个界面统一使用该颜色。", 11.5, Palette.TextTertiary));

        var swatchRow = Ui.H(10);
        swatchRow.Margin = new Thickness(0, 12, 0, 0);
        swatchRow.Children.Add(ColorfulButton(cfg));
        string currentHex = cfg.AccentColor.ToUpperInvariant();
        string currentName = Loc.T("自定义");
        foreach (var preset in AccentPresets)
        {
            bool selected = !cfg.ColorfulPalette && string.Equals(preset.Hex, currentHex, StringComparison.OrdinalIgnoreCase);
            if (selected) currentName = Loc.T(preset.Name);
            swatchRow.Children.Add(ColorSwatch(preset.Hex, preset.Name, selected));
        }
        var customBtn = Ui.GhostButton("自定义颜色…", "\uE790");
        customBtn.Height = 34;
        customBtn.Padding = new Thickness(12, 0, 12, 0);
        customBtn.Margin = new Thickness(6, 0, 0, 0);
        customBtn.VerticalAlignment = VerticalAlignment.Center;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(customBtn, "CustomColorButton");
        customBtn.Click += CustomColor_Click;
        swatchRow.Children.Add(customBtn);
        stack.Children.Add(swatchRow);

        var currentText = Ui.T(cfg.ColorfulPalette
            ? Loc.T("当前配色：彩色配置（蓝 / 橙 / 紫分类色 + NVIDIA 绿）")
            : Loc.F("当前主题色：{0}（{1}，单色）", currentHex, currentName), 11.5, Palette.TextTertiary);
        currentText.Margin = new Thickness(0, 10, 0, 0);
        stack.Children.Add(currentText);

        return Ui.Card(stack, new Thickness(20, 16, 20, 18));
    }

    private Button ColorfulButton(AppSettings cfg)
    {
        bool selected = cfg.ColorfulPalette;
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7 };
        foreach (string dotHex in new[] { "#56B1FF", "#FFBE55", "#B999FF", "#76B900" })
        {
            content.Children.Add(new XEllipse
            {
                Width = 9,
                Height = 9,
                Fill = new SolidColorBrush(ThemeManager.ParseHex(dotHex)),
                VerticalAlignment = VerticalAlignment.Center,
            });
        }
        content.Children.Add(Ui.T("彩色配置", 12.5, selected ? Palette.AccentBright : Palette.TextPrimary, FontWeights.SemiBold, false));
        // Keep the check slot reserved even when unselected so the button width and label position never move.
        var colorCheck = Ui.Icon("\uE73E", 12, Palette.AccentBright);
        colorCheck.Opacity = selected ? 1 : 0;
        content.Children.Add(colorCheck);

        var btn = new Button
        {
            Content = content,
            Height = 34,
            Padding = new Thickness(12, 0, 12, 0),
            CornerRadius = new CornerRadius(17),
            Margin = new Thickness(0, 0, 6, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Background = selected ? Palette.AccentSoft : Palette.Tint(0x0D),
            BorderBrush = selected ? Palette.AccentBorder : Palette.CardBorder,
            BorderThickness = new Thickness(1),
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(btn, "ColorMode_colorful");
        ToolTipService.SetToolTip(btn, Loc.T("保留蓝 / 橙 / 紫分类色（当前默认外观）"));
        btn.Click += (_, _) => AppSettings.SetColorfulPalette();
        return btn;
    }

    private Button ThemeModeButton(string mode, string label, bool selected)
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        content.Children.Add(Ui.T(label, 13.5, selected ? Palette.AccentBright : Palette.TextPrimary, FontWeights.SemiBold, false));
        // Keep a fixed-width check slot (never removed) so the three mode labels stay at identical pixel positions
        // no matter which mode is selected — switching light/dark must not shift text inside the buttons.
        var modeCheck = Ui.Icon("\uE73E", 12, Palette.AccentBright);
        modeCheck.Opacity = selected ? 1 : 0;
        content.Children.Add(modeCheck);

        var btn = new Button
        {
            Content = content,
            Height = 40,
            MinWidth = 126,
            Padding = new Thickness(16, 0, 16, 0),
            CornerRadius = new CornerRadius(9),
            HorizontalAlignment = HorizontalAlignment.Left,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            Background = selected ? Palette.AccentSoft : Palette.Tint(0x0D),
            BorderBrush = selected ? Palette.AccentBorder : Palette.CardBorder,
            BorderThickness = new Thickness(1),
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(btn, "ThemeMode_" + mode);
        btn.Click += (_, _) => AppSettings.SetThemeMode(mode);
        return btn;
    }

    private static Grid ToggleRowGrid(FrameworkElement texts, ToggleSwitch toggle)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        texts.Margin = new Thickness(0, 0, 16, 0);
        grid.Children.Add(texts);
        Grid.SetColumn(toggle, 1);
        grid.Children.Add(toggle);
        return grid;
    }

    private Border BuildUpdatesCard(AppSettings cfg)
    {
        var stack = Ui.V(0);
        stack.Children.Add(SectionHead("UPDATE", Palette.Blue, "更新", "从 GitHub 仓库检查新版本；可忽略单个版本或禁止自动检查。"));
        stack.Children.Add(Ui.Divider(10, 10));

        // Auto update check toggle
        var autoTexts = Ui.V(2);
        autoTexts.Children.Add(Ui.T("自动检查更新", 13, Palette.TextPrimary, FontWeights.SemiBold, false));
        autoTexts.Children.Add(Ui.T("启动后在后台检查 GitHub 仓库的新版本并提示。", 11.5, Palette.TextTertiary));
        var autoToggle = new ToggleSwitch
        {
            IsOn = !cfg.UpdatesDisabled,
            OnContent = "",
            OffContent = "",
            MinWidth = 0,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(autoToggle, "AutoUpdateToggle");
        _autoUpdateToggle = autoToggle;
        autoToggle.Toggled += (_, _) =>
        {
            if (_syncingUpdateToggle) return;
            AppSettings.SetUpdatesDisabled(!autoToggle.IsOn);
        };
        stack.Children.Add(ToggleRowGrid(autoTexts, autoToggle));

        stack.Children.Add(Ui.Divider(12, 10));

        // Mini monitor toggle
        var miniTexts = Ui.V(2);
        miniTexts.Children.Add(Ui.T("显示迷你监控条", 13, Palette.TextPrimary, FontWeights.SemiBold, false));
        miniTexts.Children.Add(Ui.T("在桌面显示置顶的温度 / GPU / 显存迷你监控条，可拖动、置顶或隐藏。", 11.5, Palette.TextTertiary));
        var miniToggle = new ToggleSwitch
        {
            IsOn = cfg.ShowMiniMonitor,
            OnContent = "",
            OffContent = "",
            MinWidth = 0,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(miniToggle, "MiniMonitorToggle");
        _miniMonitorToggle = miniToggle;
        miniToggle.Toggled += (_, _) =>
        {
            if (_syncingMiniToggle) return;
            AppSettings.SetShowMiniMonitor(miniToggle.IsOn);
        };
        stack.Children.Add(ToggleRowGrid(miniTexts, miniToggle));

        stack.Children.Add(Ui.Divider(12, 10));

        // Startup tray toggle
        var startTexts = Ui.V(2);
        startTexts.Children.Add(Ui.T("开机托盘自启", 13, Palette.TextPrimary, FontWeights.SemiBold, false));
        startTexts.Children.Add(Ui.T("登录 Windows 后在系统托盘后台启动 NV Panel，不弹出桌面窗口。", 11.5, Palette.TextTertiary));
        var startToggle = new ToggleSwitch
        {
            IsOn = StartupManager.IsEnabled(),
            OnContent = "",
            OffContent = "",
            MinWidth = 0,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(startToggle, "StartupTrayToggle");
        startToggle.Toggled += (_, _) => StartupManager.SetEnabled(startToggle.IsOn);
        stack.Children.Add(ToggleRowGrid(startTexts, startToggle));

        stack.Children.Add(Ui.Divider(12, 10));

        // Update channel (Stable / Preview)
        stack.Children.Add(Ui.T("更新通道", 13, Palette.TextPrimary, FontWeights.SemiBold, false));
        var channelNote = Ui.T("稳定版：只接收正式版本；预览版：包含 Pre-release 测试版本。", 11.5, Palette.TextTertiary);
        channelNote.Margin = new Thickness(0, 2, 0, 0);
        stack.Children.Add(channelNote);
        var channelRow = Ui.H(10);
        channelRow.Margin = new Thickness(0, 10, 0, 0);
        _stableChannelButton = ChannelButton("stable", false);
        _previewChannelButton = ChannelButton("preview", false);
        channelRow.Children.Add(_stableChannelButton);
        channelRow.Children.Add(_previewChannelButton);
        stack.Children.Add(channelRow);
        UpdateChannelButtons();

        stack.Children.Add(Ui.Divider(12, 10));

        // Check now + install from file + ignored version
        var checkRow = Ui.H(10);
        var checkBtn = Ui.PrimaryButton("立即检查更新", "\uE72C");
        checkBtn.Height = 36;
        checkBtn.Padding = new Thickness(14, 0, 14, 0);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(checkBtn, "CheckUpdatesButton");
        checkBtn.Click += async (_, _) => await UpdateUI.CheckAsync(XamlRoot, true);
        checkRow.Children.Add(checkBtn);

        var importBtn = Ui.GhostButton("从文件安装更新包…", "\uE8B5");
        importBtn.Height = 36;
        importBtn.Padding = new Thickness(14, 0, 14, 0);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(importBtn, "InstallFromFileButton");
        importBtn.Click += InstallFromFile_Click;
        checkRow.Children.Add(importBtn);

        var ignored = Ui.T(Loc.F("已忽略版本：v{0}", cfg.IgnoredVersion), 11.5, Palette.TextTertiary, null, false);
        ignored.VerticalAlignment = VerticalAlignment.Center;
        ignored.Visibility = string.IsNullOrWhiteSpace(cfg.IgnoredVersion) ? Visibility.Collapsed : Visibility.Visible;
        _ignoredVersionText = ignored;
        checkRow.Children.Add(ignored);
        stack.Children.Add(checkRow);

        // Rollback row (shown when a backup of the previous version exists)
        var rollback = UpdateService.GetRollbackInfo();
        if (rollback != null)
        {
            stack.Children.Add(Ui.Divider(12, 10));
            var rbTexts = Ui.V(2);
            rbTexts.Children.Add(Ui.T(Loc.F("保留上一版本：v{0}", rollback.Value.Version), 13, Palette.TextPrimary, FontWeights.SemiBold, false));
            rbTexts.Children.Add(Ui.T("将恢复到之前保留的 v{0}，当前版本会被替换，用户设置不会改变。", 11.5, Palette.TextTertiary));
            var rbBtn = new Button
            {
                Content = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 7,
                    Children =
                    {
                        Ui.Icon("\uE777", 12, Palette.TextPrimary),
                        Ui.T(Loc.F("回滚到 v{0}", rollback.Value.Version), 12.5, Palette.TextPrimary, FontWeights.SemiBold, false),
                    },
                },
                Height = 36,
                Padding = new Thickness(14, 0, 14, 0),
                CornerRadius = new CornerRadius(8),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Background = Palette.Tint(0x0D),
                BorderBrush = Palette.CardBorder,
                BorderThickness = new Thickness(1),
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(rbBtn, "RollbackButton");
            rbBtn.Click += Rollback_Click;
            var rbGrid = new Grid();
            rbGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            rbGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            rbTexts.Margin = new Thickness(0, 0, 16, 0);
            rbGrid.Children.Add(rbTexts);
            Grid.SetColumn(rbBtn, 1);
            rbGrid.Children.Add(rbBtn);
            stack.Children.Add(rbGrid);
        }

        _updatesInfo = new InfoBar { IsOpen = false, IsClosable = false, CornerRadius = new CornerRadius(10), Margin = new Thickness(0, 12, 0, 0) };
        stack.Children.Add(_updatesInfo);

        return Ui.Card(stack, new Thickness(20, 16, 20, 18));
    }

    private Button ChannelButton(string channel, bool selected)
    {
        var btn = new Button
        {
            Height = 36,
            MinWidth = 118,
            Padding = new Thickness(14, 0, 14, 0),
            CornerRadius = new CornerRadius(9),
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Left,
            HorizontalContentAlignment = HorizontalAlignment.Center,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(btn, "UpdateChannel_" + channel);
        btn.Click += (_, _) => AppSettings.SetUpdateChannel(channel);
        return btn;
    }

    private void UpdateChannelButtons()
    {
        string current = AppSettings.Current.UpdateChannel == "preview" ? "preview" : "stable";
        foreach (var (key, btn) in new[] { ("stable", _stableChannelButton), ("preview", _previewChannelButton) })
        {
            if (btn == null) continue;
            bool selected = key == current;
            string label = key == "stable" ? Loc.T("稳定版") : Loc.T("预览版（含 Pre-release）");
            var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            content.Children.Add(Ui.T(label, 13, selected ? Palette.AccentBright : Palette.TextPrimary, FontWeights.SemiBold, false));
            var check = Ui.Icon("\uE73E", 12, Palette.AccentBright);
            check.Opacity = selected ? 1 : 0;
            content.Children.Add(check);
            btn.Content = content;
            btn.Background = selected ? Palette.AccentSoft : Palette.Tint(0x0D);
            btn.BorderBrush = selected ? Palette.AccentBorder : Palette.CardBorder;
        }
    }

    private void OnUpdatesSettingChanged()
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_autoUpdateToggle != null)
            {
                _syncingUpdateToggle = true;
                _autoUpdateToggle.IsOn = !AppSettings.Current.UpdatesDisabled;
                _syncingUpdateToggle = false;
            }
            UpdateChannelButtons();
            if (_ignoredVersionText != null)
            {
                string v = AppSettings.Current.IgnoredVersion;
                _ignoredVersionText.Text = Loc.F("已忽略版本：v{0}", v);
                _ignoredVersionText.Visibility = string.IsNullOrWhiteSpace(v) ? Visibility.Collapsed : Visibility.Visible;
            }
        });
    }

    private void OnMiniMonitorSettingChanged()
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_miniMonitorToggle == null) return;
            _syncingMiniToggle = true;
            _miniMonitorToggle.IsOn = AppSettings.Current.ShowMiniMonitor;
            _syncingMiniToggle = false;
        });
    }

    private void ShowUpdatesInfo(string message, InfoBarSeverity severity)
    {
        if (_updatesInfo == null) return;
        _updatesInfo.Severity = severity;
        _updatesInfo.Message = message;
        _updatesInfo.IsOpen = true;
    }

    private async void InstallFromFile_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var picker = new Windows.Storage.Pickers.FileOpenPicker();
            picker.FileTypeFilter.Add(".zip");
            if (App.MainWindow == null) return;
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow));
            var file = await picker.PickSingleFileAsync();
            if (file == null) return;

            var (version, zipPath, sha, _) = await UpdateService.PrepareOfflinePackageAsync(file.Path);
            string? published = await UpdateService.FetchPublishedSha256Async("v" + version, $"NVPanel-{version}-win-x64-portable.zip");
            string shaNote;
            if (published == null)
            {
                shaNote = Loc.T("（未找到发布页校验文件，仅显示本地 SHA256）");
            }
            else if (!string.Equals(published, sha, StringComparison.OrdinalIgnoreCase))
            {
                try { File.Delete(zipPath); } catch { }
                ShowUpdatesInfo(Loc.T("离线更新包 SHA256 与发布页不一致，已取消。"), InfoBarSeverity.Error);
                return;
            }
            else
            {
                shaNote = Loc.T("（与发布页 SHA256SUMS.txt 一致）");
            }
            var confirm = new ContentDialog
            {
                Title = Loc.T("安装离线更新包？"),
                Content = new TextBlock
                {
                    Text = Loc.F("将从文件安装 v{0}（SHA256：{1}{2}）。当前版本 v{3} 会先备份，用户设置不会改变。", version, sha, shaNote, UpdateService.CurrentVersionString),
                    TextWrapping = TextWrapping.Wrap,
                },
                PrimaryButtonText = Loc.T("确定"),
                CloseButtonText = Loc.T("取消"),
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = XamlRoot,
            };
            var result = await confirm.ShowAsync();
            if (result != ContentDialogResult.Primary)
            {
                try { File.Delete(zipPath); } catch { }
                return;
            }
            await Task.Run(() => UpdateService.BackupCurrentApp(UpdateService.CurrentVersionString));
            UpdateService.StartApplyScript(zipPath);
            App.ShutdownForRestart();
        }
        catch (Exception ex)
        {
            ShowUpdatesInfo(Loc.F("无法读取更新包：{0}", ex.Message), InfoBarSeverity.Error);
        }
    }

    private async void Rollback_Click(object sender, RoutedEventArgs e)
    {
        var info = UpdateService.GetRollbackInfo();
        if (info == null)
        {
            ShowUpdatesInfo(Loc.T("找不到所选文件。"), InfoBarSeverity.Warning);
            return;
        }
        var confirm = new ContentDialog
        {
            Title = Loc.F("回滚到 v{0}？", info.Value.Version),
            Content = new TextBlock
            {
                Text = Loc.F("将恢复到之前保留的 v{0}，当前版本会被替换，用户设置不会改变。", info.Value.Version),
                TextWrapping = TextWrapping.Wrap,
            },
            PrimaryButtonText = Loc.F("回滚到 v{0}", info.Value.Version),
            CloseButtonText = Loc.T("取消"),
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = XamlRoot,
        };
        var result = await confirm.ShowAsync();
        if (result != ContentDialogResult.Primary) return;
        try
        {
            UpdateService.StartRollbackScript(info.Value.Path);
            App.ShutdownForRestart();
        }
        catch (Exception ex)
        {
            ShowUpdatesInfo(Loc.F("更新失败：{0}", ex.Message), InfoBarSeverity.Error);
        }
    }

    private Border BuildAdvancedGateCard(AppSettings cfg)
    {
        var stack = Ui.V(0);
        stack.Children.Add(SectionHead("ADMIN", Palette.Amber, "高级菜单（实验性）", "仅管理员权限下可见；关闭后“高级控制”入口与相关风扇接管会立即停止并恢复默认。"));
        stack.Children.Add(Ui.Divider(10, 10));
        var texts = Ui.V(2);
        texts.Children.Add(Ui.T("启用高级控制", 13, Palette.TextPrimary, FontWeights.SemiBold, false));
        texts.Children.Add(Ui.T("在侧边栏“驱动程序”下方显示“高级控制”：风扇手动/温度曲线，以及核心/显存频率与功耗的只读能力检测。频率/功耗写入将在第二阶段开放。", 11.5, Palette.TextTertiary));
        var toggle = new ToggleSwitch
        {
            IsOn = cfg.AdvancedMenuEnabled,
            OnContent = "",
            OffContent = "",
            MinWidth = 0,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(toggle, "AdvancedMenuToggle");
        toggle.Toggled += (_, _) => AppSettings.SetAdvancedMenuEnabled(toggle.IsOn);
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        texts.Margin = new Thickness(0, 0, 16, 0);
        grid.Children.Add(texts);
        Grid.SetColumn(toggle, 1);
        grid.Children.Add(toggle);
        stack.Children.Add(grid);
        return Ui.Card(stack, new Thickness(20, 16, 20, 18));
    }

    private Border BuildMonitoringCard()
    {
        var stack = Ui.V(0);
        stack.Children.Add(SectionHead("LIVE", Palette.AccentBright, "实时监控与权限", "调整数据采样速度，或以管理员权限重新启动程序。"));
        stack.Children.Add(Ui.Divider(10, 10));

        stack.Children.Add(Ui.T("采样速度", 13, Palette.TextPrimary, FontWeights.SemiBold, false));
        var note = Ui.T("控制概览与侧边栏遥测的刷新频率；速度越快越实时，CPU 唤醒也会略多。", 11.5, Palette.TextTertiary);
        note.Margin = new Thickness(0, 2, 0, 0);
        stack.Children.Add(note);

        var speedRow = Ui.H(10);
        speedRow.Margin = new Thickness(0, 10, 0, 0);
        _speedButtons.Clear();
        foreach (var option in SpeedOptions)
        {
            var btn = new Button
            {
                Height = 40,
                MinWidth = 132,
                Padding = new Thickness(14, 0, 14, 0),
                CornerRadius = new CornerRadius(9),
                BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Left,
                HorizontalContentAlignment = HorizontalAlignment.Center,
            };
            string speed = option.Key;
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(btn, "MonitorSpeed_" + speed);
            btn.Click += (_, _) =>
            {
                AppSettings.SetMonitoringSpeed(speed);
                UpdateSpeedButtons();
            };
            _speedButtons[speed] = btn;
            speedRow.Children.Add(btn);
        }
        UpdateSpeedButtons();
        stack.Children.Add(speedRow);

        stack.Children.Add(Ui.Divider(14, 12));

        // Administrator elevation row
        bool isAdmin = Elevation.IsAdministrator();
        bool optedIn = AppSettings.Current.RunAsAdministrator;
        var texts = Ui.V(2);
        texts.Children.Add(Ui.T("允许以管理员权限运行", 13, Palette.TextPrimary, FontWeights.SemiBold, false));
        texts.Children.Add(Ui.T("开启后每次启动都会自动通过 UAC 以管理员权限运行，直到点击“撤销授权”。某些电脑上写入 3D 设置需要管理员权限。", 11.5, Palette.TextTertiary));

        var right = Ui.V(7);
        right.HorizontalAlignment = HorizontalAlignment.Right;
        right.VerticalAlignment = VerticalAlignment.Center;
        var statusBadge = Ui.Badge(isAdmin ? "当前：管理员权限" : "当前：标准权限", isAdmin ? Palette.AccentBright : Palette.TextSecondary);
        statusBadge.HorizontalAlignment = HorizontalAlignment.Right;
        right.Children.Add(statusBadge);

        Button adminBtn;
        if (isAdmin)
        {
            // Elevated: "撤销授权" turns off auto elevation and relaunches with the standard user token.
            adminBtn = new Button
            {
                Content = Ui.H(7),
                Height = 36,
                Padding = new Thickness(14, 0, 14, 0),
                CornerRadius = new CornerRadius(8),
                HorizontalAlignment = HorizontalAlignment.Right,
                Background = Palette.Tint(0x0D),
                BorderBrush = Palette.CardBorder,
                BorderThickness = new Thickness(1),
            };
            var c = (StackPanel)adminBtn.Content!;
            c.Children.Add(Ui.Icon("\uE7EF", 12, Palette.TextPrimary));
            c.Children.Add(Ui.T("撤销授权", 12.5, Palette.TextPrimary, FontWeights.SemiBold, false));
            adminBtn.Click += (_, _) => RevokeAdminAndRestart();
        }
        else
        {
            adminBtn = Ui.PrimaryButton("提权并重启", "\uE7EF");
            adminBtn.HorizontalAlignment = HorizontalAlignment.Right;
            adminBtn.Click += (_, _) => ElevateAndRestart();
        }
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(adminBtn, "ElevateButton");
        right.Children.Add(adminBtn);

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        texts.Margin = new Thickness(0, 0, 16, 0);
        texts.VerticalAlignment = VerticalAlignment.Center;
        grid.Children.Add(texts);
        Grid.SetColumn(right, 1);
        grid.Children.Add(right);
        stack.Children.Add(grid);

        var trayNote = Ui.T("最小化或关闭窗口时，NV Panel 会隐藏到系统托盘并继续在后台监控；右键托盘图标可选择“退出”。", 11.5, Palette.TextTertiary);
        trayNote.Margin = new Thickness(0, 12, 0, 0);
        stack.Children.Add(trayNote);

        _adminInfo = new InfoBar { IsOpen = false, IsClosable = false, CornerRadius = new CornerRadius(10), Margin = new Thickness(0, 12, 0, 0) };
        stack.Children.Add(_adminInfo);
        if (optedIn && !isAdmin)
        {
            ShowAdminInfo(Loc.T("已开启“以管理员权限运行”，但本次未获得管理员权限（可能取消了 UAC）。点击“提权并重启”可重试。"), InfoBarSeverity.Warning);
        }

        return Ui.Card(stack, new Thickness(20, 16, 20, 18));
    }

    private void UpdateSpeedButtons()
    {
        var current = AppSettings.Current.MonitoringSpeed;
        foreach (var option in SpeedOptions)
        {
            if (!_speedButtons.TryGetValue(option.Key, out var btn)) continue;
            bool selected = option.Key == current;
            var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            content.Children.Add(Ui.T(option.Label, 13, selected ? Palette.AccentBright : Palette.TextPrimary, FontWeights.SemiBold, false));
            var speedCheck = Ui.Icon("\uE73E", 12, Palette.AccentBright);
            speedCheck.Opacity = selected ? 1 : 0;
            content.Children.Add(speedCheck);
            btn.Content = content;
            btn.Background = selected ? Palette.AccentSoft : Palette.Tint(0x0D);
            btn.BorderBrush = selected ? Palette.AccentBorder : Palette.CardBorder;
        }
    }

    private void ElevateAndRestart()
    {
        // Opt in first so the relaunched elevated instance (and every later launch) stays elevated.
        AppSettings.SetRunAsAdministrator(true);
        if (Elevation.TryStartElevated(out bool cancelled, out string? error))
        {
            App.ShutdownForRestart();
            return;
        }
        AppSettings.SetRunAsAdministrator(false);
        if (cancelled)
            ShowAdminInfo(Loc.T("已取消管理员授权，程序保持当前权限运行。"), InfoBarSeverity.Warning);
        else
            ShowAdminInfo(Loc.F("提权失败：{0}", error ?? ""), InfoBarSeverity.Error);
    }

    private void RevokeAdminAndRestart()
    {
        bool previous = AppSettings.Current.RunAsAdministrator;
        AppSettings.SetAdvancedMenuEnabled(false);
        AppSettings.SetRunAsAdministrator(false);
        if (Elevation.TryStartUnelevated(out string? error))
        {
            App.ShutdownForRestart();
            return;
        }
        AppSettings.SetRunAsAdministrator(previous);
        ShowAdminInfo(Loc.F("无法以标准权限重新启动：{0}", error ?? ""), InfoBarSeverity.Error);
    }

    private void ShowAdminInfo(string message, InfoBarSeverity severity)
    {
        if (_adminInfo == null) return;
        _adminInfo.Severity = severity;
        _adminInfo.Message = message;
        _adminInfo.IsOpen = true;
    }

    private Button ColorSwatch(string hex, string name, bool selected)
    {
        Color color = ThemeManager.ParseHex(hex);
        Color onColor = ThemeManager.ForegroundOn(color);
        var btn = new Button
        {
            Width = 34,
            Height = 34,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(17),
            Background = new SolidColorBrush(color),
            BorderBrush = selected ? Palette.TextPrimary : Palette.Tint(0x33),
            BorderThickness = new Thickness(selected ? 2 : 1),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Content = selected ? Ui.Icon("\uE73E", 13, new SolidColorBrush(onColor)) : null,
            Tag = hex,
        };
        ToolTipService.SetToolTip(btn, Loc.T(name) + " · " + Loc.T("单色") + "  " + hex);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(btn, "Accent_" + hex.TrimStart('#'));
        btn.Click += (_, _) => AppSettings.SetAccentColor(hex);
        return btn;
    }

    private async void CustomColor_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ContentDialog
        {
            Title = Loc.T("自定义主题色"),
            PrimaryButtonText = Loc.T("应用"),
            CloseButtonText = Loc.T("取消"),
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = XamlRoot,
        };

        const double size = 220, cx = 110, cy = 110, radius = 104;
        var (h0, s0, v0) = ThemeManager.RgbToHsv(Palette.AccentColor);
        double hue = h0, sat = s0, val = v0;

        var wheel = new Canvas
        {
            Width = size,
            Height = size,
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
        };

        // Hue/Saturation wheel: 180 overlapping wedges + radial white centre overlay.
        for (int i = 0; i < 180; i++)
        {
            double a0 = (i * 2 - 0.3) * Math.PI / 180.0;
            double a1 = (i * 2 + 2.3) * Math.PI / 180.0;
            var figure = new PathFigure { StartPoint = new Point(cx, cy), IsClosed = true };
            figure.Segments.Add(new LineSegment { Point = new Point(cx + radius * Math.Cos(a0), cy + radius * Math.Sin(a0)) });
            figure.Segments.Add(new LineSegment { Point = new Point(cx + radius * Math.Cos(a1), cy + radius * Math.Sin(a1)) });
            Color col = ThemeManager.HsvToRgb(i * 2, 1, 1);
            var wedge = new XPath
            {
                Data = new PathGeometry { Figures = { figure } },
                Fill = new SolidColorBrush(col),
                Stroke = new SolidColorBrush(col),
                StrokeThickness = 0.8,
                IsHitTestVisible = false,
            };
            wheel.Children.Add(wedge);
        }

        var overlay = new XEllipse
        {
            Width = radius * 2,
            Height = radius * 2,
            IsHitTestVisible = false,
            Fill = new RadialGradientBrush
            {
                Center = new Point(0.5, 0.5),
                RadiusX = 0.5,
                RadiusY = 0.5,
                GradientStops =
                {
                    new GradientStop { Color = Color.FromArgb(255, 255, 255, 255), Offset = 0 },
                    new GradientStop { Color = Color.FromArgb(0, 255, 255, 255), Offset = 1 },
                },
            },
        };
        Canvas.SetLeft(overlay, cx - radius);
        Canvas.SetTop(overlay, cy - radius);
        wheel.Children.Add(overlay);

        var markerOuter = new XEllipse { Width = 22, Height = 22, Stroke = new SolidColorBrush(Color.FromArgb(0xAA, 0, 0, 0)), StrokeThickness = 1.5, IsHitTestVisible = false };
        var markerInner = new XEllipse { Width = 16, Height = 16, Stroke = new SolidColorBrush(Microsoft.UI.Colors.White), StrokeThickness = 3, IsHitTestVisible = false, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var marker = new Grid { Width = 22, Height = 22, IsHitTestVisible = false };
        marker.Children.Add(markerOuter);
        marker.Children.Add(markerInner);
        wheel.Children.Add(marker);

        var preview = new Border { Width = 76, Height = 76, CornerRadius = new CornerRadius(18), BorderBrush = Palette.Tint(0x30), BorderThickness = new Thickness(1) };
        var hexText = Ui.T("#76B900", 20, Palette.TextPrimary, FontWeights.SemiBold, false);
        var valueLabel = Ui.T("明度", 12.5, Palette.TextSecondary, FontWeights.SemiBold, false);
        var valueSlider = new Slider { Minimum = 15, Maximum = 100, StepFrequency = 1, Value = Math.Clamp(val * 100, 15, 100), Width = 210, IsThumbToolTipEnabled = false };
        var hint = Ui.T("在色环上拖动选择色相与饱和度，用滑块调整明度。", 11.5, Palette.TextTertiary);
        hint.MaxWidth = 220;

        var right = Ui.V(10);
        right.Width = 220;
        var previewRow = Ui.H(12);
        previewRow.Children.Add(preview);
        var previewTexts = Ui.V(2);
        previewTexts.Children.Add(Ui.T("所选颜色", 11.5, Palette.TextTertiary, null, false));
        previewTexts.Children.Add(hexText);
        previewRow.Children.Add(previewTexts);
        right.Children.Add(previewRow);
        right.Children.Add(hint);
        var valueHead = Ui.V(0);
        valueHead.Margin = new Thickness(0, 4, 0, 0);
        valueHead.Children.Add(valueLabel);
        right.Children.Add(valueHead);
        valueSlider.Margin = new Thickness(-4, 0, -4, 0);
        right.Children.Add(valueSlider);

        var contentGrid = Ui.H(22);
        contentGrid.Children.Add(wheel);
        contentGrid.Children.Add(right);
        dialog.Content = contentGrid;

        void UpdatePreview()
        {
            Color c = ThemeManager.HsvToRgb(hue, sat, val);
            preview.Background = new SolidColorBrush(c);
            hexText.Text = ThemeManager.ToHex(c);
            double angle = hue * Math.PI / 180.0;
            double px = cx + radius * sat * Math.Cos(angle);
            double py = cy + radius * sat * Math.Sin(angle);
            Canvas.SetLeft(marker, px - 11);
            Canvas.SetTop(marker, py - 11);
        }

        void SetFromPoint(Point p)
        {
            double dx = p.X - cx, dy = p.Y - cy;
            double r = Math.Sqrt(dx * dx + dy * dy);
            if (r > radius) { dx *= radius / r; dy *= radius / r; r = radius; }
            sat = Math.Clamp(r / radius, 0, 1);
            hue = (Math.Atan2(dy, dx) * 180.0 / Math.PI + 360) % 360;
            UpdatePreview();
        }

        bool dragging = false;
        wheel.PointerPressed += (_, args) =>
        {
            dragging = true;
            wheel.CapturePointer(args.Pointer);
            SetFromPoint(args.GetCurrentPoint(wheel).Position);
        };
        wheel.PointerMoved += (_, args) =>
        {
            if (dragging) SetFromPoint(args.GetCurrentPoint(wheel).Position);
        };
        wheel.PointerReleased += (_, args) =>
        {
            dragging = false;
            wheel.ReleasePointerCapture(args.Pointer);
        };
        wheel.PointerCanceled += (_, _) => dragging = false;
        wheel.PointerCaptureLost += (_, _) => dragging = false;
        valueSlider.ValueChanged += (_, args) => { val = args.NewValue / 100.0; UpdatePreview(); };
        UpdatePreview();

        dialog.PrimaryButtonClick += (_, args) =>
        {
            Color chosen = ThemeManager.HsvToRgb(hue, sat, val);
            string hex = ThemeManager.ToHex(chosen);
            args.Cancel = true;
            dialog.Hide();
            DispatcherQueue.TryEnqueue(() => AppSettings.SetAccentColor(hex));
        };
        await dialog.ShowAsync();
    }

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

    private Button LanguageButton(string code, string nativeName, string subtitle, bool selected)
    {
        var texts = Ui.V(1);
        texts.Children.Add(Ui.T(nativeName, 15, selected ? Palette.AccentBright : Palette.TextPrimary, FontWeights.SemiBold, false));
        texts.Children.Add(Ui.T(subtitle, 11.5, selected ? Palette.TextSecondary : Palette.TextTertiary, FontWeights.Normal, false));

        var content = new Grid();
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        content.Children.Add(texts);
        var check = Ui.Icon("\uE73E", 14, Palette.AccentBright);
        check.Opacity = selected ? 1 : 0;
        Grid.SetColumn(check, 1);
        check.Margin = new Thickness(12, 0, 0, 0);
        content.Children.Add(check);

        var btn = new Button
        {
            Content = content,
            Width = 236,
            Height = 62,
            Padding = new Thickness(14, 8, 14, 8),
            CornerRadius = new CornerRadius(10),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = selected ? Palette.AccentSoft : Palette.Tint(0x0D),
            BorderBrush = selected ? Palette.AccentBorder : Palette.CardBorder,
            BorderThickness = new Thickness(1),
        };
        btn.Click += (_, _) => AppSettings.SetLanguage(code);
        return btn;
    }

    private Border ToggleRow(string key, string tile, string title, string description, bool isOn, bool isLast)
    {
        var accent = key.StartsWith("ShowOverview") || key == "ShowQuickActions" ? Palette.Purple
            : key == "ShowDisplayPage" || key == "ShowDisplayCard" ? Palette.Blue
            : key == "ShowFanPage" ? Palette.AccentBright : Palette.Amber;
        var tileEl = tile == "16:9" ? Ui.DisplayIconTile(accent, 32, 32, 17) : Ui.IconTile(tile, accent, 32, 32, 9.5);
        var texts = Ui.V(2);
        texts.Children.Add(Ui.T(title, 13.5, Palette.TextPrimary, FontWeights.SemiBold, false));
        texts.Children.Add(Ui.T(description, 11.5, Palette.TextTertiary));
        texts.Margin = new Thickness(10, 0, 12, 0);
        texts.VerticalAlignment = VerticalAlignment.Center;

        var toggle = new ToggleSwitch
        {
            IsOn = isOn,
            OnContent = "",
            OffContent = "",
            MinWidth = 0,
            Tag = key,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        toggle.Toggled += Toggle_Toggled;

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.Children.Add(tileEl);
        Grid.SetColumn(texts, 1);
        grid.Children.Add(texts);
        Grid.SetColumn(toggle, 2);
        grid.Children.Add(toggle);

        return new Border
        {
            Child = grid,
            Padding = new Thickness(0, 9, 0, isLast ? 8 : 9),
            BorderBrush = Palette.Tint(0x10),
            BorderThickness = new Thickness(0, 0, 0, isLast ? 0 : 1),
        };
    }

    private static void Toggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleSwitch { Tag: string key } toggle) return;
        var cfg = AppSettings.Current;
        bool value = toggle.IsOn;
        switch (key)
        {
            case "ShowDisplayPage": cfg.ShowDisplayPage = value; break;
            case "Show3DPage": cfg.Show3DPage = value; break;
            case "ShowFanPage": cfg.ShowFanPage = value; break;
            case "ShowDriverPage": cfg.ShowDriverPage = value; break;
            case "ShowOverviewStats": cfg.ShowOverviewStats = value; break;
            case "ShowDisplayCard": cfg.ShowDisplayCard = value; break;
            case "ShowQuickActions": cfg.ShowQuickActions = value; break;
            default: return;
        }
        AppSettings.NotifyVisibilityChanged();
    }
}
