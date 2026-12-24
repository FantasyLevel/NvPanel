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
    private readonly TextBlock _heroName = Ui.T("NVIDIA GPU", 26, Palette.TextPrimary, FontWeights.SemiBold);
    private readonly TextBlock _heroSub = Ui.T("", 13, Palette.TextSecondary);
    private readonly TextBlock _chipDriver = Ui.T("Driver —", 11.5, Palette.TextPrimary, FontWeights.SemiBold, false);
    private readonly TextBlock _chipVbios = Ui.T("VBIOS —", 11.5, Palette.TextPrimary, FontWeights.SemiBold, false);
    private readonly TextBlock _chipPci = Ui.T("PCI —", 11.5, Palette.TextPrimary, FontWeights.SemiBold, false);

    private readonly Dictionary<string, TextBlock> _info = new();
    private readonly StackPanel _capabilities = Ui.V(0);
    private readonly TextBlock _copyStatus = Ui.T("", 11.5, Palette.TextTertiary);
    private string _diagnostics = "";
    private readonly Border _headerBadge = Ui.Badge("Driver —", Palette.AccentBright);
    private readonly TextBlock _headerBadgeText = Ui.T("Driver —", 11.5, Palette.AccentBright, FontWeights.SemiBold, false);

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

        page.Children.Add(Ui.PageHeader("Driver", "Hardware, driver version and NVAPI capability check", _headerBadge));

        // Hero
        var heroGrid = new Grid();
        heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var left = Ui.V(8);
        var badgeRow = Ui.H(8);
        badgeRow.Children.Add(Ui.Badge("NVIDIA", Palette.AccentBright));
        badgeRow.Children.Add(Ui.Badge("NVAPI connected", Palette.Blue));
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
        hwHead.Children.Add(Ui.T("Hardware & Driver", 15, Palette.TextPrimary, FontWeights.SemiBold, false));
        hwStack.Children.Add(hwHead);
        hwStack.Children.Add(Ui.Divider(10, 6));
        string[] keys = { "gpu", "driver", "branch", "vbios", "pci", "subsystem", "vram", "shared" };
        string[] labels = { "GPU", "Driver version", "Driver branch", "VBIOS version", "PCI device ID", "Subsystem ID", "Dedicated VRAM", "Shared system memory" };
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
        capHead.Children.Add(Ui.T("NVAPI Capabilities", 15, Palette.TextPrimary, FontWeights.SemiBold, false));
        capStack.Children.Add(capHead);
        capStack.Children.Add(Ui.Divider(10, 6));
        capStack.Children.Add(_capabilities);
        var capCard = Ui.Card(capStack, new Thickness(20, 16, 20, 14));
        Grid.SetColumn(capCard, 1);
        cols.Children.Add(capCard);
        page.Children.Add(cols);

        // Tools card
        var tools = Ui.V(0);
        tools.Children.Add(Ui.T("Tools & Notes", 15, Palette.TextPrimary, FontWeights.SemiBold, false));
        var btnRow = Ui.H(10);
        btnRow.Margin = new Thickness(0, 12, 0, 0);
        var legacyBtn = Ui.PrimaryButton("Open Classic Control Panel", "\uE8A7");
        legacyBtn.Click += (_, _) => LegacyTools.OpenLegacyControlPanel();
        var winBtn = Ui.GhostButton("Windows display settings", "\uE7F4");
        winBtn.Click += (_, _) => LegacyTools.OpenWindowsDisplaySettings();
        var copyBtn = Ui.GhostButton("Copy diagnostics", "\uE8C8");
        copyBtn.Click += (_, _) => CopyDiagnostics();
        btnRow.Children.Add(legacyBtn);
        btnRow.Children.Add(winBtn);
        btnRow.Children.Add(copyBtn);
        tools.Children.Add(btnRow);
        _copyStatus.Margin = new Thickness(2, 8, 0, 0);
        tools.Children.Add(_copyStatus);
        var note = Ui.T(Loc.F("NV Panel {0} · Independent third-party UI. Reads and writes settings through NVAPI provided by the installed NVIDIA driver; not affiliated with NVIDIA. All 3D settings are stored in the driver's own profile database and remain after uninstalling this app.", AppVersion.Display), 11.5, Palette.TextTertiary);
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
        _headerBadgeText.Text = Loc.F("Driver {0}", api?.Info.DriverVersion ?? "—");

        if (api == null)
        {
            _heroName.Text = Loc.T("No NVIDIA GPU detected");
            _heroSub.Text = NvContext.Error ?? Loc.T("NVAPI initialization failed");
            foreach (var tb in _info.Values) tb.Text = "—";
            BuildCapabilities(null, t);
            return;
        }

        var info = api.Info;
        _heroName.Text = info.DisplayName;
        _heroSub.Text = Loc.F("Driver {0}  ·  branch {1}", info.DriverVersion, info.DriverBranch) + (t.HasMemory ? Loc.F("  ·  {0} MB VRAM", t.MemoryTotalMB) : "");
        _chipDriver.Text = Loc.F("Driver {0}", info.DriverVersion);
        _chipVbios.Text = Loc.F("VBIOS {0}", info.VbiosVersion);
        _chipPci.Text = $"PCI {info.DeviceId & 0xFFFF:X4}:{info.DeviceId >> 16:X4}";

        string vendor = $"{info.DeviceId & 0xFFFF:X4}";
        string device = $"{info.DeviceId >> 16:X4}";
        _info["gpu"].Text = info.DisplayName;
        _info["driver"].Text = Loc.F("{0}  (internal build {1})", info.DriverVersion, info.DriverVersionNumber);
        _info["branch"].Text = string.IsNullOrEmpty(info.DriverBranch) ? "—" : info.DriverBranch;
        _info["vbios"].Text = info.VbiosVersion;
        _info["pci"].Text = Loc.F("{0}  (vendor {1} · device {2})", $"{vendor}:{device}", vendor, device);
        _info["subsystem"].Text = Loc.F("0x{0:X8}  ·  rev 0x{1:X}", info.SubsystemId, info.RevisionId);
        _info["vram"].Text = t.HasMemory ? $"{t.MemoryTotalMB} MB" : "—";
        _info["shared"].Text = t.HasMemory && t.SharedMemoryMB > 0 ? $"{t.SharedMemoryMB} MB" : "—";

        BuildCapabilities(api, t);

        _diagnostics = string.Join(Environment.NewLine,
            Loc.T("NV Panel Diagnostics"),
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
            var err = Ui.T("NVAPI initialization failed; capabilities cannot be checked.", 12.5, Palette.Red);
            err.Margin = new Thickness(0, 8, 0, 8);
            _capabilities.Children.Add(err);
            return;
        }

        AddCapability("Temperature sensor", t.HasTemperature ? $"{t.TemperatureC}°C" : "Not available", t.HasTemperature);
        AddCapability("GPU usage", t.HasUtilization ? Loc.F("Core {0}% · VRAM {1}%", t.GpuUtilization.ToString("0"), t.MemoryUtilization.ToString("0")) : "Not provided by the driver", t.HasUtilization);
        AddCapability("Clocks", t.HasClocks ? Loc.F("Core {0} MHz · Memory {1} MHz", t.CoreClockMHz, t.MemoryClockMHz) : "Not provided by the driver", t.HasClocks);
        AddCapability("VRAM info", t.HasMemory ? Loc.F("{0} / {1} MB used", t.MemoryUsedMB, t.MemoryTotalMB) : "Not available", t.HasMemory);
        AddCapability("Fan speed", t.HasFan ? $"{t.FanRpm} RPM" : "No tachometer exposed by this GPU / driver", t.HasFan);
        bool dvcOk = api.PrimaryDisplay?.DvcAvailable == true;
        AddCapability("NVIDIA Digital Vibrance", dvcOk ? Loc.F("Current {0}%, range {1}–{2}", api.PrimaryDisplay!.DvcCurrent, api.PrimaryDisplay.DvcMin, api.PrimaryDisplay.DvcMax) : "Unavailable on this output (internal display may be driven by the iGPU)", dvcOk);
        AddCapability("Fan Control", t.CanControlFan ? Loc.F("Available · {0} fan(s), manual control supported", t.FanCount) : t.HasFan ? Loc.F("Read-only ({0}); control not exposed", t.FanBackend) : "No fan interface exposed by this GPU / driver", t.CanControlFan);
        AddCapability("3D driver settings (DRS)", Loc.F("{0} common settings · global and per-program", DrsCatalog.All.Count), true);
        AddCapability("Display output", "Resolution and refresh rate via Win32 display API", true);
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

        var badge = Ui.Badge(ok ? "Available" : "Not supported", ok ? Palette.AccentBright : Palette.TextSecondary);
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
            _copyStatus.Text = Loc.T("Diagnostics copied to clipboard");
            _copyStatus.Foreground = Palette.AccentBright;
        }
        catch (Exception ex)
        {
            _copyStatus.Text = Loc.F("Copy failed: {0}", ex.Message);
            _copyStatus.Foreground = Palette.Red;
        }
    }
}
