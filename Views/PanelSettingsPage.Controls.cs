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
    private static Grid SectionHead(string tile, SolidColorBrush accent, string title, string subtitle)
    {
        var head = Ui.H(10);
        head.Children.Add(Ui.IconTile(tile, accent, 32, 32, 9.5));
        var texts = Ui.V(1);
        texts.Children.Add(Ui.T(title, 15, Palette.TextPrimary, FontWeights.SemiBold, false));
        texts.Children.Add(Ui.T(subtitle, 11.5, Palette.TextTertiary, false));
        head.Children.Add(texts);
        var grid = new Grid();
        grid.Children.Add(head);
        return grid;
    }

    private Button LanguageButton(string code, string nativeName, string subtitle, bool selected)
    {
        var texts = Ui.V(1);
        texts.Children.Add(Ui.T(nativeName, 15, selected ? Palette.AccentBright : Palette.TextPrimary, FontWeights.SemiBold, false));
        texts.Children.Add(Ui.T(subtitle, 11.5, selected ? Palette.TextSecondary : Palette.TextTertiary, FontWeights.Normal, false));

        var content = new Grid();
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        content.Children.Add(texts);
        var check = Ui.Icon("\uE73E", 14, Palette.AccentBright);
        check.Opacity = selected ? 1 : 0;
        Grid.SetColumn(check, 1);
        check.Margin = new Thickness(12, 0, 0, 0);
        content.Children.Add(check);

        var btn = new Button
        {
            Content = content,
            Width = 236,
            Height = 62,
            Padding = new Thickness(14, 8, 14, 8),
            CornerRadius = new CornerRadius(10),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = selected ? Palette.AccentSoft : Palette.Tint(0x0D),
            BorderBrush = selected ? Palette.AccentBorder : Palette.CardBorder,
            BorderThickness = new Thickness(1),
        };
        btn.Click += (_, _) => AppSettings.SetLanguage(code);
        return btn;
    }

    private Border ToggleRow(string key, string tile, string title, string description, bool isOn, bool isLast)
    {
        var accent = key.StartsWith("ShowOverview") || key == "ShowQuickActions" ? Palette.Purple
            : key == "ShowDisplayPage" || key == "ShowDisplayCard" ? Palette.Blue
            : key == "ShowFanPage" ? Palette.AccentBright : Palette.Amber;
        var tileEl = tile == "16:9" ? Ui.DisplayIconTile(accent, 32, 32, 17) : Ui.IconTile(tile, accent, 32, 32, 9.5);
        var texts = Ui.V(2);
        texts.Children.Add(Ui.T(title, 13.5, Palette.TextPrimary, FontWeights.SemiBold, false));
        texts.Children.Add(Ui.T(description, 11.5, Palette.TextTertiary));
        texts.Margin = new Thickness(10, 0, 12, 0);
        texts.VerticalAlignment = VerticalAlignment.Center;

        var toggle = new ToggleSwitch
        {
            IsOn = isOn,
            OnContent = "",
            OffContent = "",
            MinWidth = 0,
            Tag = key,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        toggle.Toggled += Toggle_Toggled;

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.Children.Add(tileEl);
        Grid.SetColumn(texts, 1);
        grid.Children.Add(texts);
        Grid.SetColumn(toggle, 2);
        grid.Children.Add(toggle);

        return new Border
        {
            Child = grid,
            Padding = new Thickness(0, 9, 0, isLast ? 8 : 9),
            BorderBrush = Palette.Tint(0x10),
            BorderThickness = new Thickness(0, 0, 0, isLast ? 0 : 1),
        };
    }

    private static void Toggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleSwitch { Tag: string key } toggle) return;
        var cfg = AppSettings.Current;
        bool value = toggle.IsOn;
        switch (key)
        {
            case "ShowDisplayPage": cfg.ShowDisplayPage = value; break;
            case "Show3DPage": cfg.Show3DPage = value; break;
            case "ShowFanPage": cfg.ShowFanPage = value; break;
            case "ShowDriverPage": cfg.ShowDriverPage = value; break;
            case "ShowOverviewStats": cfg.ShowOverviewStats = value; break;
            case "ShowDisplayCard": cfg.ShowDisplayCard = value; break;
            case "ShowQuickActions": cfg.ShowQuickActions = value; break;
            default: return;
        }
        AppSettings.NotifyVisibilityChanged();
    }
}
