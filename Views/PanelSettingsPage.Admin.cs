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
    private InfoBar? _adminInfo;
    private Border BuildAdvancedGateCard(AppSettings cfg)
    {
        var stack = Ui.V(0);
        stack.Children.Add(SectionHead("ADMIN", Palette.Amber, "Advanced menu (experimental)", "Visible only with administrator rights; turning it off immediately hides Advanced Controls and restores default fan control."));
        stack.Children.Add(Ui.Divider(10, 10));
        var texts = Ui.V(2);
        texts.Children.Add(Ui.T("Enable Advanced Controls", 13, Palette.TextPrimary, FontWeights.SemiBold, false));
        texts.Children.Add(Ui.T("Shows Advanced Controls below Driver in the sidebar: manual fan control / fan curve, and read-only capability checks for core/memory clocks and power limits. Clock/power writes arrive in Phase 2.", 11.5, Palette.TextTertiary));
        var toggle = new ToggleSwitch
        {
            IsOn = cfg.AdvancedMenuEnabled,
            OnContent = "",
            OffContent = "",
            MinWidth = 0,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(toggle, "AdvancedMenuToggle");
        toggle.Toggled += (_, _) => AppSettings.SetAdvancedMenuEnabled(toggle.IsOn);
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        texts.Margin = new Thickness(0, 0, 16, 0);
        grid.Children.Add(texts);
        Grid.SetColumn(toggle, 1);
        grid.Children.Add(toggle);
        stack.Children.Add(grid);
        return Ui.Card(stack, new Thickness(20, 16, 20, 18));
    }

    private void ElevateAndRestart()
    {
        // Opt in first so the relaunched elevated instance (and every later launch) stays elevated.
        AppSettings.SetRunAsAdministrator(true);
        if (Elevation.TryStartElevated(out bool cancelled, out string? error))
        {
            App.ShutdownForRestart();
            return;
        }
        AppSettings.SetRunAsAdministrator(false);
        if (cancelled)
            ShowAdminInfo(Loc.T("Elevation was cancelled; the app keeps running with its current privileges."), InfoBarSeverity.Warning);
        else
            ShowAdminInfo(Loc.F("Elevation failed: {0}", error ?? ""), InfoBarSeverity.Error);
    }

    private void RevokeAdminAndRestart()
    {
        bool previous = AppSettings.Current.RunAsAdministrator;
        AppSettings.SetAdvancedMenuEnabled(false);
        AppSettings.SetRunAsAdministrator(false);
        if (Elevation.TryStartUnelevated(out string? error))
        {
            App.ShutdownForRestart();
            return;
        }
        AppSettings.SetRunAsAdministrator(previous);
        ShowAdminInfo(Loc.F("Could not restart as a standard user: {0}", error ?? ""), InfoBarSeverity.Error);
    }

    private void ShowAdminInfo(string message, InfoBarSeverity severity)
    {
        if (_adminInfo == null) return;
        _adminInfo.Severity = severity;
        _adminInfo.Message = message;
        _adminInfo.IsOpen = true;
    }

}
