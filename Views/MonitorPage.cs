using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;
using XEllipse = Microsoft.UI.Xaml.Shapes.Ellipse;
using XRectangle = Microsoft.UI.Xaml.Shapes.Rectangle;

namespace NvPanel.Views;

/// <summary>Task-Manager-style GPU-only monitor: live graphs with a rolling 60-second history.</summary>
public sealed class MonitorPage : UserControl
{
    private readonly HistoryGraph _gpuGraph;
    private readonly HistoryGraph _vramGraph;
    private readonly HistoryGraph _tempGraph;
    private readonly HistoryGraph _coreGraph;
    private readonly HistoryGraph _memGraph;

    private readonly TextBlock _gpuValue = Ui.T("—", 26, Palette.TextPrimary, FontWeights.SemiBold, false);
    private readonly TextBlock _gpuSub = Ui.T("", 11, Palette.TextTertiary, null, false);
    private readonly TextBlock _eng3d = Ui.T("—", 16, Palette.TextPrimary, FontWeights.SemiBold, false);
    private readonly TextBlock _engMemCtrl = Ui.T("—", 16, Palette.TextPrimary, FontWeights.SemiBold, false);
    private readonly TextBlock _engVideo = Ui.T("—", 16, Palette.TextPrimary, FontWeights.SemiBold, false);
    private readonly TextBlock _engBus = Ui.T("—", 16, Palette.TextPrimary, FontWeights.SemiBold, false);

    private readonly TextBlock _vramValue = Ui.T("—", 22, Palette.TextPrimary, FontWeights.SemiBold, false);
    private readonly TextBlock _vramSub = Ui.T("", 11, Palette.TextTertiary, null, false);
    private readonly TextBlock _tempValue = Ui.T("—", 22, Palette.TextPrimary, FontWeights.SemiBold, false);
    private readonly TextBlock _tempSub = Ui.T("", 11, Palette.TextTertiary, null, false);
    private readonly TextBlock _coreValue = Ui.T("—", 22, Palette.TextPrimary, FontWeights.SemiBold, false);
    private readonly TextBlock _coreSub = Ui.T("", 11, Palette.TextTertiary, null, false);
    private readonly TextBlock _memValue = Ui.T("—", 22, Palette.TextPrimary, FontWeights.SemiBold, false);
    private readonly TextBlock _memSub = Ui.T("", 11, Palette.TextTertiary, null, false);
    private readonly TextBlock _rateText = Ui.T("", 11.5, Palette.TextTertiary);

    public MonitorPage()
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

        var badge = Ui.Card(Ui.T("1 min history", 12, Palette.TextSecondary, FontWeights.SemiBold, false), new Thickness(10, 4, 10, 4), radius: 8);
        page.Children.Add(Ui.PageHeader("Monitor", "Task-Manager-style live GPU monitoring with a rolling 1-minute history; sampling rate follows the telemetry setting.", badge));

        // ---------- GPU utilization (full width) ----------
        _gpuValue.HorizontalAlignment = HorizontalAlignment.Right;
        _gpuSub.HorizontalAlignment = HorizontalAlignment.Right;
        _gpuGraph = new HistoryGraph(Palette.AccentBright.Color, 100, autoScale: false, minAutoMax: 100, v => $"{v:0}%", 150);
        var gpuCard = Ui.V(12);
        gpuCard.Children.Add(BuildHeader("GPU", Palette.AccentBright, "GPU utilization", "3D engine / framebuffer / video engine / bus", _gpuValue, _gpuSub));
        gpuCard.Children.Add(_gpuGraph);

        var engines = new Grid { ColumnSpacing = 14 };
        for (int i = 0; i < 4; i++) engines.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        AddEngineCell(engines, 0, "3D engine", _eng3d);
        AddEngineCell(engines, 1, "Framebuffer", _engMemCtrl);
        AddEngineCell(engines, 2, "Video engine", _engVideo);
        AddEngineCell(engines, 3, "Bus", _engBus);
        gpuCard.Children.Add(engines);
        page.Children.Add(Ui.Card(gpuCard, new Thickness(20, 16, 20, 16)));

