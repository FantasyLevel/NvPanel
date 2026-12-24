using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using NvPanel.Core;
using Microsoft.UI.Text;
using Windows.Foundation;

namespace NvPanel.Views;

public sealed class DisplayPage : UserControl
{
    private DisplayState? _state;
    private DisplayMode? _lastMode;
    private bool _loadingCombos;
    private bool _loadingDvc;

    private readonly ComboBox _resolutionCombo = new() { Style = (Style)Application.Current.Resources["SettingComboStyle"], HorizontalAlignment = HorizontalAlignment.Stretch, MaxWidth = 420, MinWidth = 260 };
    private readonly ComboBox _refreshCombo = new() { Style = (Style)Application.Current.Resources["SettingComboStyle"], HorizontalAlignment = HorizontalAlignment.Stretch, MaxWidth = 420, MinWidth = 260 };
    private readonly Button _applyBtn;
    private readonly Button _revertBtn;
    private readonly InfoBar _infoBar = new() { IsOpen = false, IsClosable = false, CornerRadius = new CornerRadius(10), IsIconVisible = true };

    private readonly TextBlock _modeText = Ui.T("—", 30, Palette.TextPrimary, FontWeights.SemiBold, false);
    private readonly TextBlock _modeSub = Ui.T("", 13, Palette.TextSecondary);

    private readonly TextBlock _dvcValue = Ui.T("50%", 38, Palette.TextPrimary, FontWeights.SemiBold, false);
    private readonly TextBlock _dvcDesc = Ui.T("Natural", 13, Palette.TextSecondary);
    private readonly Slider _dvcSlider = new() { Minimum = 0, Maximum = 100, StepFrequency = 1, IsThumbToolTipEnabled = false };
    private readonly TextBlock _dvcStatus = Ui.T("", 12, Palette.TextTertiary);
    private readonly Button _dvcReset;
    private readonly TextBlock _dvcResetText = Ui.T("Reset to 50%", 13.5, Palette.TextPrimary, FontWeights.SemiBold, false);
    private readonly TextBlock _dvcDefaultText = Ui.T("Default 50%", 11.5, Palette.TextSecondary, FontWeights.SemiBold, false);
    private readonly TextBlock _dvcScaleMin = Ui.T("0 · Soft", 11, Palette.TextTertiary, null, false);
    private readonly TextBlock _dvcScaleMid = Ui.T("50 · Natural", 11, Palette.TextTertiary, null, false);
    private readonly TextBlock _dvcScaleMax = Ui.T("100 · Vivid", 11, Palette.TextTertiary, null, false);
    private int _dvcMin;
    private int _dvcMax = 100;
    private int _dvcDefault = 50;

    private readonly TextBlock _infoAdapter = Ui.T("—", 12.5, Palette.TextPrimary, FontWeights.SemiBold);
    private readonly TextBlock _infoMonitor = Ui.T("—", 12.5, Palette.TextPrimary, FontWeights.SemiBold);
    private readonly TextBlock _infoDevice = Ui.T("—", 12.5, Palette.TextPrimary, FontWeights.SemiBold);
    private readonly TextBlock _infoDriver = Ui.T("—", 12.5, Palette.TextPrimary, FontWeights.SemiBold);
    private readonly TextBlock _infoModes = Ui.T("—", 12.5, Palette.TextPrimary, FontWeights.SemiBold);
    private readonly TextBlock _infoColor = Ui.T("—", 12.5, Palette.TextPrimary, FontWeights.SemiBold);

    public DisplayPage()
    {
        var root = new Grid();
        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Padding = new Thickness(28, 14, 28, 28),
        };
        root.Children.Add(scroll);
        var page = Ui.V(16);
        scroll.Content = page;

        var headerBadge = Ui.Badge("Win32 + NVAPI", Palette.Blue);
        page.Children.Add(Ui.PageHeader("Display", "Resolution, refresh rate and NVIDIA Digital Vibrance", headerBadge));

