using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace NvPanel;

/// <summary>Update prompt / manual check dialogs shared by startup, Panel Settings and the tray menu.</summary>
public static class UpdateUI
{
    private static bool _dialogOpen;

    public static async Task CheckAsync(XamlRoot? root, bool manual)
    {
        if (root == null) return;
        if (!manual && AppSettings.Current.UpdatesDisabled) return;
        if (manual && _dialogOpen) return;

        UpdateInfo? info = null;
        string? error = null;
        try
        {
            info = await UpdateService.GetLatestAsync(AppSettings.Current.UpdateChannel);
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
                    await ShowMessageAsync(root, Loc.T("Update check failed"), Loc.F("Could not check for updates: {0}", error));
                else
                    await ShowMessageAsync(root, Loc.T("You're up to date"), Loc.F("You are running the latest version (v{0}).", UpdateService.CurrentVersionString));
            }
            return;
        }

        if (!manual && string.Equals(AppSettings.Current.IgnoredVersion, info.VersionString, StringComparison.OrdinalIgnoreCase))
            return;

        if (!UpdateService.IsNewer(info))
        {
            if (manual)
                await ShowMessageAsync(root, Loc.T("You're up to date"), Loc.F("You are running the latest version (v{0}).", UpdateService.CurrentVersionString));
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
            CloseButtonText = Loc.T("OK"),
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

        var content = new StackPanel { Spacing = 9, MinWidth = 430 };
        content.Children.Add(new TextBlock
        {
            Text = Loc.F("Current version: v{0}    Latest version: v{1}", UpdateService.CurrentVersionString, info.VersionString),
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
                MaxHeight = 200,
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
                Content = Loc.T("Open release page"),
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
        var shaText = new TextBlock
        {
            Text = "",
            FontSize = 10.5,
            Foreground = Palette.TextTertiary,
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = true,
            Visibility = Visibility.Collapsed,
        };
        var disableCheck = new CheckBox
        {
            Content = Loc.T("Don't check for updates anymore"),
            IsChecked = AppSettings.Current.UpdatesDisabled,
            Foreground = Palette.TextSecondary,
        };
        content.Children.Add(status);
        content.Children.Add(progress);
        content.Children.Add(shaText);
        content.Children.Add(disableCheck);

        var dialog = new ContentDialog
        {
            Title = Loc.F("Update available — v{0}", info.VersionString),
            Content = content,
            PrimaryButtonText = Loc.T("Update now"),
            SecondaryButtonText = Loc.T("Ignore this version"),
            CloseButtonText = Loc.T("Later"),
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = root,
        };
        bool downloading = false;
        bool dialogClosed = false;

        // Cached copy (from a previous prefetch or earlier prompt) is verified by SHA256 before offering it.
        if (info.PortableAssetUrl != null)
        {
            if (UpdateService.IsCacheValid(info))
            {
                string sha = UpdateService.ComputeSha256(UpdateService.GetCacheZipPath(info));
                status.Text = Loc.T("Update already downloaded and verified by SHA256 — ready to install.");
                status.Visibility = Visibility.Visible;
                shaText.Text = "SHA256: " + sha + Loc.T(" (matches published SHA256SUMS.txt)");
                shaText.Visibility = Visibility.Visible;
            }
            else
            {
                UpdateService.StartPrefetch(info);
                status.Text = Loc.T("Downloading the update package in the background…");
                status.Visibility = Visibility.Visible;
                _ = WatchPrefetchAsync(info, status, shaText, dialog.DispatcherQueue, () => dialogClosed);
            }
        }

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
                    status.Foreground = Palette.TextSecondary;
                    status.Text = Loc.T("This release has no portable package; opening the release page.");
                    try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(info.HtmlUrl) { UseShellExecute = true }); } catch { }
                    return;
                }
                downloading = true;
                status.Visibility = Visibility.Visible;
                status.Foreground = Palette.TextSecondary;
                progress.Visibility = Visibility.Visible;
                progress.Value = 0;
                progress.IsIndeterminate = true;
                status.Text = Loc.T("Preparing update…");

                var prog = new Progress<double>(p =>
                {
                    progress.IsIndeterminate = false;
                    progress.Value = Math.Clamp(p, 0, 1) * 100;
                });
                string zip = await UpdateService.EnsureCachedAsync(info, prog, () =>
                {
                    progress.IsIndeterminate = true;
                    status.Text = Loc.T("Waiting for the background download to finish…");
                });

                status.Text = Loc.T("Verifying SHA256 against the release page…");
                string sha = await Task.Run(() => UpdateService.ComputeSha256(zip));
                string? published = await UpdateService.FetchPublishedSha256Async(info.TagName, Path.GetFileName(zip));
                if (published == null)
                    throw new InvalidOperationException(Loc.T("Could not fetch SHA256SUMS.txt from the release page; unable to verify the update package."));
                if (!string.Equals(published, sha, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException(Loc.T("Update package SHA256 does not match the published checksum; update cancelled."));
                progress.IsIndeterminate = false;
                progress.Value = 100;
                shaText.Text = "SHA256: " + sha + Loc.T(" (matches published SHA256SUMS.txt)");
                shaText.Visibility = Visibility.Visible;
                status.Text = Loc.T("SHA256 verified. Backing up the current version for rollback…");

                await Task.Run(() => UpdateService.BackupCurrentApp(UpdateService.CurrentVersionString));

                status.Text = Loc.T("Update downloaded. Restarting to install…");
                UpdateService.StartApplyScript(zip);
                dialog.Hide();
                await Task.Delay(250);
                App.ShutdownForRestart();
            }
            catch (Exception ex)
            {
                downloading = false;
                progress.Visibility = Visibility.Collapsed;
                status.Visibility = Visibility.Visible;
                status.Foreground = Palette.Red;
                status.Text = Loc.F("Update failed: {0}", ex.Message);
            }
            finally
            {
                deferral.Complete();
            }
        };

        dialog.SecondaryButtonClick += (_, _) => AppSettings.SetIgnoredVersion(info.VersionString);
        dialog.Closed += (_, _) =>
        {
            dialogClosed = true;
            // Keep the setting in sync with the checkbox in both directions (a manual check can show
            // this dialog even when automatic checks were disabled, and the user may re-enable them).
            AppSettings.SetUpdatesDisabled(disableCheck.IsChecked == true);
            _dialogOpen = false;
        };

        try { await dialog.ShowAsync(); }
        catch { _dialogOpen = false; }
    }

    private static async Task WatchPrefetchAsync(UpdateInfo info, TextBlock status, TextBlock shaText, DispatcherQueue queue, Func<bool> isClosed)
    {
        string? zip = await UpdateService.WaitForPrefetchAsync(info);
        if (zip == null || !File.Exists(zip) || isClosed()) return;
        try
        {
            string sha = await Task.Run(() => UpdateService.ComputeSha256(zip));
            queue.TryEnqueue(() =>
            {
                if (isClosed()) return;
                status.Text = Loc.T("Update package downloaded in the background and verified — ready to install.");
                status.Foreground = Palette.TextSecondary;
                shaText.Text = "SHA256: " + sha + Loc.T(" (matches published SHA256SUMS.txt)");
                shaText.Visibility = Visibility.Visible;
            });
        }
        catch { }
    }
}