        // ---------- VRAM / Temperature ----------
        var grid = new Grid { ColumnSpacing = 14, RowSpacing = 14 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        _vramValue.HorizontalAlignment = HorizontalAlignment.Right;
        _vramSub.HorizontalAlignment = HorizontalAlignment.Right;
        _vramGraph = new HistoryGraph(Palette.Blue.Color, 2048, autoScale: false, minAutoMax: 1, v => $"{v:0} MB", 132);
        var vramStack = Ui.V(10);
        vramStack.Children.Add(BuildHeader("VRAM", Palette.Blue, "Dedicated GPU memory", "Used / total", _vramValue, _vramSub));
        vramStack.Children.Add(_vramGraph);
        var vramCard = Ui.Card(vramStack, new Thickness(18, 16, 18, 16));
        Grid.SetColumn(vramCard, 0); Grid.SetRow(vramCard, 0);
        grid.Children.Add(vramCard);

        _tempValue.HorizontalAlignment = HorizontalAlignment.Right;
        _tempSub.HorizontalAlignment = HorizontalAlignment.Right;
        _tempGraph = new HistoryGraph(Palette.Amber.Color, 100, autoScale: false, minAutoMax: 100, v => $"{v:0}°C", 132);
        var tempStack = Ui.V(10);
        tempStack.Children.Add(BuildHeader("TEMP", Palette.Amber, "GPU temperature", "Core sensor", _tempValue, _tempSub));
        tempStack.Children.Add(_tempGraph);
        var tempCard = Ui.Card(tempStack, new Thickness(18, 16, 18, 16));
        Grid.SetColumn(tempCard, 1); Grid.SetRow(tempCard, 0);
        grid.Children.Add(tempCard);

        // ---------- Core clock / Memory clock ----------
        _coreValue.HorizontalAlignment = HorizontalAlignment.Right;
        _coreSub.HorizontalAlignment = HorizontalAlignment.Right;
        _coreGraph = new HistoryGraph(Palette.Purple.Color, 1000, autoScale: true, minAutoMax: 1000, v => $"{v:0} MHz", 132);
        var coreStack = Ui.V(10);
        coreStack.Children.Add(BuildHeader("CLK", Palette.Purple, "Core clock", "Live core clock", _coreValue, _coreSub));
        coreStack.Children.Add(_coreGraph);
        var coreCard = Ui.Card(coreStack, new Thickness(18, 16, 18, 16));
        Grid.SetColumn(coreCard, 0); Grid.SetRow(coreCard, 1);
        grid.Children.Add(coreCard);

        var memColor = ThemeManager.ParseHex("#14B8A6");
        _memValue.HorizontalAlignment = HorizontalAlignment.Right;
        _memSub.HorizontalAlignment = HorizontalAlignment.Right;
        _memGraph = new HistoryGraph(memColor, 1000, autoScale: true, minAutoMax: 1000, v => $"{v:0} MHz", 132);
        var memStack = Ui.V(10);
        memStack.Children.Add(BuildHeader("MEM", new SolidColorBrush(memColor), "Memory clock", "Live memory clock", _memValue, _memSub));
        memStack.Children.Add(_memGraph);
        var memCard = Ui.Card(memStack, new Thickness(18, 16, 18, 16));
        Grid.SetColumn(memCard, 1); Grid.SetRow(memCard, 1);
        grid.Children.Add(memCard);

        page.Children.Add(grid);

        var rateRow = Ui.H(8);
        rateRow.Margin = new Thickness(2, 2, 0, 0);
        rateRow.Children.Add(new XEllipse { Width = 7, Height = 7, Fill = Palette.AccentBright, VerticalAlignment = VerticalAlignment.Center });
        rateRow.Children.Add(_rateText);
        page.Children.Add(rateRow);
        Content = root;

        NvContext.Updated += OnUpdated;
        AppSettings.MonitoringChanged += OnMonitoringChanged;
        Loaded += (_, _) =>
        {
            NvContext.Updated -= OnUpdated;
            NvContext.Updated += OnUpdated;
            AppSettings.MonitoringChanged -= OnMonitoringChanged;
            AppSettings.MonitoringChanged += OnMonitoringChanged;
            UpdateRateText();
            UpdateFromTelemetry();
        };
        Unloaded += (_, _) =>
        {
            NvContext.Updated -= OnUpdated;
            AppSettings.MonitoringChanged -= OnMonitoringChanged;
        };
        UpdateRateText();
        UpdateFromTelemetry();
    }

