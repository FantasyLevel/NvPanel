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
