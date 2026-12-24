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

/// <summary>Panel preferences: language and which pages / Overview components are shown.</summary>
public sealed partial class PanelSettingsPage : UserControl
{
    public PanelSettingsPage()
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

        var cfg = AppSettings.Current;
        AppSettings.UpdatesSettingChanged += OnUpdatesSettingChanged;
        AppSettings.MiniMonitorChanged += OnMiniMonitorSettingChanged;
        Unloaded += (_, _) =>
        {
            AppSettings.UpdatesSettingChanged -= OnUpdatesSettingChanged;
            AppSettings.MiniMonitorChanged -= OnMiniMonitorSettingChanged;
        };
        page.Children.Add(Ui.PageHeader("Panel Settings", "Customize theme, palette, language, visible pages and Overview components. Changes apply immediately and are saved automatically.", Ui.Badge("v" + AppVersion.Display, Palette.AccentBright)));

        // ---------- appearance: theme + accent colour ----------
        page.Children.Add(BuildAppearanceCard(cfg));

        // ---------- language ----------
        var langStack = Ui.V(0);
        langStack.Children.Add(SectionHead("LANG", Palette.AccentBright, "Language", "Choose the display language"));
        langStack.Children.Add(Ui.T("The UI rebuilds immediately in the selected language; layouts adapt to text length automatically.", 12, Palette.TextTertiary));
        var langRow = Ui.H(12);
        langRow.Margin = new Thickness(0, 14, 0, 0);
        langRow.Children.Add(LanguageButton("zh-CN", Loc.T("Chinese (Simplified)"), Loc.T("Simplified Chinese (zh-CN)"), cfg.Language == "zh-CN"));
        langRow.Children.Add(LanguageButton("en-US", "English", Loc.T("English (United States)"), cfg.Language == "en-US"));
        langStack.Children.Add(langRow);
        page.Children.Add(Ui.Card(langStack, new Thickness(20, 16, 20, 18)));

        // ---------- visible pages ----------
        var pagesStack = Ui.V(0);
        pagesStack.Children.Add(SectionHead("PAGE", Palette.Blue, "Visible Pages", "Choose which pages appear in the sidebar. Overview and Panel Settings are always shown."));
        pagesStack.Children.Add(Ui.Divider(8, 0));
        pagesStack.Children.Add(ToggleRow("ShowDisplayPage", "DISP", "Display page", "Resolution, refresh rate and Digital Vibrance", cfg.ShowDisplayPage, false));
        pagesStack.Children.Add(ToggleRow("Show3DPage", "3D", "3D Settings page", "Global and per-program DRS settings", cfg.Show3DPage, false));
        pagesStack.Children.Add(ToggleRow("ShowFanPage", "FAN", "Fan page", "Fan speed and manual control", cfg.ShowFanPage, false));
        pagesStack.Children.Add(ToggleRow("ShowDriverPage", "INFO", "Driver page", "Hardware info and NVAPI capabilities", cfg.ShowDriverPage, true));
        page.Children.Add(Ui.Card(pagesStack, new Thickness(20, 16, 20, 6)));

        // ---------- overview components ----------
        var overviewStack = Ui.V(0);
        overviewStack.Children.Add(SectionHead("HOME", Palette.Purple, "Overview Components", "Choose which sections appear on Overview."));
        overviewStack.Children.Add(Ui.Divider(8, 0));
        overviewStack.Children.Add(ToggleRow("ShowOverviewStats", "GPU", "Stat cards", "GPU usage, VRAM, core and memory clocks", cfg.ShowOverviewStats, false));
        overviewStack.Children.Add(ToggleRow("ShowDisplayCard", "16:9", "Current Display card", "Current resolution, refresh rate and Digital Vibrance", cfg.ShowDisplayCard, false));
        overviewStack.Children.Add(ToggleRow("ShowQuickActions", "⚡", "Quick Actions card", "Shortcuts such as 3D settings and reset defaults", cfg.ShowQuickActions, true));
        page.Children.Add(Ui.Card(overviewStack, new Thickness(20, 16, 20, 6)));

        // ---------- monitoring speed + elevation ----------
        page.Children.Add(BuildMonitoringCard());

        // ---------- updates + startup ----------
        page.Children.Add(BuildUpdatesCard(cfg));

        // ---------- admin-only advanced menu gate ----------
        if (Elevation.IsAdministrator()) page.Children.Add(BuildAdvancedGateCard(cfg));

        // ---------- data / reset ----------
        var dataStack = Ui.V(0);
        dataStack.Children.Add(SectionHead("CFG", Palette.Amber, "Data & Reset", "Settings are stored in the current user profile:"));
        var pathText = new TextBlock
        {
            Text = AppSettings.SettingsFilePath,
            FontFamily = new FontFamily("Consolas"),
            FontSize = 12,
            Foreground = Palette.TextSecondary,
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = true,
            Margin = new Thickness(0, 2, 0, 10),
        };
        dataStack.Children.Add(pathText);
        dataStack.Children.Add(Ui.T("Appearance and language preferences are saved immediately. 3D settings and Digital Vibrance are not in this file; they are stored by the NVIDIA driver.", 12, Palette.TextTertiary));
        var resetBtn = Ui.GhostButton("Restore Defaults", "\uE777");
        resetBtn.Margin = new Thickness(0, 14, 0, 0);
        resetBtn.Click += (_, _) => AppSettings.ResetToDefaults();
        dataStack.Children.Add(resetBtn);
        var resetNote = Ui.T("Restores English (default), the default dark theme with the Colorful palette (NVIDIA green), normal sampling speed (1 s), and makes all pages and Overview components visible again.", 12, Palette.TextTertiary);
        resetNote.Margin = new Thickness(0, 8, 0, 0);
        dataStack.Children.Add(resetNote);
        page.Children.Add(Ui.Card(dataStack, new Thickness(20, 16, 20, 18)));

        Content = root;
    }
}
