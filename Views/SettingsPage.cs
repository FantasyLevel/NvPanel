using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using NvPanel.Core;
using Windows.Storage.Pickers;
using Microsoft.UI.Text;
using WinRT.Interop;

namespace NvPanel.Views;

public sealed class SettingsPage : UserControl
{
    private sealed class SettingRow
    {
        public required DrsSettingDef Def { get; init; }
        public required ComboBox Combo { get; init; }
        public required Border OverrideBadge { get; init; }
        public required List<DrsOption> Options { get; init; }
        public bool Updating;
    }

    private readonly Dictionary<string, SettingRow> _rows = new();
    private readonly List<DrsProfileInfo> _profiles = new();

    private readonly Button _tabGlobal;
    private readonly Button _tabProgram;
    private readonly StackPanel _programPanel;
    private readonly StackPanel _settingsPanel;
    private readonly StackPanel _profileResults;
    private readonly TextBox _searchBox;
    private readonly Button _addButton;
    private readonly Button _resetButton;
    private readonly Button _deleteButton;
    private readonly Border _selectedBar;
    private readonly TextBlock _selectedTitle;
    private readonly TextBlock _selectedSubtitle;
    private readonly Border _selectedBadgeHost;
    private readonly Border _emptyCard;
    private readonly Border _profilesCard;
    private readonly TextBlock _profilesFooter;
    private readonly TextBlock _profilesLoading;

    private Border _toast = null!;
    private TextBlock _toastText = null!;
    private FontIcon _toastIcon = null!;
    private DispatcherTimer? _toastTimer;

    private string _mode = "global";
    private string? _selectedProfile;
    private bool _profilesLoaded;
    private bool _loadingProfiles;
    private string? _profilesError;
    private bool _canWrite;
    private int _activeToken;
    private bool _firstActivated;
    private HashSet<uint>? _availableSettings;
    private bool _availabilityRequested;

    private string? CurrentProfile => _mode == "global" ? null : _selectedProfile;

    public SettingsPage()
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

        page.Children.Add(Ui.PageHeader("3D Settings", "Global and per-application rendering settings, saved to the NVIDIA driver immediately", Ui.Badge("DRS", Palette.AccentBright)));

        // ---- tabs + actions ----
        _tabGlobal = SegButton("Global Settings", "\uE774");
        _tabProgram = SegButton("Program Settings", "\uE71D");
        _tabGlobal.Click += async (_, _) => await SelectModeAsync("global");
        _tabProgram.Click += async (_, _) => await SelectModeAsync("program");

        _resetButton = Ui.GhostButton("Reset", "\uE777");
        _resetButton.Click += ResetButton_Click;
        _deleteButton = Ui.GhostButton("Delete Profile", "\uE74D");
        _deleteButton.Click += DeleteButton_Click;
        _addButton = Ui.PrimaryButton("Add Program", "\uE710");
        _addButton.Click += AddButton_Click;

        var tabs = Ui.H(8);
        tabs.Children.Add(_tabGlobal);
        tabs.Children.Add(_tabProgram);

        var actions = Ui.H(8);
        actions.Children.Add(_resetButton);
        actions.Children.Add(_deleteButton);
        actions.Children.Add(_addButton);

        var toolbar = new Grid();
        toolbar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        toolbar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        toolbar.Children.Add(tabs);
        Grid.SetColumn(actions, 1);
        toolbar.Children.Add(actions);
        page.Children.Add(toolbar);

        // ---- program picker panel ----
        _programPanel = Ui.V(10);
        _searchBox = new TextBox
        {
            PlaceholderText = Loc.T("Search programs or profiles (e.g. dota, cyberpunk, 3dsmax)…"),
            CornerRadius = new CornerRadius(8),
            Background = Palette.Tint(0x10),
            BorderBrush = Palette.Tint(0x22),
            FontSize = 13,
        };
        _searchBox.TextChanged += (_, _) => RenderProfiles();
        _programPanel.Children.Add(_searchBox);

