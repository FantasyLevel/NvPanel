using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using NvPanel.Core;
using Microsoft.UI.Text;
using Windows.Foundation;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace NvPanel.Views;

public sealed class OverviewPage : UserControl
{
    private readonly Action<string> _navigate;
    private Grid _statsGrid = null!;
    private Grid _bottomGrid = null!;
    private Border _displayCard = null!;
    private Border _actionsCard = null!;
    private Button _manageDisplayButton = null!;
    private Button _go3DButton = null!;

    private readonly TextBlock _heroName = Ui.T("NVIDIA GPU", 32, Palette.TextPrimary, FontWeights.SemiBold);
    private readonly TextBlock _heroSub = Ui.T("", 13.5, Palette.TextSecondary);
    private readonly TextBlock _chipDriver = Ui.T("Driver —", 11.5, Palette.TextPrimary, FontWeights.SemiBold, false);
    private readonly TextBlock _chipVbios = Ui.T("VBIOS —", 11.5, Palette.TextPrimary, FontWeights.SemiBold, false);
    private readonly TextBlock _chipPci = Ui.T("PCI —", 11.5, Palette.TextPrimary, FontWeights.SemiBold, false);

    private readonly TextBlock _tempText = Ui.T("—", 38, Palette.AccentBright, FontWeights.SemiBold, false);
    private readonly TextBlock _tempUnit = Ui.T("°C", 16, Palette.TextSecondary, FontWeights.SemiBold, false);
    private readonly TextBlock _tempRange = Ui.T("", 11, Palette.TextTertiary, false);
    private readonly Path _gaugeArc;
    private readonly PathFigure _gaugeFigure;

    private readonly TextBlock _gpuValue = Ui.T("—", 24, Palette.TextPrimary, FontWeights.SemiBold, false);
    private readonly TextBlock _gpuSub = Ui.T("Real-time 3D engine load", 11.5, Palette.TextTertiary);
    private readonly ProgressBar _gpuBar = Ui.Bar(Palette.AccentBright);

    private readonly TextBlock _memValue = Ui.T("—", 24, Palette.TextPrimary, FontWeights.SemiBold, false);
    private readonly TextBlock _memSub = Ui.T("", 11.5, Palette.TextTertiary);
    private readonly ProgressBar _memBar = Ui.Bar(Palette.Blue);

    private readonly TextBlock _coreValue = Ui.T("—", 24, Palette.TextPrimary, FontWeights.SemiBold, false);
    private readonly TextBlock _coreSub = Ui.T("Live core clock", 11.5, Palette.TextTertiary);
    private readonly TextBlock _vramValue = Ui.T("—", 24, Palette.TextPrimary, FontWeights.SemiBold, false);
    private readonly TextBlock _vramSub = Ui.T("Live memory clock", 11.5, Palette.TextTertiary);

    private readonly TextBlock _dispMode = Ui.T("—", 25, Palette.TextPrimary, FontWeights.SemiBold, false);
    private readonly TextBlock _dispSub = Ui.T("", 12.5, Palette.TextSecondary);
    private readonly TextBlock _dispMonitor = Ui.T("—", 12.5, Palette.TextPrimary, FontWeights.SemiBold);
    private readonly TextBlock _dispAdapter = Ui.T("—", 12.5, Palette.TextPrimary, FontWeights.SemiBold);
    private readonly TextBlock _dispDvc = Ui.T("—", 12.5, Palette.TextPrimary, FontWeights.SemiBold);
    private readonly TextBlock _actionStatus = Ui.T("", 11.5, Palette.TextSecondary);

