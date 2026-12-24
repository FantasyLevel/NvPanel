using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.UI;
using Windows.UI.Text;
using XCanvas = Microsoft.UI.Xaml.Controls.Canvas;
using XEllipse = Microsoft.UI.Xaml.Shapes.Ellipse;
using XPath = Microsoft.UI.Xaml.Shapes.Path;

namespace NvPanel;

public static class Palette
{
    public static Color C(string hex, byte alpha = 255)
    {
        hex = hex.TrimStart('#');
        byte r = Convert.ToByte(hex.Substring(0, 2), 16);
        byte g = Convert.ToByte(hex.Substring(2, 2), 16);
        byte b = Convert.ToByte(hex.Substring(4, 2), 16);
        return Color.FromArgb(alpha, r, g, b);
    }

    public static SolidColorBrush B(string hex, byte alpha = 255) => new(C(hex, alpha));

    public static bool IsLight { get; internal set; }
    /// <summary>True = Colorful palette (category colours), False = monochrome using AccentColor only.</summary>
    public static bool IsColorful { get; internal set; } = true;
    public static Color AccentColor { get; internal set; } = C("#76B900");

    // Shared, mutable theme brushes. ThemeManager updates their Color in place; pages are rebuilt on theme changes.
    public static readonly SolidColorBrush Accent = B("#76B900");
    public static readonly SolidColorBrush AccentBright = B("#9BE02A");
    public static readonly SolidColorBrush AccentSoft = B("#76B900", 0x1F);
    public static readonly SolidColorBrush AccentBorder = B("#76B900", 0x58);
    public static readonly SolidColorBrush AccentHover = B("#8ACC10");
    public static readonly SolidColorBrush AccentPressed = B("#639E00");
    public static readonly SolidColorBrush AccentDisabled = B("#5576B900");
    public static readonly SolidColorBrush OnAccent = B("#0B0F0A");
    public static readonly SolidColorBrush Card = B("#FFFFFF", 0x0D);
    public static readonly SolidColorBrush CardBorder = B("#FFFFFF", 0x17);
    public static readonly SolidColorBrush Stroke = B("#FFFFFF", 0x20);
    public static readonly SolidColorBrush SubtleFill = B("#FFFFFF", 0x12);
    public static readonly SolidColorBrush SubtleFillStrong = B("#FFFFFF", 0x1C);
    public static readonly SolidColorBrush ControlBorder = B("#FFFFFF", 0x24);
    public static readonly SolidColorBrush RowDivider = B("#FFFFFF", 0x10);
    public static readonly SolidColorBrush SidebarSurface = B("#000000", 0x26);
    public static readonly SolidColorBrush TextPrimary = B("#F7F9F4");
    public static readonly SolidColorBrush TextSecondary = B("#A9B2A3");
    public static readonly SolidColorBrush TextTertiary = B("#6F7869");
    public static readonly SolidColorBrush Blue = B("#56B1FF");
    public static readonly SolidColorBrush Amber = B("#FFBE55");
    public static readonly SolidColorBrush Purple = B("#B999FF");
    public static readonly SolidColorBrush Red = B("#FF7070");
    public static readonly SolidColorBrush ToastBackground = B("#161D14");

    /// <summary>Text/icon colour placed on top of the accent colour (primary buttons, logo).</summary>
    public static SolidColorBrush Deep => OnAccent;

    private static readonly Dictionary<byte, SolidColorBrush> TintCache = new();
    private static readonly Dictionary<byte, SolidColorBrush> AccentTintCache = new();
    private static LinearGradientBrush? _heroBackground;
    private static SolidColorBrush? _heroBorder;

    internal static Color ComputeTintColor(byte alpha, bool light) => light
        ? Color.FromArgb((byte)Math.Clamp((int)Math.Round(alpha * 0.85), 6, 255), 0, 0, 0)
        : Color.FromArgb(alpha, 255, 255, 255);

    internal static Color ComputeAccentTintColor(byte alpha, bool light, Color accent) =>
        Color.FromArgb((byte)Math.Min(255, light ? alpha + 14 : alpha), accent.R, accent.G, accent.B);