        _profileResults = Ui.V(2);
        _profilesFooter = Ui.T("", 11.5, Palette.TextTertiary);
        _profilesFooter.Margin = new Thickness(4, 6, 0, 0);
        _profilesLoading = Ui.T("Loading NVIDIA program profiles…", 12.5, Palette.TextSecondary);
        _profilesLoading.Margin = new Thickness(4, 8, 4, 8);
        var resultStack = Ui.V(0);
        resultStack.Children.Add(_profilesLoading);
        resultStack.Children.Add(_profileResults);
        resultStack.Children.Add(_profilesFooter);
        var resultScroll = new ScrollViewer
        {
            MaxHeight = 196,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = resultStack,
        };
        _profilesCard = Ui.Card(resultScroll, new Thickness(8));
        _programPanel.Children.Add(_profilesCard);
        page.Children.Add(_programPanel);

        // ---- selected profile summary ----
        _selectedTitle = Ui.T("Global Settings", 16, Palette.TextPrimary, FontWeights.SemiBold, false);
        _selectedSubtitle = Ui.T("", 12, Palette.TextSecondary);
        _selectedBadgeHost = new Border { VerticalAlignment = VerticalAlignment.Center };
        var selectedTexts = Ui.V(2);
        selectedTexts.Children.Add(_selectedTitle);
        selectedTexts.Children.Add(_selectedSubtitle);
        var selectedGrid = new Grid();
        selectedGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        selectedGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        selectedGrid.Children.Add(selectedTexts);
        Grid.SetColumn(_selectedBadgeHost, 1);
        selectedGrid.Children.Add(_selectedBadgeHost);
        _selectedBar = Ui.Card(selectedGrid, new Thickness(18, 12, 18, 12), Palette.AccentTint(0x14), Palette.AccentTint(0x40), 12);
        page.Children.Add(_selectedBar);

        // ---- settings cards ----
        _settingsPanel = Ui.V(14);
        foreach (string group in DrsCatalog.Groups)
        {
            var defs = DrsCatalog.All.Where(d => d.Group == group).ToList();
            if (defs.Count == 0) continue;
            var groupStack = Ui.V(0);
            var head = Ui.H(10);
            head.Children.Add(Ui.IconTile(GroupGlyph(group), GroupBrush(group), 32, 32, 10));
            head.Children.Add(Ui.T(group, 15, Palette.TextPrimary, FontWeights.SemiBold, false));
            head.Children.Add(Ui.T(Loc.F("{0} items", defs.Count), 11.5, Palette.TextTertiary, false));
            groupStack.Children.Add(head);
            groupStack.Children.Add(Ui.Divider(10, 0));
            for (int i = 0; i < defs.Count; i++)
                groupStack.Children.Add(BuildSettingRow(defs[i], i == defs.Count - 1));
            _settingsPanel.Children.Add(Ui.Card(groupStack, new Thickness(20, 16, 20, 6)));
        }
        page.Children.Add(_settingsPanel);

        // ---- empty state (program mode, no selection) ----
        _emptyCard = BuildEmptyCard();
        page.Children.Add(_emptyCard);

        // ---- toast overlay ----
        _toastIcon = Ui.Icon("\uE73E", 13, Palette.AccentBright);
        _toastText = Ui.T("", 12.5, Palette.TextPrimary, FontWeights.SemiBold, false);
        var toastContent = Ui.H(8);
        toastContent.Children.Add(_toastIcon);
        toastContent.Children.Add(_toastText);
        _toast = new Border
        {
            Child = toastContent,
            Background = Palette.ToastBackground,
            BorderBrush = Palette.AccentTint(0x55),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16, 9, 16, 9),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 0, 22),
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false,
        };
        root.Children.Add(_toast);

        Content = root;
        Loaded += (_, _) => { if (!_firstActivated) { _firstActivated = true; _ = ActivateInitialAsync(); } };
    }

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
