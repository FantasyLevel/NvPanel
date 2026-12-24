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
    private static readonly (string Key, string Label)[] SpeedOptions =
    {
        ("slow", "Slow (2 s)"), ("normal", "Normal (1 s)"), ("fast", "Fast (0.5 s)"),
    };

    private readonly Dictionary<string, Button> _speedButtons = new();
    private Border BuildMonitoringCard()
    {
        var stack = Ui.V(0);
        stack.Children.Add(SectionHead("LIVE", Palette.AccentBright, "Live Monitoring & Elevation", "Adjust telemetry sampling speed, or restart the app with administrator privileges."));
        stack.Children.Add(Ui.Divider(10, 10));

        stack.Children.Add(Ui.T("Sampling speed", 13, Palette.TextPrimary, FontWeights.SemiBold, false));
        var note = Ui.T("Controls how often Overview and sidebar telemetry refresh. Faster is more immediate but wakes the CPU a bit more.", 11.5, Palette.TextTertiary);
        note.Margin = new Thickness(0, 2, 0, 0);
        stack.Children.Add(note);

        var speedRow = Ui.H(10);
        speedRow.Margin = new Thickness(0, 10, 0, 0);
        _speedButtons.Clear();
        foreach (var option in SpeedOptions)
        {
            var btn = new Button
            {
                Height = 40,
                MinWidth = 132,
                Padding = new Thickness(14, 0, 14, 0),
                CornerRadius = new CornerRadius(9),
                BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Left,
                HorizontalContentAlignment = HorizontalAlignment.Center,
            };
            string speed = option.Key;
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(btn, "MonitorSpeed_" + speed);
            btn.Click += (_, _) =>
            {
                AppSettings.SetMonitoringSpeed(speed);
                UpdateSpeedButtons();
            };
            _speedButtons[speed] = btn;
            speedRow.Children.Add(btn);
        }
        UpdateSpeedButtons();
        stack.Children.Add(speedRow);

        stack.Children.Add(Ui.Divider(14, 12));

        // Administrator elevation row
        bool isAdmin = Elevation.IsAdministrator();
        bool optedIn = AppSettings.Current.RunAsAdministrator;
        var texts = Ui.V(2);
        texts.Children.Add(Ui.T("Allow running as administrator", 13, Palette.TextPrimary, FontWeights.SemiBold, false));
        texts.Children.Add(Ui.T("When enabled, every launch automatically requests UAC elevation and runs as administrator until you click “Revoke”. Some PCs require administrator rights to write 3D settings.", 11.5, Palette.TextTertiary));

        var right = Ui.V(7);
        right.HorizontalAlignment = HorizontalAlignment.Right;
        right.VerticalAlignment = VerticalAlignment.Center;
        var statusBadge = Ui.Badge(isAdmin ? "Current: Administrator" : "Current: Standard user", isAdmin ? Palette.AccentBright : Palette.TextSecondary);
        statusBadge.HorizontalAlignment = HorizontalAlignment.Right;
        right.Children.Add(statusBadge);

        Button adminBtn;
        if (isAdmin)
        {
            // Elevated: "Revoke" turns off auto elevation and relaunches with the standard user token.
            adminBtn = new Button
            {
                Content = Ui.H(7),
                Height = 36,
                Padding = new Thickness(14, 0, 14, 0),
                CornerRadius = new CornerRadius(8),
                HorizontalAlignment = HorizontalAlignment.Right,
                Background = Palette.Tint(0x0D),
                BorderBrush = Palette.CardBorder,
                BorderThickness = new Thickness(1),
            };
            var c = (StackPanel)adminBtn.Content!;
            c.Children.Add(Ui.Icon("\uE7EF", 12, Palette.TextPrimary));
            c.Children.Add(Ui.T("Revoke", 12.5, Palette.TextPrimary, FontWeights.SemiBold, false));
            adminBtn.Click += (_, _) => RevokeAdminAndRestart();
        }
        else
        {
            adminBtn = Ui.PrimaryButton("Elevate & restart", "\uE7EF");
            adminBtn.HorizontalAlignment = HorizontalAlignment.Right;
            adminBtn.Click += (_, _) => ElevateAndRestart();
        }
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(adminBtn, "ElevateButton");
        right.Children.Add(adminBtn);

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        texts.Margin = new Thickness(0, 0, 16, 0);
        texts.VerticalAlignment = VerticalAlignment.Center;
        grid.Children.Add(texts);
        Grid.SetColumn(right, 1);
        grid.Children.Add(right);
        stack.Children.Add(grid);

        var trayNote = Ui.T("Minimizing or closing the window hides NV Panel in the system tray and keeps monitoring in the background; right-click the tray icon to exit.", 11.5, Palette.TextTertiary);
        trayNote.Margin = new Thickness(0, 12, 0, 0);
        stack.Children.Add(trayNote);

        _adminInfo = new InfoBar { IsOpen = false, IsClosable = false, CornerRadius = new CornerRadius(10), Margin = new Thickness(0, 12, 0, 0) };
        stack.Children.Add(_adminInfo);
        if (optedIn && !isAdmin)
        {
            ShowAdminInfo(Loc.T("“Run as administrator” is enabled, but this session is not elevated (UAC may have been cancelled). Click “Elevate & restart” to try again."), InfoBarSeverity.Warning);
        }

        return Ui.Card(stack, new Thickness(20, 16, 20, 18));
    }

    private void UpdateSpeedButtons()
    {
        var current = AppSettings.Current.MonitoringSpeed;
        foreach (var option in SpeedOptions)
        {
            if (!_speedButtons.TryGetValue(option.Key, out var btn)) continue;
            bool selected = option.Key == current;
            var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            content.Children.Add(Ui.T(option.Label, 13, selected ? Palette.AccentBright : Palette.TextPrimary, FontWeights.SemiBold, false));
            var speedCheck = Ui.Icon("\uE73E", 12, Palette.AccentBright);
            speedCheck.Opacity = selected ? 1 : 0;
            content.Children.Add(speedCheck);
            btn.Content = content;
            btn.Background = selected ? Palette.AccentSoft : Palette.Tint(0x0D);
            btn.BorderBrush = selected ? Palette.AccentBorder : Palette.CardBorder;
        }
    }

}