    public void SetVisible(bool visible) => Visibility = visible ? Visibility.Visible : Visibility.Collapsed;

    public void OnActivated() => UpdateFromTelemetry();

    private static Grid BuildHeader(string tile, SolidColorBrush accent, string title, string subtitle, TextBlock value, TextBlock sub)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var tileEl = Ui.IconTile(tile, accent, 34, 34, tile.Length > 3 ? 8 : 10);
        var texts = Ui.V(2);
        texts.Children.Add(Ui.T(title, 14, Palette.TextPrimary, FontWeights.SemiBold, false));
        texts.Children.Add(Ui.T(subtitle, 11.5, Palette.TextTertiary));
        texts.Margin = new Thickness(10, 0, 12, 0);
        texts.VerticalAlignment = VerticalAlignment.Center;

        var valueStack = Ui.V(1);
        valueStack.HorizontalAlignment = HorizontalAlignment.Right;
        valueStack.VerticalAlignment = VerticalAlignment.Center;
        valueStack.Children.Add(value);
        valueStack.Children.Add(sub);

        grid.Children.Add(tileEl);
        Grid.SetColumn(texts, 1);
        grid.Children.Add(texts);
        Grid.SetColumn(valueStack, 2);
        grid.Children.Add(valueStack);
        return grid;
    }

    private static void AddEngineCell(Grid grid, int col, string label, TextBlock value)
    {
        var stack = Ui.V(2);
        stack.Children.Add(Ui.T(label, 11.5, Palette.TextTertiary, null, false));
        stack.Children.Add(value);
        Grid.SetColumn(stack, col);
        grid.Children.Add(stack);
    }

    private void OnUpdated() => UpdateFromTelemetry();

    private void OnMonitoringChanged() => UpdateRateText();

    private void UpdateRateText()
    {
        string interval = AppSettings.Current.MonitoringSpeed switch
        {
            "slow" => "2 s",
            "fast" => "0.5 s",
            _ => "1 s",
        };
        _rateText.Text = Loc.F("60 s history · refresh every {0} (follows the telemetry sampling rate)", interval);
    }

    private void UpdateFromTelemetry()
    {
        var t = NvContext.Telemetry;
        var samples = MonitorHistory.Snapshot();
        DateTime now = samples.Count > 0 ? samples[^1].Time : DateTime.UtcNow;

        // GPU utilization + engines
        _gpuValue.Text = t.HasUtilization ? $"{t.GpuUtilization:0}%" : "—";
        double peakGpu = 0;
        var gpuPts = new List<(DateTime, double)>();
        foreach (var s in samples)
        {
            if (!s.HasUtilization) continue;
            gpuPts.Add((s.Time, s.GpuUtilization));
            if (s.GpuUtilization > peakGpu) peakGpu = s.GpuUtilization;
        }
        _gpuGraph.SetPoints(now, gpuPts);
        _gpuSub.Text = t.HasUtilization ? Loc.F("60 s peak: {0}", $"{peakGpu:0}%") : Loc.T("Not available");
        _eng3d.Text = t.HasUtilization ? $"{t.GpuUtilization:0}%" : "—";
        _engMemCtrl.Text = t.HasUtilization ? $"{t.MemoryUtilization:0}%" : "—";
        _engVideo.Text = t.HasUtilization ? $"{t.VideoUtilization:0}%" : "—";
        _engBus.Text = t.HasUtilization ? $"{t.BusUtilization:0}%" : "—";

        // Dedicated VRAM
        _vramValue.Text = t.HasMemory ? $"{t.MemoryUsedMB} MB / {t.MemoryTotalMB} MB" : "—";
        double peakVram = 0;
        var vramPts = new List<(DateTime, double)>();
        foreach (var s in samples)
        {
            if (!s.HasMemory) continue;
            vramPts.Add((s.Time, s.MemoryUsedMB));
            if (s.MemoryUsedMB > peakVram) peakVram = s.MemoryUsedMB;
        }
        if (t.MemoryTotalMB > 0) _vramGraph.SetFixedMax(t.MemoryTotalMB);
        _vramGraph.SetPoints(now, vramPts);
        _vramSub.Text = t.HasMemory
            ? Loc.F("{0:0.#}% · shared {1} MB", t.MemoryTotalMB > 0 ? t.MemoryUsedMB * 100.0 / t.MemoryTotalMB : 0, t.SharedMemoryMB)
            : Loc.T("Not available");

        // Temperature
        _tempValue.Text = t.HasTemperature ? $"{t.TemperatureC} °C" : "—";
        double peakTemp = 0;
        var tempPts = new List<(DateTime, double)>();
        foreach (var s in samples)
        {
            if (!s.HasTemperature) continue;
            tempPts.Add((s.Time, s.TemperatureC));
            if (s.TemperatureC > peakTemp) peakTemp = s.TemperatureC;
        }
        _tempGraph.SetPoints(now, tempPts);
        _tempSub.Text = t.HasTemperature ? Loc.F("Range {0}–{1}°C", t.TemperatureMin, t.TemperatureMax) : Loc.T("Not available");

        // Core clock
        _coreValue.Text = t.HasClocks ? $"{t.CoreClockMHz} MHz" : "—";
        double peakCore = 0;
        var corePts = new List<(DateTime, double)>();
        foreach (var s in samples)
        {
            if (!s.HasClocks) continue;
            corePts.Add((s.Time, s.CoreClockMHz));
            if (s.CoreClockMHz > peakCore) peakCore = s.CoreClockMHz;
        }
        _coreGraph.SetPoints(now, corePts);
        _coreSub.Text = t.HasClocks ? Loc.F("60 s peak: {0}", $"{peakCore:0} MHz") : Loc.T("Not available");

        // Memory clock
        _memValue.Text = t.HasClocks ? $"{t.MemoryClockMHz} MHz" : "—";
        double peakMem = 0;
        var memPts = new List<(DateTime, double)>();
        foreach (var s in samples)
        {
            if (!s.HasClocks) continue;
            memPts.Add((s.Time, s.MemoryClockMHz));
            if (s.MemoryClockMHz > peakMem) peakMem = s.MemoryClockMHz;
        }
        _memGraph.SetPoints(now, memPts);
        _memSub.Text = t.HasClocks ? Loc.F("60 s peak: {0}", $"{peakMem:0} MHz") : Loc.T("Not available");
    }
}

