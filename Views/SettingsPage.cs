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
}