    /// <summary>Theme-aware neutral overlay: white on dark theme, black on light theme (shared per alpha so transitions animate it).</summary>
    public static SolidColorBrush Tint(byte alpha)
    {
        if (!TintCache.TryGetValue(alpha, out var brush))
        {
            brush = new SolidColorBrush(ComputeTintColor(alpha, IsLight));
            TintCache[alpha] = brush;
        }
        return brush;
    }

    /// <summary>Theme-aware tint of the current accent colour (shared per alpha so transitions animate it).</summary>
    public static SolidColorBrush AccentTint(byte alpha)
    {
        if (!AccentTintCache.TryGetValue(alpha, out var brush))
        {
            brush = new SolidColorBrush(ComputeAccentTintColor(alpha, IsLight, AccentColor));
            AccentTintCache[alpha] = brush;
        }
        return brush;
    }

    /// <summary>All shared palette brushes whose colours can be interpolated during a theme transition.</summary>
    internal static IEnumerable<SolidColorBrush> SharedBrushes()
    {
        yield return Accent;
        yield return AccentBright;
        yield return AccentSoft;
        yield return AccentBorder;
        yield return AccentHover;
        yield return AccentPressed;
        yield return AccentDisabled;
        yield return OnAccent;
        yield return Card;
        yield return CardBorder;
        yield return Stroke;
        yield return SubtleFill;
        yield return SubtleFillStrong;
        yield return ControlBorder;
        yield return RowDivider;
        yield return SidebarSurface;
        yield return TextPrimary;
        yield return TextSecondary;
        yield return TextTertiary;
        yield return Blue;
        yield return Amber;
        yield return Purple;
        yield return Red;
        yield return ToastBackground;
        foreach (var b in TintCache.Values) yield return b;
        foreach (var b in AccentTintCache.Values) yield return b;
        if (_heroBorder != null) yield return _heroBorder;
    }

    internal static void RefreshDerivedBrushes()
    {
        foreach (var kv in TintCache) kv.Value.Color = ComputeTintColor(kv.Key, IsLight);
        foreach (var kv in AccentTintCache) kv.Value.Color = ComputeAccentTintColor(kv.Key, IsLight, AccentColor);
        RefreshHeroBrushes();
    }

    internal static GradientStopCollection? HeroStops => _heroBackground?.GradientStops;

    internal static void RefreshHeroBrushes()
    {
        if (_heroBackground != null)
        {
            Color accent = AccentColor;
            if (IsLight)
            {
                _heroBackground.GradientStops[0].Color = ThemeManager.Blend(C("#FFFFFF"), accent, 0.20);
                _heroBackground.GradientStops[1].Color = ThemeManager.Blend(C("#FFFFFF"), accent, 0.07);
                _heroBackground.GradientStops[2].Color = C("#F4F6F1");
            }
            else
            {
                _heroBackground.GradientStops[0].Color = ThemeManager.Blend(C("#10150F"), accent, 0.26);
                _heroBackground.GradientStops[1].Color = ThemeManager.Blend(C("#0E120E"), accent, 0.09);
                _heroBackground.GradientStops[2].Color = C("#0F130F");
            }
        }
        if (_heroBorder != null)
        {
            Color accent = AccentColor;
            _heroBorder.Color = IsLight
                ? ThemeManager.Blend(C("#E2E8DD"), accent, 0.35)
                : ThemeManager.Blend(C("#1B2617"), accent, 0.35);
        }
    }

    public static SolidColorBrush Alpha(SolidColorBrush source, byte alpha)
    {
        Color c = source.Color;
        return new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B));
    }

    public static LinearGradientBrush HeroBackground()
    {
        if (_heroBackground == null)
        {
            _heroBackground = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
            for (int i = 0; i < 3; i++)
                _heroBackground.GradientStops.Add(new GradientStop { Color = Color.FromArgb(255, 0, 0, 0), Offset = i == 0 ? 0 : i == 1 ? 0.55 : 1 });
        }
        RefreshHeroBrushes();
        return _heroBackground;
    }

    public static SolidColorBrush HeroBorder()
    {
        _heroBorder ??= new SolidColorBrush(Color.FromArgb(255, 0, 0, 0));
        RefreshHeroBrushes();
        return _heroBorder;
    }
}

