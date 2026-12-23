using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace NvPanel;

/// <summary>First-run setup wizard overlay: Language → Theme → Palette → Startup tray → Administrator.</summary>
public sealed class SetupWizard : Grid
{
    public sealed record Result(string Language, string ThemeMode, bool Colorful, bool StartWithTray, bool RunAsAdmin);

    private static readonly Color BgColor = Color.FromArgb(0xF7, 8, 10, 8);
    private static readonly Color CardColor = Color.FromArgb(0xFF, 22, 29, 20);
    private static readonly Color CardBorderColor = Color.FromArgb(0xFF, 42, 54, 36);
    private static readonly Color AccentColor = Color.FromArgb(0xFF, 118, 185, 0);
    private static readonly Color TextColor = Color.FromArgb(0xFF, 247, 249, 244);
    private static readonly Color SubtleColor = Color.FromArgb(0xFF, 169, 178, 163);
    private static readonly Color TertiaryColor = Color.FromArgb(0xFF, 111, 120, 105);
    private static readonly Color SelectedBg = Color.FromArgb(0xFF, 31, 51, 18);
    private static readonly Color OptionBg = Color.FromArgb(0xFF, 15, 20, 14);

    private readonly Action<Result> _onFinish;
    private readonly StackPanel _body = new() { Spacing = 10 };
    private readonly TextBlock _stepText = new() { FontSize = 12, Foreground = new SolidColorBrush(TertiaryColor), FontWeight = FontWeights.SemiBold };
    private readonly TextBlock _title = new() { FontSize = 24, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(TextColor), TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _desc = new() { FontSize = 13.5, Foreground = new SolidColorBrush(SubtleColor), TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _footer = new() { FontSize = 11.5, Foreground = new SolidColorBrush(TertiaryColor), TextWrapping = TextWrapping.Wrap };
    private readonly Button _backButton;
    private readonly Button _nextButton;

    private int _step;
    private string _lang = "en-US";
    private string _theme = "dark";
    private bool _colorful = true;
    private bool _startWithTray;
    private bool _runAsAdmin;

    public SetupWizard(Action<Result> onFinish)
    {
        _onFinish = onFinish;
        Background = new SolidColorBrush(BgColor);
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;

        var outer = new StackPanel
        {
            MaxWidth = 660,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Spacing = 16,
        };

        var brand = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        brand.Children.Add(new Border
        {
            Width = 28,
            Height = 28,
            CornerRadius = new CornerRadius(8),
            Background = new SolidColorBrush(AccentColor),
            Child = new TextBlock
            {
                Text = "N",
                FontSize = 16,
                FontWeight = FontWeights.Black,
                Foreground = new SolidColorBrush(Color.FromArgb(0xFF, 10, 15, 5)),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        });
        brand.Children.Add(new TextBlock
        {
            Text = "NV PANEL",
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            CharacterSpacing = 170,
            Foreground = new SolidColorBrush(TextColor),
            VerticalAlignment = VerticalAlignment.Center,
        });
        outer.Children.Add(brand);

        _backButton = WizardButton("", false, GoBack);
        _nextButton = WizardButton("", true, GoNext);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_backButton, "WizardBack");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(_nextButton, "WizardNext");

        var nav = new Grid { Margin = new Thickness(0, 18, 0, 0) };
        nav.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        nav.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        nav.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_backButton, 1);
        nav.Children.Add(_backButton);
        _nextButton.Margin = new Thickness(10, 0, 0, 0);
        Grid.SetColumn(_nextButton, 2);
        nav.Children.Add(_nextButton);

        var cardContent = new StackPanel();
        cardContent.Children.Add(_stepText);
        _title.Margin = new Thickness(0, 8, 0, 0);
        cardContent.Children.Add(_title);
        _desc.Margin = new Thickness(0, 6, 0, 0);
        cardContent.Children.Add(_desc);
        _body.Margin = new Thickness(0, 18, 0, 0);
        cardContent.Children.Add(_body);
        cardContent.Children.Add(nav);
        _footer.Margin = new Thickness(0, 12, 0, 0);
        cardContent.Children.Add(_footer);

        outer.Children.Add(new Border
        {
            Background = new SolidColorBrush(CardColor),
            BorderBrush = new SolidColorBrush(CardBorderColor),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(18),
            Padding = new Thickness(30, 26, 30, 24),
            Child = cardContent,
        });
        Children.Add(outer);
        RenderStep();
    }

    private string W(string zh, string en) => _lang == "zh-CN" ? zh : en;

    private void GoBack()
    {
        if (_step <= 0) return;
        _step--;
        RenderStep();
    }

    private void GoNext()
    {
        if (_step < 4)
        {
            _step++;
            RenderStep();
            return;
        }
        _onFinish(new Result(_lang, _theme, _colorful, _startWithTray, _runAsAdmin));
    }

    private void RenderStep()
    {
        _stepText.Text = $"NV PANEL · {W("初始设置", "FIRST-RUN SETUP")}    {W($"第 {_step + 1} 步，共 5 步", $"Step {_step + 1} of 5")}";
        _body.Children.Clear();
        _backButton.Visibility = _step == 0 ? Visibility.Collapsed : Visibility.Visible;
        _backButton.Content = W("上一步", "Back");
        _nextButton.Content = _step < 4 ? W("下一步", "Next") : W("完成", "Finish");
        _footer.Text = W("所有选项之后都可以在“面板设置”中修改。", "Everything can be changed later in Panel Settings.");

        switch (_step)
        {
            case 0:
                _title.Text = W("选择界面语言", "Choose your language");
                _desc.Text = W("之后可以在“面板设置 → 界面语言”中更改。", "You can change this later in Panel Settings → Language.");
                _body.Children.Add(OptionButton("English", W("English (United States)", "English (United States)"), _lang == "en-US", () => { _lang = "en-US"; RenderStep(); }));
                _body.Children.Add(OptionButton(W("简体中文", "Chinese (Simplified)"), W("简体中文（zh-CN）", "Simplified Chinese (zh-CN)"), _lang == "zh-CN", () => { _lang = "zh-CN"; RenderStep(); }));
                break;

            case 1:
                _title.Text = W("主题模式", "Theme mode");
                _desc.Text = W("选择浅色或深色外观；“自动（跟随 Windows）”之后可在面板设置中选择。", "Choose a light or dark appearance. Auto (follow Windows) is available later in Panel Settings.");
                _body.Children.Add(OptionButton(W("深色", "Dark"), W("深色 Mica / 渐变背景，适合夜间使用", "Dark Mica / gradient background, easy on the eyes"), _theme == "dark", () => { _theme = "dark"; RenderStep(); }));
                _body.Children.Add(OptionButton(W("浅色", "Light"), W("浅色 Mica / 浅色背景", "Light Mica / light background"), _theme == "light", () => { _theme = "light"; RenderStep(); }));
                break;

            case 2:
                _title.Text = W("配色方案", "Color palette");
                _desc.Text = W("彩色配置保留蓝 / 橙 / 紫等分类色；单色配置则整个界面统一使用 NVIDIA 绿。", "Colorful keeps the blue / amber / purple category colors. Monochrome makes the entire UI NVIDIA green.");
                _body.Children.Add(OptionButton(W("彩色配置（默认）", "Colorful (default)"), W("NVIDIA 绿强调色 + 蓝 / 橙 / 紫分类色", "NVIDIA green accent + blue / amber / purple category colors"), _colorful, () => { _colorful = true; RenderStep(); }));
                _body.Children.Add(OptionButton(W("单色配置（NVIDIA 绿）", "Monochrome (NVIDIA green)"), W("所有图标、徽章、滑块、开关统一为 NVIDIA 绿", "All icons, badges, sliders and switches use NVIDIA green"), !_colorful, () => { _colorful = false; RenderStep(); }));
                break;

            case 3:
                _title.Text = W("开机自启（托盘）", "Launch at startup");
                _desc.Text = W("登录 Windows 后自动启动 NV Panel，只在系统托盘后台监控，不弹出桌面窗口。", "Start NV Panel automatically after signing in to Windows, hidden in the system tray with no desktop window.");
                _body.Children.Add(OptionButton(W("是 — 开机后隐藏到托盘启动", "Yes — start hidden in the system tray"), W("写入当前用户的启动项，启动参数 --tray", "Adds a per-user startup entry with the --tray argument"), _startWithTray, () => { _startWithTray = true; RenderStep(); }));
                _body.Children.Add(OptionButton(W("否 — 需要时手动启动", "No — start manually"), W("不创建开机启动项", "No startup entry is created"), !_startWithTray, () => { _startWithTray = false; RenderStep(); }));
                break;

            case 4:
                _title.Text = W("管理员权限", "Administrator privileges");
                _desc.Text = W("某些电脑写入 3D 设置需要管理员权限。可以直接点“完成”跳过，以后在面板设置中开启。", "Some PCs require administrator rights to write 3D settings. Skip with Finish, or enable it later in Panel Settings.");
                _body.Children.Add(OptionButton(W("跳过 — 以标准权限运行（默认）", "Skip — run as standard user (default)"), W("推荐先跳过；需要时可在面板设置点击“提权并重启”", "Recommended for now; use Elevate & restart in Panel Settings if needed"), !_runAsAdmin, () => { _runAsAdmin = false; RenderStep(); }));
                _body.Children.Add(OptionButton(W("开启 — 以后每次启动自动请求管理员权限", "Enable — request administrator rights on every launch"), W("完成时立即弹出 UAC 提权重启；可在面板设置点击“撤销授权”关闭", "Triggers a UAC elevation when you finish; revoke later in Panel Settings"), _runAsAdmin, () => { _runAsAdmin = true; RenderStep(); }));
                break;
        }
    }

    private Button OptionButton(string title, string subtitle, bool selected, Action onClick)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var texts = new StackPanel { Spacing = 3 };
        texts.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 15,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(selected ? AccentColor : TextColor),
            TextWrapping = TextWrapping.Wrap,
        });
        texts.Children.Add(new TextBlock
        {
            Text = subtitle,
            FontSize = 12,
            Foreground = new SolidColorBrush(SubtleColor),
            TextWrapping = TextWrapping.Wrap,
        });
        grid.Children.Add(texts);
        var check = new TextBlock
        {
            Text = selected ? "\uE73E" : "",
            FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
            FontSize = 13,
            Foreground = new SolidColorBrush(AccentColor),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 0, 0, 0),
        };
        Grid.SetColumn(check, 1);
        grid.Children.Add(check);

        var button = new Button
        {
            Content = grid,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(16, 12, 16, 12),
            CornerRadius = new CornerRadius(10),
            Background = new SolidColorBrush(selected ? SelectedBg : OptionBg),
            BorderBrush = new SolidColorBrush(selected ? AccentColor : CardBorderColor),
            BorderThickness = new Thickness(1),
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, title);
        button.Click += (_, _) => onClick();
        return button;
    }

    private Button WizardButton(string text, bool primary, Action onClick)
    {
        var button = new Button
        {
            Content = text,
            Height = 38,
            MinWidth = 108,
            Padding = new Thickness(18, 0, 18, 0),
            CornerRadius = new CornerRadius(9),
            FontWeight = FontWeights.SemiBold,
            Background = new SolidColorBrush(primary ? AccentColor : OptionBg),
            Foreground = new SolidColorBrush(primary ? Color.FromArgb(0xFF, 11, 15, 10) : TextColor),
            BorderBrush = new SolidColorBrush(primary ? AccentColor : CardBorderColor),
            BorderThickness = new Thickness(1),
        };
        button.Click += (_, _) => onClick();
        return button;
    }
}
