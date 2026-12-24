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

public sealed partial class PanelSettingsPage : UserControl
{
    private static readonly (string Hex, string Name)[] AccentPresets =
    {
        ("#76B900", "NVIDIA Green"), ("#3B82F6", "Blue"), ("#8B5CF6", "Purple"), ("#EC4899", "Pink"),
        ("#EF4444", "Red"), ("#F97316", "Orange"), ("#14B8A6", "Teal"), ("#64748B", "Slate"),
    };

    private Border BuildAppearanceCard(AppSettings cfg)
    {
        var stack = Ui.V(0);
        stack.Children.Add(SectionHead("THEME", Palette.AccentBright, "Theme & Color", "Choose light or dark mode, and customize the accent color with presets or the color wheel."));

        // Auto / Light / Dark
        var modeRow = Ui.H(10);
        modeRow.Margin = new Thickness(0, 14, 0, 0);
        modeRow.Children.Add(ThemeModeButton("auto", "Auto", cfg.ThemeMode == "auto"));
        modeRow.Children.Add(ThemeModeButton("light", "Light", cfg.ThemeMode == "light"));
        modeRow.Children.Add(ThemeModeButton("dark", "Dark", cfg.ThemeMode == "dark"));
        stack.Children.Add(modeRow);
        var modeNote = Ui.T("Auto follows the Windows light/dark setting; changes apply immediately.", 11.5, Palette.TextTertiary);
        modeNote.Margin = new Thickness(0, 8, 0, 0);
        stack.Children.Add(modeNote);

        stack.Children.Add(Ui.Divider(12, 10));

        // Colourful palette + accent presets
        stack.Children.Add(Ui.T("Accent & Palette", 13, Palette.TextPrimary, FontWeights.SemiBold, false));
        stack.Children.Add(Ui.T("“Colorful” keeps the blue / amber / purple category colours; choosing any colour (including NVIDIA green) makes the entire UI monochrome in that colour.", 11.5, Palette.TextTertiary));

        var swatchRow = Ui.H(10);
        swatchRow.Margin = new Thickness(0, 12, 0, 0);
        swatchRow.Children.Add(ColorfulButton(cfg));
        string currentHex = cfg.AccentColor.ToUpperInvariant();
        string currentName = Loc.T("Custom");
        foreach (var preset in AccentPresets)
        {
            bool selected = !cfg.ColorfulPalette && string.Equals(preset.Hex, currentHex, StringComparison.OrdinalIgnoreCase);
            if (selected) currentName = Loc.T(preset.Name);
            swatchRow.Children.Add(ColorSwatch(preset.Hex, preset.Name, selected));
        }
        var customBtn = Ui.GhostButton("Custom color…", "\uE790");
        customBtn.Height = 34;
        customBtn.Padding = new Thickness(12, 0, 12, 0);
        customBtn.Margin = new Thickness(6, 0, 0, 0);
        customBtn.VerticalAlignment = VerticalAlignment.Center;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(customBtn, "CustomColorButton");
        customBtn.Click += CustomColor_Click;
        swatchRow.Children.Add(customBtn);
        stack.Children.Add(swatchRow);

        var currentText = Ui.T(cfg.ColorfulPalette
            ? Loc.T("Current palette: Colorful (blue / amber / purple categories + NVIDIA green)")
            : Loc.F("Current accent: {0} ({1}, monochrome)", currentHex, currentName), 11.5, Palette.TextTertiary);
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
        content.Children.Add(Ui.T("Colorful", 12.5, selected ? Palette.AccentBright : Palette.TextPrimary, FontWeights.SemiBold, false));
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
        ToolTipService.SetToolTip(btn, Loc.T("Keeps the blue / amber / purple category colours (current default look)"));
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
        ToolTipService.SetToolTip(btn, Loc.T(name) + " · " + Loc.T("Monochrome") + "  " + hex);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(btn, "Accent_" + hex.TrimStart('#'));
        btn.Click += (_, _) => AppSettings.SetAccentColor(hex);
        return btn;
    }

    private async void CustomColor_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ContentDialog
        {
            Title = Loc.T("Custom accent color"),
            PrimaryButtonText = Loc.T("Apply"),
            CloseButtonText = Loc.T("Cancel"),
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
        var valueLabel = Ui.T("Brightness", 12.5, Palette.TextSecondary, FontWeights.SemiBold, false);
        var valueSlider = new Slider { Minimum = 15, Maximum = 100, StepFrequency = 1, Value = Math.Clamp(val * 100, 15, 100), Width = 210, IsThumbToolTipEnabled = false };
        var hint = Ui.T("Drag on the wheel to choose hue and saturation, then use the slider to adjust brightness.", 11.5, Palette.TextTertiary);
        hint.MaxWidth = 220;

        var right = Ui.V(10);
        right.Width = 220;
        var previewRow = Ui.H(12);
        previewRow.Children.Add(preview);
        var previewTexts = Ui.V(2);
        previewTexts.Children.Add(Ui.T("Selected color", 11.5, Palette.TextTertiary, null, false));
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

}