/// <summary>Lightweight rolling line/area graph drawn with WinUI shapes; 60-second time axis.</summary>
public sealed class HistoryGraph : Grid
{
    private const double WindowSeconds = 60.0;
    private readonly Canvas _canvas;
    private readonly SolidColorBrush _strokeBrush;
    private readonly SolidColorBrush _fillBrush;
    private readonly bool _autoScale;
    private readonly double _minAutoMax;
    private readonly Func<double, string> _format;
    private readonly List<(DateTime Time, double Value)> _points = new();
    private DateTime _now = DateTime.UtcNow;
    private double _fixedMax;

    public HistoryGraph(Color color, double fixedMax, bool autoScale, double minAutoMax, Func<double, string> format, double height = 140)
    {
        _fixedMax = fixedMax;
        _autoScale = autoScale;
        _minAutoMax = minAutoMax;
        _format = format;
        _strokeBrush = new SolidColorBrush(color);
        _fillBrush = new SolidColorBrush(Color.FromArgb(0x32, color.R, color.G, color.B));
        _canvas = new Canvas
        {
            Height = height,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Background = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)),
        };
        _canvas.SizeChanged += (_, _) => Redraw();
        Children.Add(_canvas);
    }

    public void SetFixedMax(double max)
    {
        if (max > 0) _fixedMax = max;
    }

    public void SetPoints(DateTime now, IEnumerable<(DateTime Time, double Value)> points)
    {
        _now = now;
        _points.Clear();
        foreach (var p in points)
            if ((now - p.Time).TotalSeconds <= WindowSeconds + 1) _points.Add(p);
        Redraw();
    }

    private static double NiceMax(double value)
    {
        if (value <= 1000) return 1000;
        double step = value <= 3000 ? 500 : 1000;
        return Math.Ceiling(value / step) * step;
    }

    private void AddLabel(string text, double left, double top)
    {
        var tb = new TextBlock
        {
            Text = text,
            FontSize = 10.5,
            Foreground = Palette.TextTertiary,
            IsHitTestVisible = false,
        };
        Canvas.SetLeft(tb, left);
        Canvas.SetTop(tb, top);
        _canvas.Children.Add(tb);
    }

    private void Redraw()
    {
        double w = _canvas.ActualWidth;
        double h = _canvas.ActualHeight;
        if (w < 8 || h < 8) return;
        _canvas.Children.Clear();
        _canvas.Clip = new RectangleGeometry { Rect = new Rect(0, 0, w, h) };

        double max = _fixedMax;
        if (_autoScale)
        {
            double observed = 0;
            foreach (var p in _points)
                if (p.Value > observed) observed = p.Value;
            max = NiceMax(Math.Max(_minAutoMax, observed * 1.25));
        }
        if (max <= 0) max = 100;

        var gridBrush = Palette.Tint(0x14);
        for (int i = 1; i <= 3; i++)
        {
            var line = new XRectangle { Width = w, Height = 1, Fill = gridBrush };
            Canvas.SetLeft(line, 0);
            Canvas.SetTop(line, h * i / 4.0);
            _canvas.Children.Add(line);
        }
        var baseline = new XRectangle { Width = w, Height = 1, Fill = Palette.Tint(0x24) };
        Canvas.SetLeft(baseline, 0);
        Canvas.SetTop(baseline, h - 1);
        _canvas.Children.Add(baseline);
        for (int i = 1; i < 6; i++)
        {
            var vline = new XRectangle { Width = 1, Height = h, Fill = gridBrush };
            Canvas.SetLeft(vline, w * i / 6.0);
            Canvas.SetTop(vline, 0);
            _canvas.Children.Add(vline);
        }

        var pts = new List<Point>();
        foreach (var (time, value) in _points)
        {
            double age = (_now - time).TotalSeconds;
            if (age < -0.5 || age > WindowSeconds + 0.5) continue;
            double x = w - Math.Clamp(age / WindowSeconds, 0, 1) * w;
            double norm = Math.Clamp(value / max, 0, 1);
            double y = Math.Clamp(h - 1 - norm * (h - 8), 1, h - 1);
            pts.Add(new Point(x, y));
        }

        if (pts.Count >= 2)
        {
            var area = new PointCollection { new Point(pts[0].X, h) };
            var line = new PointCollection();
            foreach (var p in pts)
            {
                area.Add(p);
                line.Add(p);
            }
            area.Add(new Point(pts[^1].X, h));
            _canvas.Children.Add(new Polygon { Points = area, Fill = _fillBrush });
            _canvas.Children.Add(new Polyline
            {
                Points = line,
                Stroke = _strokeBrush,
                StrokeThickness = 2,
                StrokeLineJoin = PenLineJoin.Round,
            });
        }
        if (pts.Count >= 1)
        {
            var last = pts[^1];
            var dot = new XEllipse { Width = 6, Height = 6, Fill = _strokeBrush };
            Canvas.SetLeft(dot, last.X - 3);
            Canvas.SetTop(dot, last.Y - 3);
            _canvas.Children.Add(dot);
        }

        AddLabel(_format(max), 4, 2);
        AddLabel(_format(max / 2), 4, h / 2 - 7);
        AddLabel("now", w - 28, h - 15);
    }
}
