using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace DynamicIsland;

public partial class SettingsWindow : Window
{
    private const string PlaceHelp = "Type it in, then press Enter. Esc cancels.";

    private readonly AppSettings _settings;
    private bool _lookingUp;
    private bool _ready;
    private string? _editingSlot;
    private bool _fillingEditor;

    public SettingsWindow(AppSettings settings)
    {
        InitializeComponent();
        _settings = settings;

        StartupToggle.IsChecked = AutoStart.Enabled;
        if (!AutoStart.Available)
        {
            StartupToggle.IsEnabled = false;
            StartupNote.Text = "Only works from the finished Islet.exe";
        }

        HoverToggle.IsChecked = settings.OpenOnHover;
        BarsToggle.IsChecked = settings.ShowVisualizer;
        ReserveToggle.IsChecked = settings.ReserveBarSpace;
        ReserveCard.Visibility = settings.Style == IslandStyle.Eclipse ? Visibility.Visible : Visibility.Collapsed;

        RadioButton units = settings.Units switch
        {
            TemperatureUnits.Celsius => UnitsCelsius,
            TemperatureUnits.Fahrenheit => UnitsFahrenheit,
            _ => UnitsAuto,
        };
        units.IsChecked = true;

        RadioButton style = settings.Style switch
        {
            IslandStyle.Dashboard => StyleDashboard,
            IslandStyle.Eclipse => StyleEclipse,
            _ => StyleClassic,
        };
        style.IsChecked = true;

        ShowPlace();

        MaxHeight = SystemParameters.WorkArea.Height - 16;
        SizeChanged += (_, _) => KeepOnScreen();
        Picker.ColorChanged += OnPickerChanged;
        Picker.Committed += () => _settings.Save();
        BuildColors();
        _ready = true;

        _settings.Changed += OnSettingsChanged;
        Closed += (_, _) => _settings.Changed -= OnSettingsChanged;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        int dark = 1;
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
    }

    private bool IsEditingPlace => PlaceEditor.Visibility == Visibility.Visible;

    private void OnSettingsChanged()
    {
        if (!IsEditingPlace) ShowPlace();
    }

    private void ShowPlace()
    {
        PlaceText.Text = _settings.Location?.Name ?? "Not set yet";
        PlaceButton.Content = _settings.Location is null ? "Set" : "Change";
        PlaceEditor.Visibility = Visibility.Collapsed;
    }

    private void OnStartupToggle(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;

        bool wanted = StartupToggle.IsChecked == true;
        if (!AutoStart.Set(wanted))
        {
            StartupToggle.IsChecked = AutoStart.Enabled;
            StartupNote.Text = "Windows didn't allow that change";
        }
    }

    private void OnHoverToggle(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;

        _settings.OpenOnHover = HoverToggle.IsChecked == true;
        _settings.Save();
    }

    private void OnBarsToggle(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;

        _settings.ShowVisualizer = BarsToggle.IsChecked == true;
        _settings.Save();
    }

    private void OnReserveToggle(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;

        _settings.ReserveBarSpace = ReserveToggle.IsChecked == true;
        _settings.Save();
    }

    private void OnStyleChecked(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;

        _settings.Style = ReferenceEquals(sender, StyleDashboard) ? IslandStyle.Dashboard
            : ReferenceEquals(sender, StyleEclipse) ? IslandStyle.Eclipse
            : IslandStyle.Classic;
        ReserveCard.Visibility = _settings.Style == IslandStyle.Eclipse ? Visibility.Visible : Visibility.Collapsed;
        BuildColors();
        _settings.Save();
    }

    private void KeepOnScreen()
    {
        Rect area = SystemParameters.WorkArea;
        if (Top + ActualHeight > area.Bottom) Top = Math.Max(area.Top, area.Bottom - ActualHeight);
    }

    private string StyleName => _settings.Style switch
    {
        IslandStyle.Dashboard => "Hypr",
        IslandStyle.Eclipse => "Eclipse",
        _ => "Midnight",
    };

    private void BuildColors()
    {
        IslandStyle style = _settings.Style;
        ColorsTitle.Text = "Colors for " + StyleName;
        CloseColorEditor();

        PresetPanel.Children.Clear();
        PresetPanel.Children.Add(PresetChip("Default", null));
        foreach (ColorPreset preset in Palette.Presets) PresetPanel.Children.Add(PresetChip(preset.Name, preset));

        SlotGrid.Children.Clear();
        foreach (ColorSlot slot in Palette.SlotsFor(style))
        {
            var swatch = new RadioButton
            {
                Style = (Style)FindResource("Swatch"),
                GroupName = "ColorSlot",
                Content = slot.Label,
                Tag = slot,
                Background = new SolidColorBrush(Palette.Get(_settings, style, slot.Key)),
            };
            swatch.Checked += OnSlotChecked;
            SlotGrid.Children.Add(swatch);
        }
    }

