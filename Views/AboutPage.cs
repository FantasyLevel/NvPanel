using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using NvPanel.Core;
using Windows.ApplicationModel.DataTransfer;
using Microsoft.UI.Text;

namespace NvPanel.Views;

public sealed class AboutPage : UserControl
{
    private readonly TextBlock _heroName = Ui.T("NVIDIA 显卡", 26, Palette.TextPrimary, FontWeights.SemiBold);
    private readonly TextBlock _heroSub = Ui.T("", 13, Palette.TextSecondary);
    private readonly TextBlock _chipDriver = Ui.T("驱动 —", 11.5, Palette.TextPrimary, FontWeights.SemiBold, false);
    private readonly TextBlock _chipVbios = Ui.T("VBIOS —", 11.5, Palette.TextPrimary, FontWeights.SemiBold, false);
    private readonly TextBlock _chipPci = Ui.T("PCI —", 11.5, Palette.TextPrimary, FontWeights.SemiBold, false);

    private readonly Dictionary<string, TextBlock> _info = new();
    private readonly StackPanel _capabilities = Ui.V(0);
    private readonly TextBlock _copyStatus = Ui.T("", 11.5, Palette.TextTertiary);
    private string _diagnostics = "";
    private readonly Border _headerBadge = Ui.Badge("驱动 —", Palette.AccentBright);
    private readonly TextBlock _headerBadgeText = Ui.T("驱动 —", 11.5, Palette.AccentBright, FontWeights.SemiBold, false);

    public AboutPage()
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

        page.Children.Add(Ui.PageHeader("驱动程序", "显卡硬件、驱动版本与 NVAPI 能力检测", _headerBadge));

        // Hero
        var heroGrid = new Grid();
        heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var left = Ui.V(8);
        var badgeRow = Ui.H(8);
        badgeRow.Children.Add(Ui.Badge("NVIDIA", Palette.AccentBright));
        badgeRow.Children.Add(Ui.Badge("NVAPI 已连接", Palette.Blue));
        left.Children.Add(badgeRow);
        left.Children.Add(_heroName);
        left.Children.Add(_heroSub);
        var chips = Ui.H(8);
        chips.Children.Add(Chip(_chipDriver));
        chips.Children.Add(Chip(_chipVbios));
        chips.Children.Add(Chip(_chipPci));
        left.Children.Add(chips);
        heroGrid.Children.Add(left);
        var tile = Ui.IconTile("GPU", Palette.AccentBright, 72, 72, 17);
        tile.CornerRadius = new CornerRadius(18);
        tile.Margin = new Thickness(18, 0, 4, 0);
        tile.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(tile, 1);
        heroGrid.Children.Add(tile);
        page.Children.Add(Ui.Card(heroGrid, new Thickness(24, 20, 24, 20), Palette.AccentTint(0x12), Palette.AccentTint(0x38), 18));

        // Two columns
        var cols = new Grid { ColumnSpacing = 14 };
        cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        // Hardware card
        var hwStack = Ui.V(0);
        var hwHead = Ui.H(10);
        hwHead.Children.Add(Ui.IconTile("HW", Palette.Blue, 32, 32, 10));
        hwHead.Children.Add(Ui.T("硬件与驱动", 15, Palette.TextPrimary, FontWeights.SemiBold, false));
        hwStack.Children.Add(hwHead);
        hwStack.Children.Add(Ui.Divider(10, 6));
        string[] keys = { "gpu", "driver", "branch", "vbios", "pci", "subsystem", "vram", "shared" };
        string[] labels = { "显卡", "驱动版本", "驱动分支", "VBIOS 版本", "PCI 设备 ID", "子系统 ID", "独立显存", "共享系统内存" };
        for (int i = 0; i < keys.Length; i++)
        {
            var val = Ui.T("—", 12.5, Palette.TextPrimary, FontWeights.SemiBold);
            _info[keys[i]] = val;
            var row = new Grid { Padding = new Thickness(0, 8, 0, 8), ColumnSpacing = 12 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Loc.IsEnglish ? 172 : 110) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.Children.Add(Ui.T(labels[i], 12.5, Palette.TextTertiary, null, false));
            Grid.SetColumn(val, 1);
            row.Children.Add(val);
            hwStack.Children.Add(row);
        }
        var hwCard = Ui.Card(hwStack, new Thickness(20, 16, 20, 10));
        cols.Children.Add(hwCard);

        // Capabilities card
        var capStack = Ui.V(0);
        var capHead = Ui.H(10);
        capHead.Children.Add(Ui.IconTile("API", Palette.AccentBright, 32, 32, 10));
        capHead.Children.Add(Ui.T("NVAPI 能力检测", 15, Palette.TextPrimary, FontWeights.SemiBold, false));
        capStack.Children.Add(capHead);
        capStack.Children.Add(Ui.Divider(10, 6));
        capStack.Children.Add(_capabilities);
        var capCard = Ui.Card(capStack, new Thickness(20, 16, 20, 14));
        Grid.SetColumn(capCard, 1);
        cols.Children.Add(capCard);
        page.Children.Add(cols);

