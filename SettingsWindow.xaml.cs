using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;

namespace DynamicIsland;

public partial class SettingsWindow : Window
{
    private const string PlaceHelp = "Type it in, then press Enter. Esc cancels.";

    private readonly AppSettings _settings;
    private bool _lookingUp;
    private bool _ready;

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

        RadioButton units = settings.Units switch
        {
            TemperatureUnits.Celsius => UnitsCelsius,
            TemperatureUnits.Fahrenheit => UnitsFahrenheit,
            _ => UnitsAuto,
        };
        units.IsChecked = true;

        ShowPlace();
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
