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
    private async Task ActivateInitialAsync()
    {
        _mode = "global";
        _selectedProfile = null;
        UpdateTabs();
        _programPanel.SetVisible(false);
        UpdateSelectedBar();
        await LoadSettingsAsync(null);
        EnsureProfiles();
        _ = LoadAvailabilityAsync();
    }

    private async Task SelectModeAsync(string mode)
    {
        if (_mode == mode) return;
        _mode = mode;
        UpdateTabs();
        _programPanel.SetVisible(mode == "program");

        if (mode == "program")
        {
            EnsureProfiles();
            if (_profilesLoaded) RenderProfiles();
            UpdateSelectedBar();
            if (_selectedProfile != null)
                await LoadSettingsAsync(_selectedProfile);
            else
                ShowNoSelection();
        }
        else
        {
            UpdateSelectedBar();
            await LoadSettingsAsync(null);
        }
    }

    private void ShowNoSelection()
    {
        _activeToken++;
        _canWrite = false;
        _settingsPanel.SetVisible(false);
        _selectedBar.SetVisible(false);
        _emptyCard.SetVisible(true);
        _resetButton.IsEnabled = false;
        _deleteButton.SetVisible(false);
    }

    private void UpdateSelectedBar()
    {
        bool hasSelection = _mode == "global" || _selectedProfile != null;
        bool visible = hasSelection;
        _selectedBar.SetVisible(visible);
        _settingsPanel.SetVisible(visible);
        _emptyCard.SetVisible(!visible && _mode == "program");
        _resetButton.IsEnabled = visible;

        if (_mode == "global")
        {
            _selectedTitle.Text = Loc.T("Global Settings");
            _selectedSubtitle.Text = Loc.T("Applies to all programs  ·  unmodified options use NVIDIA driver defaults");
            _selectedBadgeHost.Child = Ui.Badge("Global", Palette.AccentBright);
            _deleteButton.SetVisible(false);
            return;
        }

        var p = _selectedProfile == null ? null : _profiles.FirstOrDefault(x => x.Name == _selectedProfile);
        _deleteButton.SetVisible(p != null && !p.IsPredefined);
        if (p == null)
        {
            if (_selectedProfile != null)
            {
                _selectedTitle.Text = _selectedProfile;
                _selectedSubtitle.Text = Loc.T("Loading profile…");
                _selectedBadgeHost.Child = Ui.Badge("Program", Palette.Blue);
            }
            return;
        }
        _selectedTitle.Text = p.Name;
        _selectedSubtitle.Text = p.Subtitle;
        _selectedBadgeHost.Child = p.IsPredefined ? Ui.Badge("NVIDIA Preset", Palette.Blue) : Ui.Badge("Custom profile", Palette.AccentBright);
    }

}