        // Tools card
        var tools = Ui.V(0);
        tools.Children.Add(Ui.T("工具与说明", 15, Palette.TextPrimary, FontWeights.SemiBold, false));
        var btnRow = Ui.H(10);
        btnRow.Margin = new Thickness(0, 12, 0, 0);
        var legacyBtn = Ui.PrimaryButton("打开经典控制面板", "\uE8A7");
        legacyBtn.Click += (_, _) => LegacyTools.OpenLegacyControlPanel();
        var winBtn = Ui.GhostButton("Windows 显示设置", "\uE7F4");
        winBtn.Click += (_, _) => LegacyTools.OpenWindowsDisplaySettings();
        var copyBtn = Ui.GhostButton("复制诊断信息", "\uE8C8");
        copyBtn.Click += (_, _) => CopyDiagnostics();
        btnRow.Children.Add(legacyBtn);
        btnRow.Children.Add(winBtn);
        btnRow.Children.Add(copyBtn);
        tools.Children.Add(btnRow);
        _copyStatus.Margin = new Thickness(2, 8, 0, 0);
        tools.Children.Add(_copyStatus);
        var note = Ui.T(Loc.F("NV Panel {0} · 第三方界面，通过 NVIDIA 显卡驱动自带的 NVAPI 读取和修改设置，与 NVIDIA 官方无关。所有 3D 设置都写入驱动原有的配置数据库，卸载本程序不会影响已保存的设置。", AppVersion.Display), 11.5, Palette.TextTertiary);
        note.Margin = new Thickness(0, 10, 0, 0);
        tools.Children.Add(note);
        page.Children.Add(Ui.Card(tools, new Thickness(20, 16, 20, 18)));

