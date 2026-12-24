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