        var columns = new Grid { ColumnSpacing = 14 };
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.08, GridUnitType.Star) });
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        // ---- display mode card ----
        _applyBtn = Ui.PrimaryButton("Apply changes", "\uE73E");
        _revertBtn = Ui.GhostButton("Revert", "\uE7A7");
        _revertBtn.IsEnabled = false;
        _applyBtn.Click += ApplyButton_Click;
        _revertBtn.Click += RevertButton_Click;

        var modeStack = Ui.V(0);
        var modeHead = Ui.H(10);
        modeHead.Children.Add(Ui.DisplayIconTile(Palette.Blue, 34, 34, 20));
        var modeHeadText = Ui.V(1);
        modeHeadText.Children.Add(Ui.T("Display Mode", 15, Palette.TextPrimary, FontWeights.SemiBold, false));
        modeHeadText.Children.Add(Ui.T("Current resolution and refresh rate", 11.5, Palette.TextTertiary, false));
        modeHead.Children.Add(modeHeadText);
        modeStack.Children.Add(modeHead);

        var current = Ui.V(3);
        current.Margin = new Thickness(0, 16, 0, 0);
        current.Children.Add(_modeText);
        current.Children.Add(_modeSub);
        modeStack.Children.Add(current);
        modeStack.Children.Add(Ui.Divider(14, 14));

        modeStack.Children.Add(Ui.T("Resolution", 12.5, Palette.TextSecondary, FontWeights.SemiBold, false));
        _resolutionCombo.Margin = new Thickness(0, 6, 0, 0);
        _resolutionCombo.SelectionChanged += ResolutionCombo_SelectionChanged;
        modeStack.Children.Add(_resolutionCombo);

        var refLabel = Ui.T("Refresh rate", 12.5, Palette.TextSecondary, FontWeights.SemiBold, false);
        refLabel.Margin = new Thickness(0, 12, 0, 0);
        modeStack.Children.Add(refLabel);
        _refreshCombo.Margin = new Thickness(0, 6, 0, 0);
        modeStack.Children.Add(_refreshCombo);

        var note = Ui.T("The display switches immediately. If anything looks wrong, click Revert.", 11.5, Palette.TextTertiary);
        note.Margin = new Thickness(0, 12, 0, 0);
        modeStack.Children.Add(note);

        var buttons = Ui.H(10);
        buttons.Margin = new Thickness(0, 14, 0, 0);
        buttons.Children.Add(_applyBtn);
        buttons.Children.Add(_revertBtn);
        modeStack.Children.Add(buttons);

        _infoBar.Margin = new Thickness(0, 12, 0, 0);
        modeStack.Children.Add(_infoBar);
        var modeCard = Ui.Card(modeStack, new Thickness(20, 18, 20, 18));
        columns.Children.Add(modeCard);

        // ---- DVC card ----
        var resetContent = Ui.H(7);
        resetContent.Children.Add(Ui.Icon("\uE777", 13, Palette.TextPrimary));
        resetContent.Children.Add(_dvcResetText);
        _dvcReset = new Button
        {
            Style = (Style)Application.Current.Resources["GhostButtonStyle"],
            Content = resetContent,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        _dvcReset.Click += (_, _) => { _dvcSlider.Value = _dvcDefault; };
        _dvcSlider.ValueChanged += DvcSlider_ValueChanged;

        var dvcStack = Ui.V(0);
        var dvcHead = Ui.H(10);
        dvcHead.Children.Add(Ui.IconTile("DVC", Palette.Purple, 34, 34, 9.5));
        var dvcHeadText = Ui.V(1);
        dvcHeadText.Children.Add(Ui.T("NVIDIA Digital Vibrance", 15, Palette.TextPrimary, FontWeights.SemiBold, false));
        dvcHeadText.Children.Add(Ui.T("Boost color saturation for a more vivid picture", 11.5, Palette.TextTertiary, false));
        dvcHead.Children.Add(dvcHeadText);
        dvcStack.Children.Add(dvcHead);

        var dvcValueRow = Ui.H(10);
        dvcValueRow.Margin = new Thickness(0, 16, 0, 0);
        dvcValueRow.Children.Add(_dvcValue);
        var defaultBadge = Ui.Badge("Default 50%", Palette.TextSecondary);
        defaultBadge.Child = _dvcDefaultText;
        defaultBadge.Margin = new Thickness(0, 8, 0, 0);
        dvcValueRow.Children.Add(defaultBadge);
        dvcStack.Children.Add(dvcValueRow);
        _dvcDesc.Margin = new Thickness(0, 2, 0, 0);
        dvcStack.Children.Add(_dvcDesc);

        _dvcSlider.Margin = new Thickness(-4, 14, -4, 0);
        dvcStack.Children.Add(_dvcSlider);

        var scale = new Grid();
        scale.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        scale.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        scale.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        scale.Children.Add(_dvcScaleMin);
        _dvcScaleMid.HorizontalAlignment = HorizontalAlignment.Center; Grid.SetColumn(_dvcScaleMid, 1); scale.Children.Add(_dvcScaleMid);
        _dvcScaleMax.HorizontalAlignment = HorizontalAlignment.Right; Grid.SetColumn(_dvcScaleMax, 2); scale.Children.Add(_dvcScaleMax);
        dvcStack.Children.Add(scale);

        var preview = new Border
        {
            Height = 10,
            CornerRadius = new CornerRadius(5),
            Margin = new Thickness(0, 16, 0, 0),
            Background = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0.5),
                EndPoint = new Point(1, 0.5),
                GradientStops =
                {
                    new GradientStop { Color = Palette.C("#8A8F98"), Offset = 0 },
                    new GradientStop { Color = Palette.C("#4AA8FF"), Offset = 0.28 },
                    new GradientStop { Color = Palette.C("#76B900"), Offset = 0.5 },
                    new GradientStop { Color = Palette.C("#FFD43B"), Offset = 0.74 },
                    new GradientStop { Color = Palette.C("#FF4D8D"), Offset = 1 },
                },
            },
        };
        dvcStack.Children.Add(preview);

        var dvcNote = Ui.T("Digital Vibrance is applied by the NVIDIA driver to the current display and re-applied after switching resolution.", 11.5, Palette.TextTertiary);
        dvcNote.Margin = new Thickness(0, 12, 0, 0);
        dvcStack.Children.Add(dvcNote);

        _dvcReset.Margin = new Thickness(0, 14, 0, 0);
        dvcStack.Children.Add(_dvcReset);
        _dvcStatus.Margin = new Thickness(2, 8, 0, 0);
        dvcStack.Children.Add(_dvcStatus);

        var dvcCard = Ui.Card(dvcStack, new Thickness(20, 18, 20, 18));
        Grid.SetColumn(dvcCard, 1);
        columns.Children.Add(dvcCard);
        page.Children.Add(columns);

        // ---- display info card ----
        var infoStack = Ui.V(0);
        var infoTitle = Ui.T("Display Information", 15, Palette.TextPrimary, FontWeights.SemiBold, false);
        infoStack.Children.Add(infoTitle);
        var infoGrid = new Grid { ColumnSpacing = 28, RowSpacing = 10, Margin = new Thickness(0, 14, 0, 0) };
        infoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        infoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        AddInfoRow(infoGrid, 0, 0, "Display adapter", _infoAdapter);
        AddInfoRow(infoGrid, 0, 1, "Display device", _infoMonitor);
        AddInfoRow(infoGrid, 1, 0, "Device name", _infoDevice);
        AddInfoRow(infoGrid, 1, 1, "NVIDIA driver", _infoDriver);
        AddInfoRow(infoGrid, 2, 0, "Available modes", _infoModes);
        AddInfoRow(infoGrid, 2, 1, "Color depth", _infoColor);
        infoStack.Children.Add(infoGrid);
        page.Children.Add(Ui.Card(infoStack, new Thickness(20, 18, 20, 18)));

        Content = root;
        Loaded += (_, _) => OnActivated();
    }

    private static void AddInfoRow(Grid grid, int row, int column, string label, TextBlock value)
    {
        if (grid.RowDefinitions.Count <= row) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var cell = Ui.H(12);
        cell.Children.Add(Ui.T(label, 12.5, Palette.TextTertiary, null, false));
        cell.Children.Add(value);
        Grid.SetRow(cell, row);
        Grid.SetColumn(cell, column);
        grid.Children.Add(cell);
    }

    public void OnActivated()
    {
        ReloadDisplay();
        SyncDvc();
    }

    private void ReloadDisplay()
    {
        try
        {
            _state = DisplayNative.GetState();
        }
        catch (Exception ex)
        {
            ShowInfo(Loc.F("Failed to read display information: {0}", ex.Message), InfoBarSeverity.Error);
            return;
        }

        var st = _state;
        _modeText.Text = $"{st.Width} × {st.Height}";
        _modeSub.Text = Loc.F("{0} Hz  ·  {1}-bit color  ·  {2}", st.RefreshRate, st.BitsPerPixel, st.DeviceName.Replace(@"\\.\", ""));

        _loadingCombos = true;
        _resolutionCombo.Items.Clear();
        var resolutions = st.Modes.Select(m => (m.Width, m.Height)).Distinct().ToList();
        int selectedResolutionIndex = 0;
        for (int i = 0; i < resolutions.Count; i++)
        {
            var r = resolutions[i];
            _resolutionCombo.Items.Add(new ComboBoxItem { Content = $"{r.Width} × {r.Height}", Tag = r });
            if (r.Width == st.Width && r.Height == st.Height) selectedResolutionIndex = i;
        }
        _resolutionCombo.SelectedIndex = selectedResolutionIndex;
        PopulateRefreshRates(resolutions.Count > 0 ? resolutions[selectedResolutionIndex] : (st.Width, st.Height), st.RefreshRate);
        _loadingCombos = false;

        _infoAdapter.Text = st.AdapterName;
        _infoMonitor.Text = st.MonitorName;
        _infoDevice.Text = st.DeviceName;
        _infoDriver.Text = "NVIDIA " + (NvContext.Api?.Info.DriverVersion ?? "—");
        _infoModes.Text = Loc.F("{0}", st.Modes.Count);
        _infoColor.Text = Loc.F("{0}-bit (True Color)", st.BitsPerPixel);
        _revertBtn.IsEnabled = _lastMode != null;
    }

    private void PopulateRefreshRates((int Width, int Height) resolution, int preferredHz)
    {
        _refreshCombo.Items.Clear();
        if (_state == null) return;
        var rates = _state.Modes.Where(m => m.Width == resolution.Width && m.Height == resolution.Height)
            .Select(m => m.RefreshRate).Distinct().OrderByDescending(r => r).ToList();
        if (rates.Count == 0) rates.Add(preferredHz > 0 ? preferredHz : 60);
        int selected = 0;
        for (int i = 0; i < rates.Count; i++)
        {
            _refreshCombo.Items.Add(new ComboBoxItem { Content = $"{rates[i]} Hz", Tag = rates[i] });
            if (rates[i] == preferredHz) selected = i;
        }
        _refreshCombo.SelectedIndex = selected;
    }

    private void ResolutionCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingCombos) return;
        if (_resolutionCombo.SelectedItem is ComboBoxItem { Tag: ValueTuple<int, int> res })
        {
            _loadingCombos = true;
            PopulateRefreshRates((res.Item1, res.Item2), 0);
            _loadingCombos = false;
            _infoBar.IsOpen = false;
        }
    }

    private async void ApplyButton_Click(object sender, RoutedEventArgs e)
    {
        if (_loadingCombos || _resolutionCombo.SelectedItem is not ComboBoxItem { Tag: ValueTuple<int, int> res }) return;
        if (_refreshCombo.SelectedItem is not ComboBoxItem { Tag: int hz }) return;

        var previous = _state != null ? new DisplayMode(_state.Width, _state.Height, _state.RefreshRate) : null;
        if (previous != null && previous.Width == res.Item1 && previous.Height == res.Item2 && previous.RefreshRate == hz)
        {
            ShowInfo(Loc.T("This display mode is already active"), InfoBarSeverity.Informational);
            return;
        }

        _applyBtn.IsEnabled = false;
        _infoBar.IsOpen = false;
        var result = await Task.Run(() => DisplayNative.Apply(res.Item1, res.Item2, hz));
        _applyBtn.IsEnabled = true;

        if (result.Success)
        {
            _lastMode = previous;
            ShowInfo(result.Message, InfoBarSeverity.Success);
            ReloadDisplay();
            SyncDvc();
        }
        else
        {
            ShowInfo(result.Message, InfoBarSeverity.Error);
            ReloadDisplay();
        }
    }

    private async void RevertButton_Click(object sender, RoutedEventArgs e)
    {
        if (_lastMode == null) return;
        var target = _lastMode;
        _revertBtn.IsEnabled = false;
        var result = await Task.Run(() => DisplayNative.Apply(target.Width, target.Height, target.RefreshRate));
        if (result.Success)
        {
            _lastMode = null;
            ShowInfo(Loc.F("Reverted to {0} × {1} @ {2} Hz", target.Width, target.Height, target.RefreshRate), InfoBarSeverity.Success);
            ReloadDisplay();
            SyncDvc();
        }
        else
        {
            _revertBtn.IsEnabled = true;
            ShowInfo(result.Message, InfoBarSeverity.Error);
        }
    }

    private void ShowInfo(string message, InfoBarSeverity severity)
    {
        _infoBar.Severity = severity;
        _infoBar.Message = message;
        _infoBar.IsOpen = true;
    }

    private void SyncDvc()
    {
        var dvc = NvContext.Api?.PrimaryDisplay;
        if (dvc == null || !dvc.DvcAvailable)
        {
            _dvcSlider.IsEnabled = false;
            _dvcReset.IsEnabled = false;
            _dvcStatus.Text = dvc == null
                ? Loc.T("No NVIDIA display output found; Digital Vibrance is unavailable")
                : Loc.T("This display output does not support Digital Vibrance (common on laptops with an iGPU-driven internal display)");
            _dvcStatus.Foreground = Palette.Red;
            return;
        }
        _dvcSlider.IsEnabled = true;
        _dvcReset.IsEnabled = true;

        _dvcMin = dvc.DvcMin;
        _dvcMax = dvc.DvcMax > dvc.DvcMin ? dvc.DvcMax : 100;
        _dvcDefault = Math.Clamp(dvc.DvcDefault, _dvcMin, _dvcMax);

        _loadingDvc = true;
        _dvcSlider.Minimum = _dvcMin;
        _dvcSlider.Maximum = _dvcMax;
        _dvcSlider.Value = Math.Clamp(dvc.DvcCurrent, _dvcMin, _dvcMax);
        _loadingDvc = false;
        _dvcDefaultText.Text = Loc.F("Default {0}%", _dvcDefault);
        _dvcScaleMin.Text = Loc.F("{0} · Soft", _dvcMin);
        _dvcScaleMid.Text = Loc.F("{0} · Natural", (_dvcMin + _dvcMax) / 2);
        _dvcScaleMax.Text = Loc.F("{0} · Vivid", _dvcMax);
        _dvcResetText.Text = Loc.F("Reset to {0}%", _dvcDefault);
        UpdateDvcText((int)Math.Round(_dvcSlider.Value));
        _dvcStatus.Text = Loc.F("Connected to {0}", NvContext.Api?.PrimaryDisplay?.Name ?? "DISPLAY1");
        _dvcStatus.Foreground = Palette.TextTertiary;
    }

    private void UpdateDvcText(int value)
    {
        _dvcValue.Text = $"{value}%";
        double pct = _dvcMax > _dvcMin ? (value - _dvcMin) * 100.0 / (_dvcMax - _dvcMin) : 50;
        _dvcDesc.Text = pct switch
        {
            < 35 => Loc.T("Soft — lower saturation for a calmer image"),
            < 60 => Loc.T("Natural — close to the display's default colors"),
            < 82 => Loc.T("Vivid — higher saturation for a livelier image"),
            _ => Loc.T("Very vivid — strongly boosted saturation for games and media"),
        };
        var color = pct > 82 ? Palette.Purple : pct < 35 ? Palette.Blue : Palette.AccentBright;
        _dvcValue.Foreground = color;
    }

    private void DvcSlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        int value = (int)Math.Round(e.NewValue);
        UpdateDvcText(value);
        if (_loadingDvc) return;

        var api = NvContext.Api;
        if (api == null) return;
        bool ok = api.SetDigitalVibrance(value, out int status);
        if (ok)
        {
            _dvcStatus.Text = Loc.F("Applied: Digital Vibrance {0}%", value);
            _dvcStatus.Foreground = Palette.TextTertiary;
        }
        else
        {
            _dvcStatus.Text = Loc.F("Failed (NVAPI status {0})", status);
            _dvcStatus.Foreground = Palette.Red;
        }
    }
}
