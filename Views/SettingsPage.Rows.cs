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
    private static string GroupGlyph(string group) => group switch
    {
        "Performance & Latency" => "FPS",
        "Anti-aliasing" => "AA",
        "Texture Filtering" => "AF",
        _ => "AO",
    };

    private static SolidColorBrush GroupBrush(string group) => group switch
    {
        "Performance & Latency" => Palette.AccentBright,
        "Anti-aliasing" => Palette.Blue,
        "Texture Filtering" => Palette.Amber,
        _ => Palette.Purple,
    };

    private static Button SegButton(string text, string glyph)
    {
        var content = Ui.H(8);
        content.Children.Add(Ui.Icon(glyph, 13, Palette.TextSecondary));
        content.Children.Add(Ui.T(text, 13.5, Palette.TextPrimary, FontWeights.SemiBold, false));
        return new Button
        {
            Content = content,
            Height = 38,
            MinWidth = 112,
            Padding = new Thickness(16, 0, 16, 0),
            CornerRadius = new CornerRadius(9),
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
    }

    private Border BuildEmptyCard()
    {
        var stack = Ui.V(10);
        stack.HorizontalAlignment = HorizontalAlignment.Center;
        stack.VerticalAlignment = VerticalAlignment.Center;
        stack.Margin = new Thickness(20, 34, 20, 34);
        var icon = Ui.IconTile("APP", Palette.TextSecondary, 46, 46, 11);
        icon.HorizontalAlignment = HorizontalAlignment.Center;
        stack.Children.Add(icon);
        var title = Ui.T("No program selected", 17, Palette.TextPrimary, FontWeights.SemiBold, false);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        stack.Children.Add(title);
        var desc = Ui.T("Search and select an existing profile above, or click Add Program to choose an .exe file.\nNV Panel stores its 3D settings separately without touching global settings.", 12.5, Palette.TextSecondary);
        desc.TextAlignment = TextAlignment.Center;
        desc.MaxWidth = 520;
        stack.Children.Add(desc);
        var btn = Ui.PrimaryButton("Add program (.exe)", "\uE710");
        btn.HorizontalAlignment = HorizontalAlignment.Center;
        btn.Margin = new Thickness(0, 6, 0, 0);
        btn.Click += AddButton_Click;
        stack.Children.Add(btn);
        return Ui.Card(stack, new Thickness(20));
    }

    private Border BuildSettingRow(DrsSettingDef def, bool isLast)
    {
        var badge = Ui.Badge("Customized", Palette.AccentBright, 0x26);
        badge.Visibility = Visibility.Collapsed;
        badge.Margin = new Thickness(0, 0, 8, 0);

        var combo = new ComboBox
        {
            Style = (Style)Application.Current.Resources["SettingComboStyle"],
            MinWidth = 230,
            MaxWidth = 250,
        };
        var options = def.Options.Values.ToList();
        foreach (var opt in options)
            combo.Items.Add(new ComboBoxItem { Content = Loc.T(opt.Label), Tag = opt.Value });

        var row = new SettingRow { Def = def, Combo = combo, OverrideBadge = badge, Options = options };
        _rows[def.Key] = row;

        var nameRow = Ui.H(0);
        nameRow.Children.Add(Ui.T(def.Name, 14, Palette.TextPrimary, FontWeights.SemiBold, false));
        nameRow.Children.Add(badge);

        var left = Ui.V(4);
        left.Children.Add(nameRow);
        left.Children.Add(Ui.T(def.Description, 12, Palette.TextSecondary));
        left.Margin = new Thickness(0, 0, 16, 0);
        left.VerticalAlignment = VerticalAlignment.Center;

        var right = Ui.H(0);
        right.VerticalAlignment = VerticalAlignment.Center;
        right.Children.Add(combo);

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.Children.Add(left);
        Grid.SetColumn(right, 1);
        grid.Children.Add(right);

        var border = new Border
        {
            Child = grid,
            Padding = new Thickness(0, 14, 0, isLast ? 10 : 14),
            BorderBrush = Palette.Tint(0x10),
            BorderThickness = new Thickness(0, 0, 0, isLast ? 0 : 1),
        };

        combo.SelectionChanged += async (_, _) => await Combo_SelectionChanged(row);
        return border;
    }

    private void UpdateTabs()
    {
        var transparent = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        void Style(Button b, bool selected, bool primaryIcon)
        {
            b.Background = selected ? Palette.AccentTint(0x26) : Palette.Tint(0x0A);
            b.BorderBrush = selected ? Palette.AccentTint(0x66) : Palette.Tint(0x18);
            b.Foreground = selected ? Palette.AccentBright : Palette.TextSecondary;
            if (b.Content is StackPanel sp)
            {
                foreach (var child in sp.Children)
                {
                    if (child is FontIcon fi) fi.Foreground = selected ? Palette.AccentBright : Palette.TextSecondary;
                    if (child is TextBlock tb) tb.Foreground = selected ? Palette.TextPrimary : Palette.TextSecondary;
                }
            }
        }
        Style(_tabGlobal, _mode == "global", true);
        Style(_tabProgram, _mode == "program", false);
    }

    private async Task LoadAvailabilityAsync()
    {
        if (_availabilityRequested) return;
        _availabilityRequested = true;
        try
        {
            _availableSettings = await NvDrs.LoadAvailableSettingIdsAsync();
        }
        catch
        {
            _availableSettings = null; // fall back to showing every setting
        }
        ApplyAvailability();
    }

    private bool IsSupported(SettingRow row)
    {
        if (_availableSettings == null) return true;
        if (!_availableSettings.Contains(row.Def.Id)) return false;
        if (row.Def.CompanionId.HasValue && !_availableSettings.Contains(row.Def.CompanionId.Value)) return false;
        return true;
    }

    private static void StyleBadge(Border badge, string text, SolidColorBrush fg, byte alpha)
    {
        text = Loc.T(text);
        badge.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(alpha, fg.Color.R, fg.Color.G, fg.Color.B));
        badge.BorderBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(0x50, fg.Color.R, fg.Color.G, fg.Color.B));
        if (badge.Child is TextBlock tb)
        {
            tb.Text = text;
            tb.Foreground = fg;
        }
    }

    private void ApplyAvailability()
    {
        if (_availableSettings == null) return;
        foreach (var row in _rows.Values)
        {
            if (IsSupported(row))
            {
                StyleBadge(row.OverrideBadge, "Customized", Palette.AccentBright, 0x26);
            }
            else
            {
                StyleBadge(row.OverrideBadge, "Not supported by driver", Palette.TextSecondary, 0x1A);
                row.OverrideBadge.Visibility = Visibility.Visible;
                row.Updating = true;
                row.Combo.SelectedIndex = -1;
                row.Updating = false;
                row.Combo.IsEnabled = false;
                row.Combo.PlaceholderText = Loc.T("Not supported");
            }
        }
    }

    public void OnActivated()
    {
        if (!_firstActivated) return; // Loaded handler will activate
        UpdateTabs();
        _programPanel.SetVisible(_mode == "program");
        UpdateSelectedBar();
        if (CurrentProfile != null || _mode == "global")
            _ = LoadSettingsAsync(CurrentProfile);
        EnsureProfiles();
    }

    private async Task LoadSettingsAsync(string? profile)
    {
        int token = ++_activeToken;
        _canWrite = false;
        _settingsPanel.Opacity = 0.55;
        _settingsPanel.IsHitTestVisible = false;
        _resetButton.IsEnabled = false;
        try
        {
            var values = await NvDrs.ReadSettingsAsync(profile);
            if (token != _activeToken) return;
            ApplySnapshot(values);
            _canWrite = true;
        }
        catch (Exception ex)
        {
            if (token == _activeToken) ShowToast(Loc.F("Failed to read 3D settings: {0}", ex.Message), true);
        }
        finally
        {
            if (token == _activeToken)
            {
                _settingsPanel.Opacity = 1;
                _settingsPanel.IsHitTestVisible = true;
                _resetButton.IsEnabled = _mode == "global" || _selectedProfile != null;
            }
        }
    }

    private void ApplySnapshot(Dictionary<string, DrsReadValue> values)
    {
        foreach (var row in _rows.Values)
        {
            if (!IsSupported(row))
            {
                row.Updating = true;
                row.Combo.SelectedIndex = -1;
                row.Updating = false;
                StyleBadge(row.OverrideBadge, "Not supported by driver", Palette.TextSecondary, 0x1A);
                row.OverrideBadge.Visibility = Visibility.Visible;
                continue;
            }
            if (!values.TryGetValue(row.Def.Key, out var entry)) entry = new DrsReadValue(row.Def.DefaultValue, false);
            uint value = entry.Value;
            int idx = row.Options.FindIndex(o => o.Value == value);
            if (idx < 0)
            {
                var custom = new DrsOption(Loc.F("Current value (0x{0:X})", value), value);
                row.Options.Add(custom);
                row.Combo.Items.Add(new ComboBoxItem { Content = custom.Label, Tag = custom.Value });
                idx = row.Options.Count - 1;
            }
            row.Updating = true;
            row.Combo.SelectedIndex = idx;
            row.Updating = false;
            row.OverrideBadge.Visibility = entry.IsLocal && value != row.Def.DefaultValue ? Visibility.Visible : Visibility.Collapsed;
        }
        ApplyAvailability();
    }

    private async Task Combo_SelectionChanged(SettingRow row)
    {
        if (row.Updating || !_canWrite || !IsSupported(row)) return;
        int idx = row.Combo.SelectedIndex;
        if (idx < 0 || idx >= row.Options.Count) return;
        var opt = row.Options[idx];
        string? profile = CurrentProfile;
        if (_mode == "program" && profile == null) return;

        int token = _activeToken;
        row.Combo.IsEnabled = false;
        try
        {
            await NvDrs.WriteSettingAsync(profile, row.Def, opt.Value);
            if (token == _activeToken)
            {
                row.OverrideBadge.Visibility = opt.Value == row.Def.DefaultValue ? Visibility.Collapsed : Visibility.Visible;
                ShowToast(Loc.F("Saved: {0} → {1}", Loc.T(row.Def.Name), Loc.T(opt.Label)));
            }
        }
        catch (Exception ex)
        {
            ShowToast(Loc.F("Save failed: {0} (try running as administrator)", ex.Message), true);
            if (token == _activeToken) _ = LoadSettingsAsync(profile);
        }
        finally
        {
            row.Combo.IsEnabled = true;
        }
    }

}
