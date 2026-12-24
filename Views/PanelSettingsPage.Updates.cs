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
    private ToggleSwitch? _autoUpdateToggle;
    private ToggleSwitch? _miniMonitorToggle;
    private TextBlock? _ignoredVersionText;
    private Button? _stableChannelButton;
    private Button? _previewChannelButton;
    private InfoBar? _updatesInfo;
    private bool _syncingUpdateToggle;
    private bool _syncingMiniToggle;
    private Border BuildUpdatesCard(AppSettings cfg)
    {
        var stack = Ui.V(0);
        stack.Children.Add(SectionHead("UPDATE", Palette.Blue, "Updates", "Check the GitHub repository for new versions; ignore a version or disable automatic checks."));
        stack.Children.Add(Ui.Divider(10, 10));

        // Auto update check toggle
        var autoTexts = Ui.V(2);
        autoTexts.Children.Add(Ui.T("Check for updates automatically", 13, Palette.TextPrimary, FontWeights.SemiBold, false));
        autoTexts.Children.Add(Ui.T("Checks GitHub for a newer release after launch and notifies you.", 11.5, Palette.TextTertiary));
        var autoToggle = new ToggleSwitch
        {
            IsOn = !cfg.UpdatesDisabled,
            OnContent = "",
            OffContent = "",
            MinWidth = 0,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(autoToggle, "AutoUpdateToggle");
        _autoUpdateToggle = autoToggle;
        autoToggle.Toggled += (_, _) =>
        {
            if (_syncingUpdateToggle) return;
            AppSettings.SetUpdatesDisabled(!autoToggle.IsOn);
        };
        stack.Children.Add(ToggleRowGrid(autoTexts, autoToggle));

        stack.Children.Add(Ui.Divider(12, 10));

        // Mini monitor toggle
        var miniTexts = Ui.V(2);
        miniTexts.Children.Add(Ui.T("Show mini monitor", 13, Palette.TextPrimary, FontWeights.SemiBold, false));
        miniTexts.Children.Add(Ui.T("Shows a compact always-on-top temperature / GPU / VRAM bar on the desktop; drag it, pin it or hide it.", 11.5, Palette.TextTertiary));
        var miniToggle = new ToggleSwitch
        {
            IsOn = cfg.ShowMiniMonitor,
            OnContent = "",
            OffContent = "",
            MinWidth = 0,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(miniToggle, "MiniMonitorToggle");
        _miniMonitorToggle = miniToggle;
        miniToggle.Toggled += (_, _) =>
        {
            if (_syncingMiniToggle) return;
            AppSettings.SetShowMiniMonitor(miniToggle.IsOn);
        };
        stack.Children.Add(ToggleRowGrid(miniTexts, miniToggle));

        stack.Children.Add(Ui.Divider(12, 10));

        // Startup tray toggle
        var startTexts = Ui.V(2);
        startTexts.Children.Add(Ui.T("Launch at startup in system tray", 13, Palette.TextPrimary, FontWeights.SemiBold, false));
        startTexts.Children.Add(Ui.T("Starts NV Panel hidden in the system tray after you sign in to Windows, without showing the desktop window.", 11.5, Palette.TextTertiary));
        var startToggle = new ToggleSwitch
        {
            IsOn = StartupManager.IsEnabled(),
            OnContent = "",
            OffContent = "",
            MinWidth = 0,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(startToggle, "StartupTrayToggle");
        startToggle.Toggled += (_, _) => StartupManager.SetEnabled(startToggle.IsOn);
        stack.Children.Add(ToggleRowGrid(startTexts, startToggle));

        stack.Children.Add(Ui.Divider(12, 10));

        // Update channel (Stable / Preview)
        stack.Children.Add(Ui.T("Update channel", 13, Palette.TextPrimary, FontWeights.SemiBold, false));
        var channelNote = Ui.T("Stable receives final releases only; Preview also includes pre-release builds.", 11.5, Palette.TextTertiary);
        channelNote.Margin = new Thickness(0, 2, 0, 0);
        stack.Children.Add(channelNote);
        var channelRow = Ui.H(10);
        channelRow.Margin = new Thickness(0, 10, 0, 0);
        _stableChannelButton = ChannelButton("stable", false);
        _previewChannelButton = ChannelButton("preview", false);
        channelRow.Children.Add(_stableChannelButton);
        channelRow.Children.Add(_previewChannelButton);
        stack.Children.Add(channelRow);
        UpdateChannelButtons();

        stack.Children.Add(Ui.Divider(12, 10));

        // Check now + install from file + ignored version
        var checkRow = Ui.H(10);
        var checkBtn = Ui.PrimaryButton("Check now", "\uE72C");
        checkBtn.Height = 36;
        checkBtn.Padding = new Thickness(14, 0, 14, 0);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(checkBtn, "CheckUpdatesButton");
        checkBtn.Click += async (_, _) => await UpdateUI.CheckAsync(XamlRoot, true);
        checkRow.Children.Add(checkBtn);

        var importBtn = Ui.GhostButton("Install from file…", "\uE8B5");
        importBtn.Height = 36;
        importBtn.Padding = new Thickness(14, 0, 14, 0);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(importBtn, "InstallFromFileButton");
        importBtn.Click += InstallFromFile_Click;
        checkRow.Children.Add(importBtn);

        var ignored = Ui.T(Loc.F("Ignored version: v{0}", cfg.IgnoredVersion), 11.5, Palette.TextTertiary, null, false);
        ignored.VerticalAlignment = VerticalAlignment.Center;
        ignored.Visibility = string.IsNullOrWhiteSpace(cfg.IgnoredVersion) ? Visibility.Collapsed : Visibility.Visible;
        _ignoredVersionText = ignored;
        checkRow.Children.Add(ignored);
        stack.Children.Add(checkRow);

        // Rollback row (shown when a backup of the previous version exists)
        var rollback = UpdateService.GetRollbackInfo();
        if (rollback != null)
        {
            stack.Children.Add(Ui.Divider(12, 10));
            var rbTexts = Ui.V(2);
            rbTexts.Children.Add(Ui.T(Loc.F("Previous version kept: v{0}", rollback.Value.Version), 13, Palette.TextPrimary, FontWeights.SemiBold, false));
            rbTexts.Children.Add(Ui.T("This restores the kept v{0} over the current version. Your settings are kept.", 11.5, Palette.TextTertiary));
            var rbBtn = new Button
            {
                Content = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 7,
                    Children =
                    {
                        Ui.Icon("\uE777", 12, Palette.TextPrimary),
                        Ui.T(Loc.F("Roll back to v{0}", rollback.Value.Version), 12.5, Palette.TextPrimary, FontWeights.SemiBold, false),
                    },
                },
                Height = 36,
                Padding = new Thickness(14, 0, 14, 0),
                CornerRadius = new CornerRadius(8),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Background = Palette.Tint(0x0D),
                BorderBrush = Palette.CardBorder,
                BorderThickness = new Thickness(1),
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(rbBtn, "RollbackButton");
            rbBtn.Click += Rollback_Click;
            var rbGrid = new Grid();
            rbGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            rbGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            rbTexts.Margin = new Thickness(0, 0, 16, 0);
            rbGrid.Children.Add(rbTexts);
            Grid.SetColumn(rbBtn, 1);
            rbGrid.Children.Add(rbBtn);
            stack.Children.Add(rbGrid);
        }

        _updatesInfo = new InfoBar { IsOpen = false, IsClosable = false, CornerRadius = new CornerRadius(10), Margin = new Thickness(0, 12, 0, 0) };
        stack.Children.Add(_updatesInfo);

        return Ui.Card(stack, new Thickness(20, 16, 20, 18));
    }

    private Button ChannelButton(string channel, bool selected)
    {
        var btn = new Button
        {
            Height = 36,
            MinWidth = 118,
            Padding = new Thickness(14, 0, 14, 0),
            CornerRadius = new CornerRadius(9),
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Left,
            HorizontalContentAlignment = HorizontalAlignment.Center,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(btn, "UpdateChannel_" + channel);
        btn.Click += (_, _) => AppSettings.SetUpdateChannel(channel);
        return btn;
    }

    private void UpdateChannelButtons()
    {
        string current = AppSettings.Current.UpdateChannel == "preview" ? "preview" : "stable";
        foreach (var (key, btn) in new[] { ("stable", _stableChannelButton), ("preview", _previewChannelButton) })
        {
            if (btn == null) continue;
            bool selected = key == current;
            string label = key == "stable" ? Loc.T("Stable") : Loc.T("Preview (including pre-releases)");
            var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            content.Children.Add(Ui.T(label, 13, selected ? Palette.AccentBright : Palette.TextPrimary, FontWeights.SemiBold, false));
            var check = Ui.Icon("\uE73E", 12, Palette.AccentBright);
            check.Opacity = selected ? 1 : 0;
            content.Children.Add(check);
            btn.Content = content;
            btn.Background = selected ? Palette.AccentSoft : Palette.Tint(0x0D);
            btn.BorderBrush = selected ? Palette.AccentBorder : Palette.CardBorder;
        }
    }

    private void OnUpdatesSettingChanged()
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_autoUpdateToggle != null)
            {
                _syncingUpdateToggle = true;
                _autoUpdateToggle.IsOn = !AppSettings.Current.UpdatesDisabled;
                _syncingUpdateToggle = false;
            }
            UpdateChannelButtons();
            if (_ignoredVersionText != null)
            {
                string v = AppSettings.Current.IgnoredVersion;
                _ignoredVersionText.Text = Loc.F("Ignored version: v{0}", v);
                _ignoredVersionText.Visibility = string.IsNullOrWhiteSpace(v) ? Visibility.Collapsed : Visibility.Visible;
            }
        });
    }

    private void OnMiniMonitorSettingChanged()
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_miniMonitorToggle == null) return;
            _syncingMiniToggle = true;
            _miniMonitorToggle.IsOn = AppSettings.Current.ShowMiniMonitor;
            _syncingMiniToggle = false;
        });
    }

    private void ShowUpdatesInfo(string message, InfoBarSeverity severity)
    {
        if (_updatesInfo == null) return;
        _updatesInfo.Severity = severity;
        _updatesInfo.Message = message;
        _updatesInfo.IsOpen = true;
    }

    private async void InstallFromFile_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var picker = new Windows.Storage.Pickers.FileOpenPicker();
            picker.FileTypeFilter.Add(".zip");
            if (App.MainWindow == null) return;
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow));
            var file = await picker.PickSingleFileAsync();
            if (file == null) return;

            var (version, zipPath, sha, _) = await UpdateService.PrepareOfflinePackageAsync(file.Path);
            string? published = await UpdateService.FetchPublishedSha256Async("v" + version, $"NVPanel-{version}-win-x64-portable.zip");
            string shaNote;
            if (published == null)
            {
                shaNote = Loc.T(" (release checksum file not found; showing local SHA256 only)");
            }
            else if (!string.Equals(published, sha, StringComparison.OrdinalIgnoreCase))
            {
                try { File.Delete(zipPath); } catch { }
                ShowUpdatesInfo(Loc.T("Offline update package SHA256 does not match the published checksum; cancelled."), InfoBarSeverity.Error);
                return;
            }
            else
            {
                shaNote = Loc.T(" (matches published SHA256SUMS.txt)");
            }
            var confirm = new ContentDialog
            {
                Title = Loc.T("Install offline update package?"),
                Content = new TextBlock
                {
                    Text = Loc.F("This installs v{0} from file (SHA256: {1}{2}). The current version v{3} will be backed up first; your settings are kept.", version, sha, shaNote, UpdateService.CurrentVersionString),
                    TextWrapping = TextWrapping.Wrap,
                },
                PrimaryButtonText = Loc.T("OK"),
                CloseButtonText = Loc.T("Cancel"),
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = XamlRoot,
            };
            var result = await confirm.ShowAsync();
            if (result != ContentDialogResult.Primary)
            {
                try { File.Delete(zipPath); } catch { }
                return;
            }
            await Task.Run(() => UpdateService.BackupCurrentApp(UpdateService.CurrentVersionString));
            UpdateService.StartApplyScript(zipPath);
            App.ShutdownForRestart();
        }
        catch (Exception ex)
        {
            ShowUpdatesInfo(Loc.F("Could not read the update package: {0}", ex.Message), InfoBarSeverity.Error);
        }
    }

    private async void Rollback_Click(object sender, RoutedEventArgs e)
    {
        var info = UpdateService.GetRollbackInfo();
        if (info == null)
        {
            ShowUpdatesInfo(Loc.T("The selected file was not found."), InfoBarSeverity.Warning);
            return;
        }
        var confirm = new ContentDialog
        {
            Title = Loc.F("Roll back to v{0}?", info.Value.Version),
            Content = new TextBlock
            {
                Text = Loc.F("This restores the kept v{0} over the current version. Your settings are kept.", info.Value.Version),
                TextWrapping = TextWrapping.Wrap,
            },
            PrimaryButtonText = Loc.F("Roll back to v{0}", info.Value.Version),
            CloseButtonText = Loc.T("Cancel"),
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = XamlRoot,
        };
        var result = await confirm.ShowAsync();
        if (result != ContentDialogResult.Primary) return;
        try
        {
            UpdateService.StartRollbackScript(info.Value.Path);
            App.ShutdownForRestart();
        }
        catch (Exception ex)
        {
            ShowUpdatesInfo(Loc.F("Update failed: {0}", ex.Message), InfoBarSeverity.Error);
        }
    }

}
