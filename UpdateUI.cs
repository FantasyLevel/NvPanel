using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace NvPanel;

/// <summary>Update prompt / manual check dialogs shared by startup, Panel Settings and tray restore.</summary>
public static class UpdateUI
{
    private static bool _dialogOpen;

    public static async Task CheckAsync(XamlRoot? root, bool manual)
    {
        if (root == null) return;
        if (!manual && AppSettings.Current.UpdatesDisabled) return;

        UpdateInfo? info = null;
        string? error = null;
        try
        {
            info = await UpdateService.GetLatestAsync();
        }
        catch (Exception ex)
        {
            error = ex.Message;
        }

        if (info == null)
        {
            if (manual)
            {
                if (error != null)
                    await ShowMessageAsync(root, Loc.T("检查更新失败"), Loc.F("无法检查更新：{0}", error));
                else
                    await ShowMessageAsync(root, Loc.T("已是最新版本"), Loc.F("当前已是最新版本（v{0}）。", UpdateService.CurrentVersionString));
            }
            return;
        }

        if (!manual && string.Equals(AppSettings.Current.IgnoredVersion, info.VersionString, StringComparison.OrdinalIgnoreCase))
            return;

        if (!UpdateService.IsNewer(info.Version, UpdateService.CurrentVersion))
        {
            if (manual)
                await ShowMessageAsync(root, Loc.T("已是最新版本"), Loc.F("当前已是最新版本（v{0}）。", UpdateService.CurrentVersionString));
            return;
        }

        await ShowUpdateDialogAsync(root, info);
    }

    private static async Task ShowMessageAsync(XamlRoot root, string title, string message)
    {
        if (_dialogOpen) return;
        _dialogOpen = true;
        var dialog = new ContentDialog
        {
            Title = title,
            Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
            CloseButtonText = Loc.T("确定"),
            XamlRoot = root,
        };
        dialog.Closed += (_, _) => _dialogOpen = false;
        try { await dialog.ShowAsync(); }
        catch { _dialogOpen = false; }
    }

    private static async Task ShowUpdateDialogAsync(XamlRoot root, UpdateInfo info)
    {
        if (_dialogOpen) return;
        _dialogOpen = true;

        var content = new StackPanel { Spacing = 10, MinWidth = 420 };
        content.Children.Add(new TextBlock
        {
            Text = Loc.F("当前版本：v{0}    最新版本：v{1}", UpdateService.CurrentVersionString, info.VersionString),
            FontSize = 13,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = Palette.TextPrimary,
            TextWrapping = TextWrapping.Wrap,
        });

        string notes = info.Body;
        if (notes.Length > 1400) notes = notes[..1400] + "…";
        if (!string.IsNullOrWhiteSpace(notes))
        {
            content.Children.Add(new ScrollViewer
            {
                MaxHeight = 210,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = new TextBlock
                {
                    Text = notes,
                    FontSize = 12.5,
                    Foreground = Palette.TextSecondary,
                    TextWrapping = TextWrapping.Wrap,
                },
            });
        }
        if (!string.IsNullOrWhiteSpace(info.HtmlUrl))
        {
            content.Children.Add(new HyperlinkButton
            {
                Content = Loc.T("打开 Release 页面"),
                NavigateUri = new Uri(info.HtmlUrl),
                Padding = new Thickness(0),
                Margin = new Thickness(0, -4, 0, 0),
                FontSize = 12.5,
            });
        }

        var status = new TextBlock
        {
            Text = "",
            FontSize = 12,
            Foreground = Palette.TextSecondary,
            TextWrapping = TextWrapping.Wrap,
            Visibility = Visibility.Collapsed,
        };
        var progress = new ProgressBar
        {
            Minimum = 0,
            Maximum = 100,
            Value = 0,
            Visibility = Visibility.Collapsed,
        };
        var disableCheck = new CheckBox
        {
            Content = Loc.T("不再检查更新"),
            IsChecked = AppSettings.Current.UpdatesDisabled,
            Foreground = Palette.TextSecondary,
        };
        content.Children.Add(status);
        content.Children.Add(progress);
        content.Children.Add(disableCheck);

        var dialog = new ContentDialog
        {
            Title = Loc.F("发现新版本 — v{0}", info.VersionString),
            Content = content,
            PrimaryButtonText = Loc.T("立即更新"),
            SecondaryButtonText = Loc.T("忽略此版本"),
            CloseButtonText = Loc.T("稍后"),
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = root,
        };
        bool downloading = false;

        dialog.PrimaryButtonClick += async (_, args) =>
        {
            var deferral = args.GetDeferral();
            try
            {
                if (downloading) return;
                args.Cancel = true;
                if (string.IsNullOrEmpty(info.PortableAssetUrl))
                {
                    status.Visibility = Visibility.Visible;
                    status.Text = Loc.T("此版本没有便携包，已打开 Release 页面。");
                    try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(info.HtmlUrl) { UseShellExecute = true }); } catch { }
                    return;
                }
                downloading = true;
                status.Visibility = Visibility.Visible;
                status.Foreground = Palette.TextSecondary;
                status.Text = Loc.F("正在下载 v{0}…", info.VersionString);
                progress.Visibility = Visibility.Visible;
                progress.Value = 0;

                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NVPanel", "updates");
                Directory.CreateDirectory(dir);
                string zip = Path.Combine(dir, $"NVPanel-{info.VersionString}-win-x64-portable.zip");
                var prog = new Progress<double>(p =>
                {
                    progress.IsIndeterminate = false;
                    progress.Value = Math.Clamp(p, 0, 1) * 100;
                });
                await UpdateService.DownloadAsync(info.PortableAssetUrl, zip, prog);
                status.Text = Loc.T("更新已下载，正在重启安装…");
                progress.Value = 100;
                UpdateService.StartApplyScript(zip);
                dialog.Hide();
                await Task.Delay(250);
                App.ShutdownForRestart();
            }
            catch (Exception ex)
            {
                downloading = false;
                status.Visibility = Visibility.Visible;
                status.Foreground = Palette.Red;
                status.Text = Loc.F("更新失败：{0}", ex.Message);
            }
            finally
            {
                deferral.Complete();
            }
        };

        dialog.SecondaryButtonClick += (_, _) => AppSettings.SetIgnoredVersion(info.VersionString);
        dialog.Closed += (_, _) =>
        {
            if (disableCheck.IsChecked == true) AppSettings.SetUpdatesDisabled(true);
            _dialogOpen = false;
        };

        try { await dialog.ShowAsync(); }
        catch { _dialogOpen = false; }
    }
}