public static class Ui
{
    public static TextBlock T(string text, double size = 14, SolidColorBrush? fg = null, FontWeight? weight = null, bool wrap = true)
    {
        text = Loc.T(text);
        return new TextBlock
        {
            Text = text,
            FontSize = size,
            Foreground = fg ?? Palette.TextPrimary,
            FontWeight = weight ?? FontWeights.Normal,
            TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
            TextTrimming = wrap ? TextTrimming.None : TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
    }

    public static TextBlock T(string text, double size, SolidColorBrush fg, bool wrap) => T(text, size, fg, null, wrap);

    public static FontIcon Icon(string glyph, double size = 16, SolidColorBrush? fg = null)
    {
        return new FontIcon
        {
            Glyph = glyph,
            FontSize = size,
            Foreground = fg ?? Palette.TextPrimary,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
    }

    /// <summary>Monochrome line-style fan glyph (hub + 3 blades), drawn to match the Segoe Fluent Icons line weight.</summary>
    public static FrameworkElement FanIcon(double size, SolidColorBrush stroke)
    {
        var canvas = new XCanvas { Width = 20, Height = 20 };
        var hub = new XEllipse { Width = 4.2, Height = 4.2, Stroke = stroke, StrokeThickness = 1.6 };
        XCanvas.SetLeft(hub, 7.9);
        XCanvas.SetTop(hub, 7.9);
        canvas.Children.Add(hub);

        foreach (double angle in new[] { 0.0, 120.0, 240.0 })
        {
            var figure = new PathFigure { StartPoint = new Point(9.2, 8.5), IsClosed = true };
            figure.Segments.Add(new BezierSegment { Point1 = new Point(7.6, 7.2), Point2 = new Point(7.7, 4.3), Point3 = new Point(10.0, 1.8) });
            figure.Segments.Add(new BezierSegment { Point1 = new Point(12.4, 3.5), Point2 = new Point(13.1, 6.6), Point3 = new Point(11.1, 8.5) });
            figure.Segments.Add(new BezierSegment { Point1 = new Point(10.6, 8.9), Point2 = new Point(9.7, 8.9), Point3 = new Point(9.2, 8.5) });
            var blade = new XPath
            {
                Data = new PathGeometry { Figures = { figure } },
                Stroke = stroke,
                StrokeThickness = 1.5,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                RenderTransform = new RotateTransform { Angle = angle, CenterX = 10, CenterY = 10 },
            };
            canvas.Children.Add(blade);
        }

        return new Viewbox
        {
            Width = size,
            Height = size,
            Stretch = Stretch.Uniform,
            Child = canvas,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
    }

    public static void SetFanIconBrush(FrameworkElement icon, SolidColorBrush brush)
    {
        if (icon is Viewbox { Child: XCanvas canvas })
        {
            foreach (var child in canvas.Children)
            {
                if (child is XEllipse ellipse) ellipse.Stroke = brush;
                else if (child is XPath path) path.Stroke = brush;
            }
        }
    }

    public static Border Card(UIElement child, Thickness? padding = null, Brush? background = null, Brush? border = null, double radius = 16)
    {
        return new Border
        {
            Background = background ?? Palette.Card,
            BorderBrush = border ?? Palette.CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(radius),
            Padding = padding ?? new Thickness(20),
            Child = child,
        };
    }

    public static StackPanel V(double spacing = 0)
    {
        return new StackPanel { Orientation = Orientation.Vertical, Spacing = spacing };
    }

    public static StackPanel H(double spacing = 0)
    {
        return new StackPanel { Orientation = Orientation.Horizontal, Spacing = spacing };
    }

    /// <summary>
    /// Rounded "bubble" tag (not a full pill / ellipse). Width follows the text automatically so
    /// longer translations (e.g. English) simply expand the bubble instead of clipping or stretching.
    /// </summary>
    public static Border Badge(string text, SolidColorBrush fg, byte alpha = 0x22)
    {
        text = Loc.T(text);
        Color c = fg.Color;
        return new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x50, c.R, c.G, c.B)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 3.5, 10, 3.5),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = text,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = fg,
                TextWrapping = TextWrapping.NoWrap,
                TextTrimming = TextTrimming.None,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
    }

    public static Border IconTile(string text, SolidColorBrush fg, double width = 38, double height = 38, double fontSize = 11.5)
    {
        text = Loc.T(text);
        Color c = fg.Color;
        return new Border
        {
            Width = width,
            Height = height,
            CornerRadius = new CornerRadius(10),
            Background = new SolidColorBrush(Color.FromArgb(0x24, c.R, c.G, c.B)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x44, c.R, c.G, c.B)),
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Top,
            Child = new TextBlock
            {
                Text = text,
                FontSize = fontSize,
                FontWeight = FontWeights.Bold,
                Foreground = fg,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
    }

    /// <summary>Line-style monitor/display icon: a wide rounded rectangle screen with a small stand.</summary>
    public static FrameworkElement DisplayIcon(double size, SolidColorBrush stroke)
    {
        var canvas = new XCanvas { Width = 24, Height = 20 };
        var screen = new Border
        {
            Width = 20,
            Height = 13,
            CornerRadius = new CornerRadius(2.5),
            BorderBrush = stroke,
            BorderThickness = new Thickness(1.8),
            Background = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)),
        };
        XCanvas.SetLeft(screen, 2);
        XCanvas.SetTop(screen, 1.5);
        canvas.Children.Add(screen);

        var neck = new Border { Width = 2, Height = 2.6, Background = stroke };
        XCanvas.SetLeft(neck, 11);
        XCanvas.SetTop(neck, 14.2);
        canvas.Children.Add(neck);

        var stand = new Border { Width = 8, Height = 1.8, CornerRadius = new CornerRadius(0.9), Background = stroke };
        XCanvas.SetLeft(stand, 8);
        XCanvas.SetTop(stand, 16.6);
        canvas.Children.Add(stand);

        return new Viewbox
        {
            Width = size,
            Height = size,
            Stretch = Stretch.Uniform,
            Child = canvas,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
    }

    public static Border DisplayIconTile(SolidColorBrush fg, double width = 38, double height = 38, double iconSize = 22)
    {
        Color c = fg.Color;
        return new Border
        {
            Width = width,
            Height = height,
            CornerRadius = new CornerRadius(10),
            Background = new SolidColorBrush(Color.FromArgb(0x24, c.R, c.G, c.B)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x44, c.R, c.G, c.B)),
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Top,
            Child = DisplayIcon(iconSize, fg),
        };
    }