    public OverviewPage(Action<string> navigate)
    {
        _navigate = navigate;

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

        // Header
        var liveBadge = Ui.H(8);
        liveBadge.Children.Add(new Ellipse { Width = 7, Height = 7, Fill = Palette.AccentBright, VerticalAlignment = VerticalAlignment.Center });
        liveBadge.Children.Add(Ui.T("Live monitoring", 12, Palette.TextSecondary, FontWeights.SemiBold, false));
        page.Children.Add(Ui.PageHeader("Overview", "Live GPU status, display output and quick actions", Ui.Card(liveBadge, new Thickness(10, 4, 10, 4), radius: 8)));

        // Gauge geometry (drawn in a 150x150 canvas)
        _gaugeFigure = new PathFigure { StartPoint = new Point(75, 9), IsClosed = false };
        _gaugeArc = new Path
        {
            Stroke = Palette.AccentBright,
            StrokeThickness = 8,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
        };
        _gaugeFigure.Segments.Add(new ArcSegment { Point = new Point(75, 141), Size = new Size(66, 66), SweepDirection = SweepDirection.Clockwise, IsLargeArc = false });
        _gaugeArc.Data = new PathGeometry { Figures = { _gaugeFigure } };

        // Hero card
        var heroGrid = new Grid();
        heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var heroLeft = Ui.V(11);
        heroLeft.VerticalAlignment = VerticalAlignment.Center;
        var brandRow = Ui.H(8);
        brandRow.Children.Add(Ui.Badge("NVIDIA", Palette.AccentBright));
        brandRow.Children.Add(Ui.T("NVAPI connected", 11.5, Palette.TextSecondary, FontWeights.SemiBold, false));
        heroLeft.Children.Add(brandRow);
        heroLeft.Children.Add(_heroName);
        heroLeft.Children.Add(_heroSub);

        var chips = Ui.H(8);
        chips.Children.Add(MiniChip(_chipDriver));
        chips.Children.Add(MiniChip(_chipVbios));
        chips.Children.Add(MiniChip(_chipPci));
        heroLeft.Children.Add(chips);
        heroGrid.Children.Add(heroLeft);

        var gaugeHolder = new Grid { Width = 150, Height = 150, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var canvas = new Canvas { Width = 150, Height = 150 };
        // WinUI draws an Ellipse stroke inside its layout box. With Width=140 and StrokeThickness=8 the
        // stroke spans radius 62..70 (centreline 66), matching the green arc (centreline 66, stroke 8).
        var track = new Ellipse { Width = 140, Height = 140, Stroke = Palette.Tint(0x1A), StrokeThickness = 8 };
        Canvas.SetLeft(track, 5);
        Canvas.SetTop(track, 5);
        canvas.Children.Add(track);
        canvas.Children.Add(_gaugeArc);
        gaugeHolder.Children.Add(canvas);
        var gaugeText = Ui.V(0);
        gaugeText.HorizontalAlignment = HorizontalAlignment.Center;
        gaugeText.VerticalAlignment = VerticalAlignment.Center;
        var tempRow = Ui.H(1);
        tempRow.HorizontalAlignment = HorizontalAlignment.Center;
        tempRow.Children.Add(_tempText);
        _tempUnit.Margin = new Thickness(1, 10, 0, 0);
        _tempUnit.VerticalAlignment = VerticalAlignment.Bottom;
        tempRow.Children.Add(_tempUnit);
        gaugeText.Children.Add(tempRow);
        var tempLabel = Ui.T("GPU temperature", 11.5, Palette.TextSecondary, FontWeights.SemiBold, false);
        tempLabel.HorizontalAlignment = HorizontalAlignment.Center;
        gaugeText.Children.Add(tempLabel);
        gaugeHolder.Children.Add(gaugeText);

        // The sensor range is shown below the ring, outside the circle, so it can never collide with the arc
        // regardless of language / text length.
        var gaugeColumn = Ui.V(2);
        gaugeColumn.HorizontalAlignment = HorizontalAlignment.Center;
        gaugeColumn.VerticalAlignment = VerticalAlignment.Center;
        gaugeColumn.Margin = new Thickness(22, 0, 6, 0);
        gaugeColumn.Children.Add(gaugeHolder);
        _tempRange.HorizontalAlignment = HorizontalAlignment.Center;
        _tempRange.Margin = new Thickness(0, 2, 0, 0);
        gaugeColumn.Children.Add(_tempRange);
        Grid.SetColumn(gaugeColumn, 1);
        heroGrid.Children.Add(gaugeColumn);

        var hero = Ui.Card(heroGrid, new Thickness(26, 14, 26, 14), Palette.HeroBackground(), Palette.HeroBorder(), 20);
        page.Children.Add(hero);

        // Stats row
        _statsGrid = new Grid { ColumnSpacing = 14 };
        for (int i = 0; i < 4; i++) _statsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _statsGrid.Children.Add(StatCard(0, "GPU", Palette.AccentBright, "GPU Usage", _gpuValue, _gpuSub, _gpuBar, "GPU"));
        _statsGrid.Children.Add(StatCard(1, "VRAM", Palette.Blue, "VRAM Usage", _memValue, _memSub, _memBar, "VRAM"));
        _statsGrid.Children.Add(StatCard(2, "CLK", Palette.Amber, "Core clock", _coreValue, _coreSub, null, "Core"));
        _statsGrid.Children.Add(StatCard(3, "MEM", Palette.Purple, "Memory clock", _vramValue, _vramSub, null, "VRAM"));
        page.Children.Add(_statsGrid);

        // Bottom row
        _bottomGrid = new Grid { ColumnSpacing = 14 };
        _bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.2, GridUnitType.Star) });
        _bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _displayCard = BuildDisplayCard();
        _bottomGrid.Children.Add(_displayCard);
        _actionsCard = BuildActionsCard();
        Grid.SetColumn(_actionsCard, 1);
        _bottomGrid.Children.Add(_actionsCard);
        page.Children.Add(_bottomGrid);

        Content = root;
        ApplyVisibilitySettings(AppSettings.Current);
        NvContext.Updated += OnUpdated;
        Unloaded += (_, _) => NvContext.Updated -= OnUpdated;
        Loaded += (_, _) => { NvContext.Updated -= OnUpdated; NvContext.Updated += OnUpdated; UpdateTelemetry(); };
    }

    private static Border MiniChip(TextBlock text)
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

    private static Border StatCard(int column, string tile, SolidColorBrush accent, string label, TextBlock value, TextBlock sub, ProgressBar? bar, string tileLabel)
    {
        var stack = Ui.V(9);
        var top = Ui.H(12);
        top.Children.Add(Ui.IconTile(tile, accent, 38, 38, 10.5));
        var texts = Ui.V(1);
        texts.Children.Add(Ui.T(label, 12, Palette.TextSecondary, FontWeights.SemiBold, false));
        texts.Children.Add(value);
        top.Children.Add(texts);
        stack.Children.Add(top);
        if (bar != null)
        {
            stack.Children.Add(bar);
            stack.Children.Add(sub);
        }
        else
        {
            var spacer = new Border { Height = 16 };
            stack.Children.Add(sub);
        }
        var card = Ui.Card(stack, new Thickness(18, 14, 18, 14));
        card.MinHeight = 124;
        Grid.SetColumn(card, column);
        return card;
    }

    private Border BuildDisplayCard()
    {
        var stack = Ui.V(0);
        var head = Ui.H(10);
        head.Children.Add(Ui.DisplayIconTile(Palette.Blue, 34, 34, 20));
        var headTexts = Ui.V(1);
        headTexts.Children.Add(Ui.T("Current Display", 15, Palette.TextPrimary, FontWeights.SemiBold, false));
        headTexts.Children.Add(Ui.T("Primary display output mode", 11.5, Palette.TextTertiary, false));
        head.Children.Add(headTexts);
        stack.Children.Add(head);

        var modeStack = Ui.V(2);
        modeStack.Margin = new Thickness(0, 11, 0, 0);
        modeStack.Children.Add(_dispMode);
        modeStack.Children.Add(_dispSub);
        stack.Children.Add(modeStack);

        stack.Children.Add(Ui.Divider(10, 8));

        var rows = new Grid { RowSpacing = 6, ColumnSpacing = 12 };
        rows.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        rows.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        AddInfoRow(rows, 0, "Display device", _dispMonitor);
        AddInfoRow(rows, 1, "Adapter", _dispAdapter);
        AddInfoRow(rows, 2, "Digital Vibrance", _dispDvc);
        stack.Children.Add(rows);

        _manageDisplayButton = Ui.GhostButton("Manage display", "\uE7F4");
        _manageDisplayButton.Margin = new Thickness(0, 11, 0, 0);
        _manageDisplayButton.Click += (_, _) => _navigate("display");
        stack.Children.Add(_manageDisplayButton);

        return Ui.Card(stack, new Thickness(20, 15, 20, 15));
    }

    private static void AddInfoRow(Grid grid, int row, string label, TextBlock value)
    {
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var lab = Ui.T(label, 12, Palette.TextTertiary, FontWeights.Normal, false);
        Grid.SetRow(lab, row);
        grid.Children.Add(lab);
        Grid.SetRow(value, row);
        Grid.SetColumn(value, 1);
        grid.Children.Add(value);
    }

    private Border BuildActionsCard()
    {
        var stack = Ui.V(7);
        var head = Ui.H(10);
        head.Children.Add(Ui.IconTile("⚡", Palette.Amber, 34, 34, 15));
        var headTexts = Ui.V(1);
        headTexts.Children.Add(Ui.T("Quick Actions", 15, Palette.TextPrimary, FontWeights.SemiBold, false));
        headTexts.Children.Add(Ui.T("Shortcuts and one-click maintenance", 11.5, Palette.TextTertiary, false));
        head.Children.Add(headTexts);
        stack.Children.Add(head);

        _go3DButton = Ui.GhostButton("Adjust 3D settings", "\uE713");
        _go3DButton.HorizontalAlignment = HorizontalAlignment.Stretch;
        _go3DButton.Margin = new Thickness(0, 8, 0, 0);
        _go3DButton.Click += (_, _) => _navigate("settings");
        stack.Children.Add(_go3DButton);

        var reset = Ui.GhostButton("Reset global 3D defaults", "\uE777");
        reset.HorizontalAlignment = HorizontalAlignment.Stretch;
        reset.Click += async (_, _) =>
        {
            reset.IsEnabled = false;
            _actionStatus.Text = Loc.T("Restoring defaults…");
            try
            {
                await NvDrs.ResetProfileAsync(null);
                _actionStatus.Text = Loc.T("Global 3D settings restored to defaults");
            }
            catch (Exception ex)
            {
                _actionStatus.Text = Loc.F("Action failed: {0}", ex.Message);
            }
            reset.IsEnabled = true;
        };
        stack.Children.Add(reset);

        var winDisplay = Ui.GhostButton("Windows display settings", "\uE7F4");
        winDisplay.HorizontalAlignment = HorizontalAlignment.Stretch;
        winDisplay.Click += (_, _) => LegacyTools.OpenWindowsDisplaySettings();
        stack.Children.Add(winDisplay);

        var legacy = Ui.GhostButton("Classic NVIDIA Control Panel", "\uE8A7");
        legacy.HorizontalAlignment = HorizontalAlignment.Stretch;
        legacy.Click += (_, _) => LegacyTools.OpenLegacyControlPanel();
        stack.Children.Add(legacy);

        _actionStatus.Margin = new Thickness(2, 2, 0, 0);
        stack.Children.Add(_actionStatus);

        return Ui.Card(stack, new Thickness(20, 15, 20, 15));
    }

    public void ApplyVisibilitySettings(AppSettings cfg)
    {
        _statsGrid.SetVisible(cfg.ShowOverviewStats);
        _displayCard.SetVisible(cfg.ShowDisplayCard);
        _actionsCard.SetVisible(cfg.ShowQuickActions);
        _manageDisplayButton.SetVisible(cfg.ShowDisplayPage);
        _go3DButton.SetVisible(cfg.Show3DPage);
        _bottomGrid.SetVisible(cfg.ShowDisplayCard || cfg.ShowQuickActions);

        if (cfg.ShowDisplayCard && cfg.ShowQuickActions)
        {
            _bottomGrid.ColumnDefinitions[0].Width = new GridLength(1.2, GridUnitType.Star);
            _bottomGrid.ColumnDefinitions[1].Width = new GridLength(1, GridUnitType.Star);
            Grid.SetColumn(_displayCard, 0);
            Grid.SetColumn(_actionsCard, 1);
        }
        else if (cfg.ShowDisplayCard)
        {
            _bottomGrid.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);
            _bottomGrid.ColumnDefinitions[1].Width = new GridLength(0);
        }
        else if (cfg.ShowQuickActions)
        {
            _bottomGrid.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);
            _bottomGrid.ColumnDefinitions[1].Width = new GridLength(0);
            Grid.SetColumn(_actionsCard, 0);
        }
    }

    public void OnActivated()
    {
        UpdateTelemetry();
        RefreshDisplayInfo();
    }

    private void OnUpdated()
    {
        if (Visibility == Visibility.Visible)
        {
            UpdateTelemetry();
            RefreshDisplayInfo();
        }
    }

    private void RefreshDisplayInfo()
    {
        try
        {
            var st = DisplayNative.GetState();
            _dispMode.Text = $"{st.Width} × {st.Height}";
            _dispSub.Text = Loc.F("{0} Hz  ·  {1}-bit color  ·  {2}", st.RefreshRate, st.BitsPerPixel, st.DeviceName.Replace(@"\\.\", ""));
            _dispMonitor.Text = st.MonitorName;
            _dispAdapter.Text = st.AdapterName;
        }
        catch { /* ignore */ }

        var dvc = NvContext.Api?.PrimaryDisplay;
        _dispDvc.Text = dvc == null ? "—" : !dvc.DvcAvailable ? Loc.T("Unavailable on this output") : Loc.F("{0}%  (default {1}%)", dvc.DvcCurrent, dvc.DvcDefault);
    }

    private void UpdateTelemetry()
    {
        var api = NvContext.Api;
        if (api == null)
        {
            _heroName.Text = Loc.T("No NVIDIA GPU detected");
            _heroSub.Text = Loc.T("NVAPI initialization failed");
            _chipDriver.Text = Loc.T("Driver —");
            _chipVbios.Text = Loc.T("VBIOS —");
            _chipPci.Text = Loc.T("PCI —");
            _tempText.Text = "—";
            _gpuValue.Text = "—";
            _memValue.Text = "—";
            _coreValue.Text = "—";
            _vramValue.Text = "—";
            return;
        }

        var info = api.Info;
        _heroName.Text = info.DisplayName;
        _heroSub.Text = NvContext.Telemetry.HasMemory
            ? Loc.F("NVIDIA GPU  ·  {0} MB VRAM  ·  Driver {1}", NvContext.Telemetry.MemoryTotalMB, info.DriverVersion)
            : "NVIDIA GPU  ·  " + Loc.F("Driver {0}", info.DriverVersion);
        _chipDriver.Text = Loc.F("Driver {0}", info.DriverVersion);
        _chipVbios.Text = Loc.F("VBIOS {0}", info.VbiosVersion);
        _chipPci.Text = $"PCI {info.DeviceId & 0xFFFF:X4}:{info.DeviceId >> 16:X4}";

        var t = NvContext.Telemetry;
        if (t.HasTemperature)
        {
            _tempText.Text = t.TemperatureC.ToString();
            var color = t.TemperatureC >= 85 ? Palette.Red : t.TemperatureC >= 70 ? Palette.Amber : Palette.AccentBright;
            _tempText.Foreground = color;
            _gaugeArc.Stroke = color;
            _tempRange.Text = Loc.F("Range {0}–{1}°C", t.TemperatureMin, t.TemperatureMax);
            UpdateGauge(t.TemperatureC, t.TemperatureMin, t.TemperatureMax);
        }
        else
        {
            _tempText.Text = "—";
            _tempRange.Text = Loc.T("Temperature sensor unavailable");
            _gaugeFigure.Segments.Clear();
            _gaugeFigure.Segments.Add(new ArcSegment { Point = new Point(75, 9), Size = new Size(66, 66), SweepDirection = SweepDirection.Clockwise });
        }

        if (t.HasUtilization)
        {
            _gpuValue.Text = $"{t.GpuUtilization:0}%";
            _gpuBar.Value = Math.Clamp(t.GpuUtilization, 0, 100);
            _gpuSub.Text = Loc.F("3D engine  ·  framebuffer {0}%", t.MemoryUtilization.ToString("0"));
        }
        else if (t.HasClocks)
        {
            var load = Math.Clamp(t.CoreClockMHz / 8.0, 0, 100);
            _gpuValue.Text = $"{load:0}%";
            _gpuBar.Value = load;
        }

        if (t.HasMemory)
        {
            _memValue.Text = $"{t.MemoryUsedMB} MB";
            _memSub.Text = Loc.F("{0} MB total  ·  {1:0.#}% used", t.MemoryTotalMB, Math.Clamp(t.MemoryUsedMB * 100.0 / Math.Max(1, t.MemoryTotalMB), 0, 100));
            _memBar.Value = Math.Clamp(t.MemoryUsedMB * 100.0 / Math.Max(1, t.MemoryTotalMB), 0, 100);
        }

        if (t.HasClocks)
        {
            _coreValue.Text = $"{t.CoreClockMHz} MHz";
            _coreSub.Text = t.CoreClockMHz > 0 && t.CoreClockMHz < 350 ? Loc.T("Low-power idle clock") : Loc.T("Live core clock");
            _vramValue.Text = $"{t.MemoryClockMHz} MHz";
            _vramSub.Text = Loc.T("Live memory clock");
        }
    }

    private void UpdateGauge(int value, int min, int max)
    {
        double span = Math.Max(1, max - min);
        double fraction = Math.Clamp((value - min) / span, 0.03, 0.995);
        double angle = (-90 + 360 * fraction) * Math.PI / 180.0;
        var end = new Point(75 + 66 * Math.Cos(angle), 75 + 66 * Math.Sin(angle));
        _gaugeFigure.Segments.Clear();
        _gaugeFigure.Segments.Add(new ArcSegment
        {
            Point = end,
            Size = new Size(66, 66),
            IsLargeArc = fraction > 0.5,
            SweepDirection = SweepDirection.Clockwise,
        });
    }
}