        Content = root;
        Loaded += (_, _) => OnActivated();
    }

    private static Border Chip(TextBlock text)
    {
        return new Border
        {
            Background = Palette.Tint(0x0F),
            BorderBrush = Palette.Tint(0x1C),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 5, 10, 5),
            Child = text,
        };
    }

    public void OnActivated()
    {
        var api = NvContext.Api;
        var t = NvContext.Telemetry;

        _headerBadge.Child = _headerBadgeText;
        _headerBadgeText.Text = Loc.F("驱动 {0}", api?.Info.DriverVersion ?? "—");

        if (api == null)
        {
            _heroName.Text = Loc.T("未检测到 NVIDIA 显卡");
            _heroSub.Text = NvContext.Error ?? Loc.T("NVAPI 初始化失败");
            foreach (var tb in _info.Values) tb.Text = "—";
            BuildCapabilities(null, t);
            return;
        }

        var info = api.Info;
        _heroName.Text = info.DisplayName;
        _heroSub.Text = Loc.F("驱动 {0}  ·  分支 {1}", info.DriverVersion, info.DriverBranch) + (t.HasMemory ? Loc.F("  ·  {0} MB 显存", t.MemoryTotalMB) : "");
        _chipDriver.Text = Loc.F("驱动 {0}", info.DriverVersion);
        _chipVbios.Text = Loc.F("VBIOS {0}", info.VbiosVersion);
        _chipPci.Text = $"PCI {info.DeviceId & 0xFFFF:X4}:{info.DeviceId >> 16:X4}";

        string vendor = $"{info.DeviceId & 0xFFFF:X4}";
        string device = $"{info.DeviceId >> 16:X4}";
        _info["gpu"].Text = info.DisplayName;
        _info["driver"].Text = Loc.F("{0}  (内部版本 {1})", info.DriverVersion, info.DriverVersionNumber);
        _info["branch"].Text = string.IsNullOrEmpty(info.DriverBranch) ? "—" : info.DriverBranch;
        _info["vbios"].Text = info.VbiosVersion;
        _info["pci"].Text = Loc.F("{0}  (厂商 {1} · 设备 {2})", $"{vendor}:{device}", vendor, device);
        _info["subsystem"].Text = Loc.F("0x{0:X8}  ·  修订 0x{1:X}", info.SubsystemId, info.RevisionId);
        _info["vram"].Text = t.HasMemory ? $"{t.MemoryTotalMB} MB" : "—";
        _info["shared"].Text = t.HasMemory && t.SharedMemoryMB > 0 ? $"{t.SharedMemoryMB} MB" : "—";

        BuildCapabilities(api, t);

        _diagnostics = string.Join(Environment.NewLine,
            Loc.T("NV Panel 诊断信息"),
            $"GPU: {info.DisplayName}",
            $"Driver: {info.DriverVersion} (internal {info.DriverVersionNumber}, branch {info.DriverBranch})",
            $"VBIOS: {info.VbiosVersion}",
            $"PCI: {info.DeviceId & 0xFFFF:X4}:{info.DeviceId >> 16:X4}, subsystem 0x{info.SubsystemId:X8}, rev 0x{info.RevisionId:X}",
            $"Memory: {t.MemoryUsedMB}/{t.MemoryTotalMB} MB, shared {t.SharedMemoryMB} MB",
            $"Temperature: {(t.HasTemperature ? t.TemperatureC + " C" : "N/A")}",
            $"Utilization: {(t.HasUtilization ? $"{t.GpuUtilization:0}%" : "N/A")}",
            $"Clocks: core {t.CoreClockMHz} MHz, memory {t.MemoryClockMHz} MHz",
            $"Display: {api.PrimaryDisplay?.Name ?? "N/A"}, DVC {api.PrimaryDisplay?.DvcCurrent.ToString() ?? "N/A"}%",
            $"NVAPI error: {NvContext.Error ?? "none"}");
    }

    private void BuildCapabilities(NvApi? api, GpuTelemetry t)
    {
        _capabilities.Children.Clear();
        if (api == null)
        {
            var err = Ui.T("NVAPI 初始化失败，无法检测显卡能力。", 12.5, Palette.Red);
            err.Margin = new Thickness(0, 8, 0, 8);
            _capabilities.Children.Add(err);
            return;
        }

        AddCapability("温度传感器", t.HasTemperature ? $"{t.TemperatureC}°C" : "未提供", t.HasTemperature);
        AddCapability("GPU 占用率", t.HasUtilization ? Loc.F("核心 {0}% · 显存 {1}%", t.GpuUtilization.ToString("0"), t.MemoryUtilization.ToString("0")) : "当前驱动未提供", t.HasUtilization);
        AddCapability("时钟频率", t.HasClocks ? Loc.F("核心 {0} MHz · 显存 {1} MHz", t.CoreClockMHz, t.MemoryClockMHz) : "当前驱动未提供", t.HasClocks);
        AddCapability("显存信息", t.HasMemory ? Loc.F("{0} / {1} MB 已用", t.MemoryUsedMB, t.MemoryTotalMB) : "未提供", t.HasMemory);
        AddCapability("风扇转速", t.HasFan ? $"{t.FanRpm} RPM" : "此显卡 / 驱动未暴露转速传感器", t.HasFan);
        bool dvcOk = api.PrimaryDisplay?.DvcAvailable == true;
        AddCapability("NVIDIA 数字振动", dvcOk ? Loc.F("当前 {0}%，范围 {1}–{2}", api.PrimaryDisplay!.DvcCurrent, api.PrimaryDisplay.DvcMin, api.PrimaryDisplay.DvcMax) : "当前显示输出不可用（可能由核显驱动内屏）", dvcOk);
        AddCapability("风扇控制", t.CanControlFan ? Loc.F("可用 · {0} 个风扇，支持手动转速", t.FanCount) : t.HasFan ? Loc.F("仅可读取转速（{0}），驱动未开放控制", t.FanBackend) : "当前显卡 / 驱动未暴露风扇接口", t.CanControlFan);
        AddCapability("3D 驱动设置 (DRS)", Loc.F("{0} 项常用设置 · 支持全局与按程序配置", DrsCatalog.All.Count), true);
        AddCapability("显示输出", "分辨率与刷新率通过 Win32 显示 API 控制", true);
    }

    private void AddCapability(string name, string detail, bool ok)
    {
        var grid = new Grid { Padding = new Thickness(0, 7, 0, 7), ColumnSpacing = 10 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var dot = new Ellipse { Width = 7, Height = 7, Fill = ok ? Palette.AccentBright : Palette.TextTertiary, VerticalAlignment = VerticalAlignment.Center };
        grid.Children.Add(dot);

        var texts = Ui.V(1);
        texts.Children.Add(Ui.T(name, 13, Palette.TextPrimary, FontWeights.SemiBold, false));
        texts.Children.Add(Ui.T(detail, 11.5, Palette.TextTertiary, null, false));
        texts.Margin = new Thickness(2, 0, 0, 0);
        Grid.SetColumn(texts, 1);
        grid.Children.Add(texts);

        var badge = Ui.Badge(ok ? "可用" : "不支持", ok ? Palette.AccentBright : Palette.TextSecondary);
        Grid.SetColumn(badge, 2);
        grid.Children.Add(badge);
        _capabilities.Children.Add(grid);
    }

    private void CopyDiagnostics()
    {
        try
        {
            if (string.IsNullOrEmpty(_diagnostics)) return;
            var dp = new DataPackage();
            dp.SetText(_diagnostics);
            Clipboard.SetContent(dp);
            _copyStatus.Text = Loc.T("诊断信息已复制到剪贴板");
            _copyStatus.Foreground = Palette.AccentBright;
        }
        catch (Exception ex)
        {
            _copyStatus.Text = Loc.F("复制失败：{0}", ex.Message);
            _copyStatus.Foreground = Palette.Red;
        }
    }
}