    public static Button PrimaryButton(string text, string? glyph = null)
    {
        var content = H(8);
        if (glyph != null) content.Children.Add(Icon(glyph, 13, Palette.Deep));
        content.Children.Add(T(text, 13.5, Palette.Deep, FontWeights.SemiBold, false));
        return new Button
        {
            Style = (Style)Application.Current.Resources["AccentButtonStyle"],
            Content = content,
            Padding = new Thickness(16, 8, 16, 8),
            CornerRadius = new CornerRadius(8),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
    }

    public static Button GhostButton(string text, string? glyph = null)
    {
        var content = H(7);
        if (glyph != null) content.Children.Add(Icon(glyph, 13, Palette.TextPrimary));
        content.Children.Add(T(text, 13.5, Palette.TextPrimary, FontWeights.SemiBold, false));
        return new Button
        {
            Style = (Style)Application.Current.Resources["GhostButtonStyle"],
            Content = content,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
    }

    public static Grid PageHeader(string title, string subtitle, UIElement? right = null)
    {
        var grid = new Grid { Margin = new Thickness(0, 0, 0, 14) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var stack = V(5);
        stack.Children.Add(T(title, 28, Palette.TextPrimary, FontWeights.SemiBold));
        stack.Children.Add(T(subtitle, 13, Palette.TextSecondary));
        grid.Children.Add(stack);
        if (right != null)
        {
            Grid.SetColumn((FrameworkElement)right, 1);
            ((FrameworkElement)right).VerticalAlignment = VerticalAlignment.Center;
            grid.Children.Add(right);
        }
        return grid;
    }

    public static ProgressBar Bar(SolidColorBrush fg, double height = 6)
    {
        return new ProgressBar
        {
            Minimum = 0,
            Maximum = 100,
            Value = 0,
            Foreground = fg,
            Background = Palette.Tint(0x18),
            Height = height,
            CornerRadius = new CornerRadius(height / 2),
            IsHitTestVisible = false,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
    }

    public static Border Divider(double top = 10, double bottom = 10)
    {
        return new Border
        {
            Height = 1,
            Background = Palette.Tint(0x14),
            Margin = new Thickness(0, top, 0, bottom),
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
    }

    public static void SetVisible(this UIElement element, bool visible)
    {
        element.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
    }
}