    private Button PresetChip(string name, ColorPreset? preset)
    {
        var defaults = new AppSettings();
        Color Shown(string key) => preset is not null && preset.Colors.TryGetValue(key, out string? hex)
            ? Palette.Parse(hex)
            : Palette.Get(defaults, _settings.Style, key);

        var chip = new Button
        {
            Style = (Style)FindResource("Chip"),
            Content = name,
            Background = new SolidColorBrush(Shown(Palette.Accent)),
            BorderBrush = new SolidColorBrush(Shown(Palette.Background)),
        };
        chip.Click += (_, _) =>
        {
            if (preset is null) Palette.Reset(_settings, _settings.Style);
            else Palette.Apply(_settings, _settings.Style, preset);

            ShowColors();
            _settings.Save();
        };
        return chip;
    }

    // Repaints the swatches, and the editor if it is open, from what is saved.
    private void ShowColors()
    {
        foreach (RadioButton swatch in SlotGrid.Children)
        {
            var slot = (ColorSlot)swatch.Tag;
            Color shown = Palette.Get(_settings, _settings.Style, slot.Key);
            if (swatch.Background is not SolidColorBrush fill || fill.Color != shown)
                swatch.Background = new SolidColorBrush(shown);
        }

        if (_editingSlot is null) return;

        Color color = Palette.Get(_settings, _settings.Style, _editingSlot);
        _fillingEditor = true;
        Picker.Color = color;
        if (!Palette.TryParse(HexBox.Text, out Color typed) || typed != color) HexBox.Text = Palette.Hex(color);
        _fillingEditor = false;
    }

    private void OnSlotChecked(object sender, RoutedEventArgs e)
    {
        var slot = (ColorSlot)((RadioButton)sender).Tag;
        _editingSlot = slot.Key;
        EditorNote.Text = slot.Note;
        ColorEditor.Visibility = Visibility.Visible;
        ShowColors();
    }

    private void CloseColorEditor()
    {
        _editingSlot = null;
        ColorEditor.Visibility = Visibility.Collapsed;
        foreach (RadioButton swatch in SlotGrid.Children) swatch.IsChecked = false;
    }

    private void OnColorDone(object sender, RoutedEventArgs e) => CloseColorEditor();

    private void OnPickerChanged(Color color)
    {
        if (_editingSlot is null) return;

        Palette.Set(_settings, _settings.Style, _editingSlot, color);
        ShowColors();
        _settings.PreviewColors();
    }

    private void OnHexChanged(object sender, TextChangedEventArgs e)
    {
        if (_fillingEditor || _editingSlot is null) return;
        if (HexBox.Text.Trim().TrimStart('#').Length != 6 || !Palette.TryParse(HexBox.Text, out Color color)) return;

        Palette.Set(_settings, _settings.Style, _editingSlot, color);
        ShowColors();
        _settings.Save();
    }

    private void OnHexKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter && e.Key != Key.Escape) return;

        e.Handled = true;
        if (_editingSlot is not null) HexBox.Text = Palette.Hex(Palette.Get(_settings, _settings.Style, _editingSlot));
        HexBox.SelectAll();
    }

    private void OnSlotDefault(object sender, RoutedEventArgs e)
    {
        if (_editingSlot is null) return;

        Palette.Clear(_settings, _settings.Style, _editingSlot);
        ShowColors();
        _settings.Save();
    }

    private void OnUnitsChecked(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;

        _settings.Units = ReferenceEquals(sender, UnitsCelsius) ? TemperatureUnits.Celsius
            : ReferenceEquals(sender, UnitsFahrenheit) ? TemperatureUnits.Fahrenheit
            : TemperatureUnits.Auto;
        _settings.Save();
    }

    private void OnPlaceButton(object sender, RoutedEventArgs e)
    {
        if (IsEditingPlace)
        {
            ShowPlace();
            return;
        }

        PlaceBox.Text = "";
        PlaceHint.Text = PlaceHelp;
        PlaceButton.Content = "Cancel";
        PlaceEditor.Visibility = Visibility.Visible;
        PlaceBox.Focus();
    }

    private void OnPlaceBoxTextChanged(object sender, TextChangedEventArgs e) =>
        PlacePlaceholder.Visibility = PlaceBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;

    private async void OnPlaceBoxKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            ShowPlace();
            return;
        }

        if (e.Key != Key.Enter) return;
        e.Handled = true;

        string query = PlaceBox.Text.Trim();
        if (query.Length == 0 || _lookingUp) return;

        _lookingUp = true;
        PlaceHint.Text = "Looking it up…";
        try
        {
            string homeCountry = RegionInfo.CurrentRegion.TwoLetterISORegionName;
            WeatherLocation? place = await WeatherService.FindPlaceAsync(query, homeCountry);
            if (place is null)
            {
                PlaceHint.Text = WeatherService.LooksLikePostalCode(query)
                    ? $"Couldn't find the code “{query}”. Check it, or type your city instead."
                    : $"Couldn't find “{query}”. Try another spelling, or add a region: Paris, Texas";
                return;
            }

            PlaceEditor.Visibility = Visibility.Collapsed;
            _settings.Location = place;
            _settings.Save();
        }
        catch
        {
            PlaceHint.Text = "Couldn't reach the weather service. Press Enter to try again.";
        }
        finally
        {
            _lookingUp = false;
        }
    }

    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
