using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.Win32;
using Windows.UI;

namespace NvPanel;

/// <summary>Resolves Auto/Light/Dark + accent colour and applies them to shared brushes and XAML resources.</summary>
public static class ThemeManager
{
    public static bool IsValidHexColor(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex)) return false;
        hex = hex.Trim();
        if (!hex.StartsWith('#')) return false;
        string s = hex[1..];
        if (s.Length != 6 && s.Length != 8) return false;
        foreach (char ch in s)
            if (!Uri.IsHexDigit(ch)) return false;
        return true;
    }

    public static Color ParseHex(string hex)
    {
        hex = hex.Trim().TrimStart('#');
        if (hex.Length == 8) hex = hex[2..];
        return Color.FromArgb(255,
            Convert.ToByte(hex[..2], 16),
            Convert.ToByte(hex.Substring(2, 2), 16),
            Convert.ToByte(hex.Substring(4, 2), 16));
    }

    public static string ToHex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    public static bool GetSystemIsLight()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key?.GetValue("AppsUseLightTheme") is int v) return v != 0;
        }
        catch { /* fall back to dark */ }
        return false;
    }

    public static bool ResolveIsLight(string mode) => mode == "light" || (mode == "auto" && GetSystemIsLight());

    // ---------- colour maths ----------

    public static Color Blend(Color a, Color b, double t)
    {
        t = Math.Clamp(t, 0, 1);
        return Color.FromArgb((byte)Math.Round(a.A + (b.A - a.A) * t),
            (byte)Math.Round(a.R + (b.R - a.R) * t),
            (byte)Math.Round(a.G + (b.G - a.G) * t),
            (byte)Math.Round(a.B + (b.B - a.B) * t));
    }

    public static (double H, double S, double V) RgbToHsv(Color c)
    {
        double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
        double d = max - min;
        double h = 0;
        if (d > 1e-9)
        {
            if (max == r) h = 60 * (((g - b) / d) % 6);
            else if (max == g) h = 60 * ((b - r) / d + 2);
            else h = 60 * ((r - g) / d + 4);
        }
        if (h < 0) h += 360;
        double s = max <= 1e-9 ? 0 : d / max;
        return (h, s, max);
    }

    public static Color HsvToRgb(double h, double s, double v, byte alpha = 255)
    {
        h = ((h % 360) + 360) % 360;
        s = Math.Clamp(s, 0, 1);
        v = Math.Clamp(v, 0, 1);
        double c = v * s;
        double x = c * (1 - Math.Abs((h / 60.0) % 2 - 1));
        double m = v - c;
        double r, g, b;
        if (h < 60) (r, g, b) = (c, x, 0);
        else if (h < 120) (r, g, b) = (x, c, 0);
        else if (h < 180) (r, g, b) = (0, c, x);
        else if (h < 240) (r, g, b) = (0, x, c);
        else if (h < 300) (r, g, b) = (x, 0, c);
        else (r, g, b) = (c, 0, x);
        return Color.FromArgb(alpha,
            (byte)Math.Round((r + m) * 255),
            (byte)Math.Round((g + m) * 255),
            (byte)Math.Round((b + m) * 255));
    }

    public static Color ShiftValue(Color c, double factorOrAdd, bool additive)
    {
        var (h, s, v) = RgbToHsv(c);
        double nv = additive ? Math.Min(1.0, v + factorOrAdd) : v + (1 - v) * factorOrAdd;
        return HsvToRgb(h, s, nv);
    }

    private static double Linear(byte v)
    {
        double x = v / 255.0;
        return x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4);
    }

    public static double RelativeLuminance(Color c) => 0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B);

    public static double Contrast(Color a, Color b)
    {
        double la = RelativeLuminance(a), lb = RelativeLuminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    public static Color ForegroundOn(Color background)
    {
        Color dark = Palette.C("#0B0F0A");
        Color light = Palette.C("#FFFFFF");
        return Contrast(background, dark) >= Contrast(background, light) ? dark : light;
    }

    // ---------- apply ----------

    public static void Apply(string mode, string accentHex, bool colorful)
    {
        bool light = ResolveIsLight(mode);
        Color accent = ParseHex(IsValidHexColor(accentHex) ? accentHex : "#76B900");
        var (h, s, v) = RgbToHsv(accent);
        Color bright = light ? HsvToRgb(h, s, Math.Clamp(v * 0.64, 0.30, 0.62)) : HsvToRgb(h, s, v + (1 - v) * 0.55);
        Color hover = Blend(accent, Palette.C("#FFFFFF"), 0.14);
        Color pressed = Blend(accent, Palette.C("#000000"), 0.14);
        Color disabled = Color.FromArgb(0x55, accent.R, accent.G, accent.B);
        Color onAccent = ForegroundOn(accent);

        Palette.IsLight = light;
        Palette.IsColorful = colorful;
        Palette.AccentColor = accent;

        Set(Palette.Accent, accent);
        Set(Palette.AccentBright, bright);
        Set(Palette.AccentSoft, Color.FromArgb(light ? (byte)0x24 : (byte)0x1F, accent.R, accent.G, accent.B));
        Set(Palette.AccentBorder, Color.FromArgb(light ? (byte)0x66 : (byte)0x58, accent.R, accent.G, accent.B));
        Set(Palette.AccentHover, hover);
        Set(Palette.AccentPressed, pressed);
        Set(Palette.AccentDisabled, disabled);
        Set(Palette.OnAccent, onAccent);

        if (light)
        {
            Set(Palette.Card, Color.FromArgb(0xB8, 255, 255, 255));
            Set(Palette.CardBorder, Color.FromArgb(0x16, 0, 0, 0));
            Set(Palette.Stroke, Color.FromArgb(0x28, 0, 0, 0));
            Set(Palette.SubtleFill, Color.FromArgb(0x0D, 0, 0, 0));
            Set(Palette.SubtleFillStrong, Color.FromArgb(0x16, 0, 0, 0));
            Set(Palette.ControlBorder, Color.FromArgb(0x26, 0, 0, 0));
            Set(Palette.RowDivider, Color.FromArgb(0x12, 0, 0, 0));
            Set(Palette.SidebarSurface, Color.FromArgb(0x66, 255, 255, 255));
            Set(Palette.TextPrimary, Palette.C("#182015"));
            Set(Palette.TextSecondary, Palette.C("#4D5949"));
            Set(Palette.TextTertiary, Palette.C("#7B8677"));
            Set(Palette.Blue, Palette.C("#1D6FE0"));
            Set(Palette.Amber, Palette.C("#B26A00"));
            Set(Palette.Purple, Palette.C("#6D3FD1"));
            Set(Palette.Red, Palette.C("#D13438"));
            Set(Palette.ToastBackground, Palette.C("#FFFFFF"));
        }
        else
        {
            Set(Palette.Card, Color.FromArgb(0x0D, 255, 255, 255));
            Set(Palette.CardBorder, Color.FromArgb(0x17, 255, 255, 255));
            Set(Palette.Stroke, Color.FromArgb(0x20, 255, 255, 255));
            Set(Palette.SubtleFill, Color.FromArgb(0x12, 255, 255, 255));
            Set(Palette.SubtleFillStrong, Color.FromArgb(0x1C, 255, 255, 255));
            Set(Palette.ControlBorder, Color.FromArgb(0x24, 255, 255, 255));
            Set(Palette.RowDivider, Color.FromArgb(0x10, 255, 255, 255));
            Set(Palette.SidebarSurface, Color.FromArgb(0x26, 0, 0, 0));
            Set(Palette.TextPrimary, Palette.C("#F7F9F4"));
            Set(Palette.TextSecondary, Palette.C("#A9B2A3"));
            Set(Palette.TextTertiary, Palette.C("#6F7869"));
            Set(Palette.Blue, Palette.C("#56B1FF"));
            Set(Palette.Amber, Palette.C("#FFBE55"));
            Set(Palette.Purple, Palette.C("#B999FF"));
            Set(Palette.Red, Palette.C("#FF7070"));
            Set(Palette.ToastBackground, Palette.C("#161D14"));
        }

        // Colorful palette keeps the blue / amber / purple category colours; selecting any single colour
        // (including NVIDIA green) makes the whole UI monochrome in that colour.
        if (!colorful)
        {
            Set(Palette.Blue, bright);
            Set(Palette.Amber, bright);
            Set(Palette.Purple, bright);
        }

        // Cached tint / accent-tint / hero brushes are shared too, so refresh them as well.
        Palette.RefreshDerivedBrushes();

        ApplyToAppResources(light, accent, bright, hover, pressed, disabled, onAccent);
    }

    // ---------- animated theme transitions ----------

    private static readonly string[] AccentColorResourceKeys =
    {
        "SystemAccentColor", "SystemAccentColorLight1", "SystemAccentColorLight2", "SystemAccentColorLight3",
        "SystemAccentColorDark1", "SystemAccentColorDark2", "SystemAccentColorDark3",
    };

    private static readonly string[] BrushResourceKeys =
    {
        "CardBrush", "CardBorderBrush", "StrokeBrush", "SubtleFillBrush", "SubtleFillStrongBrush",
        "ControlBorderBrush", "RowDividerBrush", "TextPrimaryBrush", "TextSecondaryBrush", "TextTertiaryBrush",
        "AccentBrush", "AccentBrightBrush", "AccentSoftBrush", "AccentBorderBrush", "AccentHoverBrush",
        "AccentPressedBrush", "AccentDisabledBrush", "BlueBrush", "AmberBrush", "PurpleBrush", "RedBrush",
        "AccentButtonBackground", "AccentButtonBackgroundPointerOver", "AccentButtonBackgroundPressed",
        "AccentButtonBackgroundDisabled", "AccentButtonForeground", "AccentButtonForegroundPointerOver",
        "AccentButtonForegroundPressed", "AccentFillColorDefaultBrush", "AccentFillColorSecondaryBrush",
        "AccentFillColorTertiaryBrush", "AccentFillColorDisabledBrush", "AccentTextFillColorPrimaryBrush",
        "AccentTextFillColorSecondaryBrush", "AccentTextFillColorTertiaryBrush", "AccentTextFillColorDisabledBrush",
        "ToggleSwitchFillOn", "ToggleSwitchFillOnPointerOver", "ToggleSwitchFillOnPressed", "ToggleSwitchFillOnDisabled",
        "SliderTrackFillSelected", "SliderTrackFillSelectedPointerOver", "SliderTrackFillSelectedPressed",
        "SliderThumbBackground", "SliderThumbBackgroundPointerOver", "SliderThumbBackgroundPressed",
    };

    public sealed class ThemeSnapshot
    {
        internal bool IsLight;
        internal bool IsColorful;
        internal Color AccentColor;
        internal readonly List<(SolidColorBrush Brush, Color Color)> Brushes = new();
        internal readonly List<(GradientStop Stop, Color Color)> Stops = new();
        internal readonly List<(string Key, Color Color)> ColorResources = new();
        internal readonly List<(SolidColorBrush Brush, Color Color)> ResourceBrushes = new();
    }

    public static ThemeSnapshot CaptureSnapshot()
    {
        var snapshot = new ThemeSnapshot
        {
            IsLight = Palette.IsLight,
            IsColorful = Palette.IsColorful,
            AccentColor = Palette.AccentColor,
        };
        foreach (var brush in Palette.SharedBrushes())
            snapshot.Brushes.Add((brush, brush.Color));
        if (Palette.HeroStops is { } stops)
            foreach (var stop in stops)
                snapshot.Stops.Add((stop, stop.Color));
        var res = Application.Current?.Resources;
        if (res != null)
        {
            foreach (string key in AccentColorResourceKeys)
                if (res.TryGetValue(key, out object? v) && v is Color c) snapshot.ColorResources.Add((key, c));
            foreach (string key in BrushResourceKeys)
                if (res.TryGetValue(key, out object? v) && v is SolidColorBrush b) snapshot.ResourceBrushes.Add((b, b.Color));
        }
        return snapshot;
    }

    public static bool SnapshotsEqual(ThemeSnapshot a, ThemeSnapshot b)
    {
        if (a.IsLight != b.IsLight || a.IsColorful != b.IsColorful || a.AccentColor != b.AccentColor) return false;
        if (a.Brushes.Count != b.Brushes.Count || a.Stops.Count != b.Stops.Count || a.ResourceBrushes.Count != b.ResourceBrushes.Count) return false;
        for (int i = 0; i < a.Brushes.Count; i++) if (a.Brushes[i].Color != b.Brushes[i].Color) return false;
        for (int i = 0; i < a.Stops.Count; i++) if (a.Stops[i].Color != b.Stops[i].Color) return false;
        for (int i = 0; i < a.ResourceBrushes.Count; i++) if (a.ResourceBrushes[i].Color != b.ResourceBrushes[i].Color) return false;
        for (int i = 0; i < a.ColorResources.Count && i < b.ColorResources.Count; i++) if (a.ColorResources[i].Color != b.ColorResources[i].Color) return false;
        return true;
    }

    /// <summary>Interpolates every captured brush / resource colour from snapshot <paramref name="from"/> to <paramref name="to"/> at t (0..1).</summary>
    public static void BlendSnapshots(ThemeSnapshot from, ThemeSnapshot to, double t)
    {
        t = Math.Clamp(t, 0, 1);
        int n = Math.Min(from.Brushes.Count, to.Brushes.Count);
        for (int i = 0; i < n; i++)
            from.Brushes[i].Brush.Color = Blend(from.Brushes[i].Color, to.Brushes[i].Color, t);
        n = Math.Min(from.Stops.Count, to.Stops.Count);
        for (int i = 0; i < n; i++)
            from.Stops[i].Stop.Color = Blend(from.Stops[i].Color, to.Stops[i].Color, t);
        n = Math.Min(from.ResourceBrushes.Count, to.ResourceBrushes.Count);
        for (int i = 0; i < n; i++)
            from.ResourceBrushes[i].Brush.Color = Blend(from.ResourceBrushes[i].Color, to.ResourceBrushes[i].Color, t);
        var res = Application.Current?.Resources;
        if (res != null)
        {
            n = Math.Min(from.ColorResources.Count, to.ColorResources.Count);
            for (int i = 0; i < n; i++)
                res[from.ColorResources[i].Key] = Blend(from.ColorResources[i].Color, to.ColorResources[i].Color, t);
        }
        Palette.AccentColor = Blend(from.AccentColor, to.AccentColor, t);
        Palette.IsLight = to.IsLight;
        Palette.IsColorful = to.IsColorful;
    }

    public static LinearGradientBrush CreateFallbackBackground(bool light)
    {
        return new LinearGradientBrush
        {
            StartPoint = new Windows.Foundation.Point(0, 0),
            EndPoint = new Windows.Foundation.Point(1, 1),
            GradientStops =
            {
                new GradientStop { Color = light ? Palette.C("#F2F6EE") : Color.FromArgb(255, 16, 22, 14), Offset = 0 },
                new GradientStop { Color = light ? Palette.C("#E5ECE1") : Color.FromArgb(255, 9, 12, 9), Offset = 1 },
            },
        };
    }

    private static void Set(SolidColorBrush brush, Color color) => brush.Color = color;

    private static void ApplyToAppResources(bool light, Color accent, Color bright, Color hover, Color pressed, Color disabled, Color onAccent)
    {
        var res = Application.Current?.Resources;
        if (res == null) return;

        // System accent colours (picked up by freshly rebuilt controls and WinUI theme lookups).
        SetColor(res, "SystemAccentColor", accent);
        SetColor(res, "SystemAccentColorLight1", Blend(accent, Palette.C("#FFFFFF"), 0.20));
        SetColor(res, "SystemAccentColorLight2", Blend(accent, Palette.C("#FFFFFF"), 0.36));
        SetColor(res, "SystemAccentColorLight3", Blend(accent, Palette.C("#FFFFFF"), 0.52));
        SetColor(res, "SystemAccentColorDark1", Blend(accent, Palette.C("#000000"), 0.18));
        SetColor(res, "SystemAccentColorDark2", Blend(accent, Palette.C("#000000"), 0.34));
        SetColor(res, "SystemAccentColorDark3", Blend(accent, Palette.C("#000000"), 0.50));

        // Semantic brushes referenced by App.xaml styles and shell XAML.
        SetBrush(res, "CardBrush", Palette.Card.Color);
        SetBrush(res, "CardBorderBrush", Palette.CardBorder.Color);
        SetBrush(res, "StrokeBrush", Palette.Stroke.Color);
        SetBrush(res, "SubtleFillBrush", Palette.SubtleFill.Color);
        SetBrush(res, "SubtleFillStrongBrush", Palette.SubtleFillStrong.Color);
        SetBrush(res, "ControlBorderBrush", Palette.ControlBorder.Color);
        SetBrush(res, "RowDividerBrush", Palette.RowDivider.Color);
        SetBrush(res, "TextPrimaryBrush", Palette.TextPrimary.Color);
        SetBrush(res, "TextSecondaryBrush", Palette.TextSecondary.Color);
        SetBrush(res, "TextTertiaryBrush", Palette.TextTertiary.Color);
        SetBrush(res, "AccentBrush", accent);
        SetBrush(res, "AccentBrightBrush", bright);
        SetBrush(res, "AccentSoftBrush", Palette.AccentSoft.Color);
        SetBrush(res, "AccentBorderBrush", Palette.AccentBorder.Color);
        SetBrush(res, "AccentHoverBrush", hover);
        SetBrush(res, "AccentPressedBrush", pressed);
        SetBrush(res, "AccentDisabledBrush", disabled);
        SetBrush(res, "BlueBrush", Palette.Blue.Color);
        SetBrush(res, "AmberBrush", Palette.Amber.Color);
        SetBrush(res, "PurpleBrush", Palette.Purple.Color);
        SetBrush(res, "RedBrush", Palette.Red.Color);

        // Built-in control accent resources (buttons, toggles, sliders, focus).
        SetBrush(res, "AccentButtonBackground", accent);
        SetBrush(res, "AccentButtonBackgroundPointerOver", hover);
        SetBrush(res, "AccentButtonBackgroundPressed", pressed);
        SetBrush(res, "AccentButtonBackgroundDisabled", disabled);
        SetBrush(res, "AccentButtonForeground", onAccent);
        SetBrush(res, "AccentButtonForegroundPointerOver", onAccent);
        SetBrush(res, "AccentButtonForegroundPressed", onAccent);
        SetBrush(res, "AccentFillColorDefaultBrush", Color.FromArgb(light ? (byte)0xE6 : (byte)0xFF, accent.R, accent.G, accent.B));
        SetBrush(res, "AccentFillColorSecondaryBrush", Color.FromArgb(0xE6, accent.R, accent.G, accent.B));
        SetBrush(res, "AccentFillColorTertiaryBrush", Color.FromArgb(0xCC, accent.R, accent.G, accent.B));
        SetBrush(res, "AccentFillColorDisabledBrush", disabled);
        SetBrush(res, "AccentTextFillColorPrimaryBrush", bright);
        SetBrush(res, "AccentTextFillColorSecondaryBrush", bright);
        SetBrush(res, "AccentTextFillColorTertiaryBrush", bright);
        SetBrush(res, "AccentTextFillColorDisabledBrush", Palette.TextTertiary.Color);
        SetBrush(res, "ToggleSwitchFillOn", accent);
        SetBrush(res, "ToggleSwitchFillOnPointerOver", hover);
        SetBrush(res, "ToggleSwitchFillOnPressed", pressed);
        SetBrush(res, "ToggleSwitchFillOnDisabled", disabled);
        SetBrush(res, "SliderTrackFillSelected", accent);
        SetBrush(res, "SliderTrackFillSelectedPointerOver", hover);
        SetBrush(res, "SliderTrackFillSelectedPressed", pressed);
        SetBrush(res, "SliderThumbBackground", accent);
        SetBrush(res, "SliderThumbBackgroundPointerOver", hover);
        SetBrush(res, "SliderThumbBackgroundPressed", pressed);
    }

    private static void SetColor(ResourceDictionary res, string key, Color color)
    {
        if (res.ContainsKey(key) || true) res[key] = color;
    }

    private static void SetBrush(ResourceDictionary res, string key, Color color)
    {
        if (res.TryGetValue(key, out object? value) && value is SolidColorBrush brush) brush.Color = color;
    }
}
