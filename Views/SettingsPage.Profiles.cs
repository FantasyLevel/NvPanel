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
    private void EnsureProfiles()
    {
        if (_profilesLoaded || _loadingProfiles) return;
        _loadingProfiles = true;
        _profilesError = null;
        _profilesLoading.SetVisible(true);
        _profilesLoading.Text = Loc.T("Loading NVIDIA program profiles…");
        _ = LoadProfilesCoreAsync();
    }

    private async Task LoadProfilesCoreAsync()
    {
        try
        {
            var list = await NvDrs.LoadProfilesAsync();
            _profiles.Clear();
            _profiles.AddRange(list);
            _profilesLoaded = true;
            _profilesError = null;
        }
        catch (Exception ex)
        {
            _profilesError = ex.Message;
        }
        finally
        {
            _loadingProfiles = false;
            _profilesLoading.SetVisible(false);
            if (_mode == "program") RenderProfiles();
            UpdateSelectedBar();
        }
    }

    private void RenderProfiles()
    {
        if (!_profilesLoaded)
        {
            if (_profilesError != null)
            {
                _profilesLoading.Text = Loc.F("Failed to load program profiles: {0}", _profilesError);
                _profilesLoading.SetVisible(true);
            }
            return;
        }

        _profileResults.Children.Clear();
        string filter = _searchBox.Text.Trim();
        var matches = string.IsNullOrEmpty(filter)
            ? _profiles
            : _profiles.Where(p => p.SearchText.Contains(filter, StringComparison.OrdinalIgnoreCase)).ToList();

        if (!string.IsNullOrEmpty(filter))
        {
            // custom profiles first, then predefined
            matches = matches.OrderBy(p => p.IsPredefined ? 1 : 0).ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        int shown = 0;
        const int limit = 40;
        foreach (var p in matches)
        {
            if (shown >= limit) break;
            _profileResults.Children.Add(BuildProfileButton(p));
            shown++;
        }

        if (matches.Count == 0)
        {
            var none = Ui.T("No matching program profiles", 12.5, Palette.TextSecondary);
            none.Margin = new Thickness(8, 10, 8, 10);
            _profileResults.Children.Add(none);
            _profilesFooter.Text = Loc.T("Use Add Program in the top-right to create a profile for a new .exe");
        }
        else if (matches.Count > limit)
        {
            _profilesFooter.Text = Loc.F("{0} matches, showing the first {1} — type to narrow the list", matches.Count, limit);
        }
        else
        {
            _profilesFooter.Text = Loc.F("{0} profiles (custom profiles first)", matches.Count);
        }
    }

    private Button BuildProfileButton(DrsProfileInfo p)
    {
        bool selected = _mode == "program" && _selectedProfile == p.Name;
        var tile = Ui.IconTile(p.IsPredefined ? "Preset" : "Custom", p.IsPredefined ? Palette.Blue : Palette.AccentBright, 34, 34, 9.5);
        var texts = Ui.V(1);
        texts.Children.Add(Ui.T(p.Name, 13, Palette.TextPrimary, FontWeights.SemiBold, false));
        texts.Children.Add(Ui.T(p.Subtitle, 11.5, Palette.TextTertiary, false));
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.Children.Add(tile);
        Grid.SetColumn(texts, 1);
        texts.Margin = new Thickness(10, 0, 8, 0);
        grid.Children.Add(texts);
        var chevron = Ui.Icon("\uE76C", 11, Palette.TextTertiary);
        Grid.SetColumn(chevron, 2);
        grid.Children.Add(chevron);

        var btn = new Button
        {
            Content = grid,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(10, 7, 10, 7),
            CornerRadius = new CornerRadius(8),
            Background = selected ? Palette.AccentSoft : new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderBrush = selected ? Palette.AccentBorder : new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 0, 0, 2),
        };
        btn.Click += async (_, _) => await SelectProfileAsync(p.Name);
        return btn;
    }

    private async Task SelectProfileAsync(string name)
    {
        _selectedProfile = name;
        RenderProfiles();
        UpdateSelectedBar();
        await LoadSettingsAsync(name);
    }

}
