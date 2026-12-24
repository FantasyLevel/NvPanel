using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using NvPanel.Core;
using Windows.Storage.Pickers;
using Microsoft.UI.Text;
using WinRT.Interop;

namespace NvPanel.Views;

public sealed partial class SettingsPage : UserControl
{
    private async void ResetButton_Click(object sender, RoutedEventArgs e)
    {
        if (_mode == "program" && _selectedProfile == null) return;
        string? profile = CurrentProfile;
        _resetButton.IsEnabled = false;
        try
        {
            await NvDrs.ResetProfileAsync(profile);
            await LoadSettingsAsync(profile);
            ShowToast(_mode == "global" ? Loc.T("Global 3D settings restored to defaults") : Loc.F("Reset NV Panel settings for “{0}”", profile));
        }
        catch (Exception ex)
        {
            ShowToast(Loc.F("Reset failed: {0}", ex.Message), true);
            _resetButton.IsEnabled = true;
        }
    }

    private async void AddButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var picker = new FileOpenPicker
            {
                SuggestedStartLocation = PickerLocationId.ComputerFolder,
                ViewMode = PickerViewMode.List,
            };
            picker.FileTypeFilter.Add(".exe");
            if (App.MainWindow != null)
                InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(App.MainWindow));
            var file = await picker.PickSingleFileAsync();
            if (file == null || string.IsNullOrEmpty(file.Path)) return;

            string exePath = file.Path;
            if (!_profilesLoaded)
            {
                _profilesLoaded = true;
                try
                {
                    var list = await NvDrs.LoadProfilesAsync();
                    _profiles.Clear();
                    _profiles.AddRange(list);
                }
                catch { _profilesLoaded = false; }
            }

            string normalized = exePath.Replace('/', '\\');
            var existing = _profiles.FirstOrDefault(p => p.Apps.Any(a => string.Equals(a.Replace('/', '\\'), normalized, StringComparison.OrdinalIgnoreCase)));
            if (existing != null)
            {
                _mode = "program";
                _selectedProfile = existing.Name;
                UpdateTabs();
                _programPanel.SetVisible(true);
                _searchBox.Text = "";
                RenderProfiles();
                UpdateSelectedBar();
                await LoadSettingsAsync(existing.Name);
                ShowToast(Loc.F("Found existing profile: {0}", existing.Name));
                return;
            }

            _addButton.IsEnabled = false;
            string name = await NvDrs.CreateProfileForAppAsync(exePath, Path.GetFileNameWithoutExtension(exePath));
            try
            {
                var list = await NvDrs.LoadProfilesAsync();
                _profiles.Clear();
                _profiles.AddRange(list);
                _profilesLoaded = true;
            }
            catch { /* list will refresh next time */ }
            _mode = "program";
            _selectedProfile = name;
            UpdateTabs();
            _programPanel.SetVisible(true);
            _searchBox.Text = "";
            RenderProfiles();
            UpdateSelectedBar();
            await LoadSettingsAsync(name);
            ShowToast(Loc.F("Created program profile: {0}", name));
        }
        catch (Exception ex)
        {
            ShowToast(Loc.F("Failed to add program: {0}", ex.Message), true);
        }
        finally
        {
            _addButton.IsEnabled = true;
        }
    }

    private async void DeleteButton_Click(object sender, RoutedEventArgs e)
    {
        if (_mode != "program" || _selectedProfile == null) return;
        var profile = _profiles.FirstOrDefault(p => p.Name == _selectedProfile);
        if (profile == null || profile.IsPredefined) return;

        var dialog = new ContentDialog
        {
            Title = Loc.T("Delete program profile?"),
            Content = Loc.F("This deletes “{0}” and all of its custom 3D settings. Other NVIDIA preset profiles are not affected.", profile.Name),
            PrimaryButtonText = Loc.T("Delete"),
            CloseButtonText = Loc.T("Cancel"),
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = XamlRoot,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;

        try
        {
            await NvDrs.DeleteCustomProfileAsync(profile.Name);
            _profiles.RemoveAll(p => p.Name == profile.Name);
            _selectedProfile = null;
            RenderProfiles();
            ShowNoSelection();
            ShowToast(Loc.F("Deleted profile: {0}", profile.Name));
        }
        catch (Exception ex)
        {
            ShowToast(Loc.F("Delete failed: {0}", ex.Message), true);
        }
    }

    private void ShowToast(string message, bool isError = false)
    {
        _toastText.Text = message;
        _toastIcon.Glyph = isError ? "\uE783" : "\uE73E";
        _toastIcon.Foreground = isError ? Palette.Red : Palette.AccentBright;
        _toast.BorderBrush = isError ? Palette.Alpha(Palette.Red, 0x66) : Palette.AccentTint(0x55);
        _toast.Visibility = Visibility.Visible;

        if (_toastTimer == null)
        {
            _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2600) };
            _toastTimer.Tick += (_, _) => { _toastTimer!.Stop(); _toast.Visibility = Visibility.Collapsed; };
        }
        _toastTimer.Stop();
        _toastTimer.Start();
    }
}
