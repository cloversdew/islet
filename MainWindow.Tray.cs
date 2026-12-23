using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace DynamicIsland;

public partial class MainWindow
{
    private TrayIcon? _tray;
    private ContextMenu? _menu;
    private MenuItem? _hideItem;
    private SettingsWindow? _settingsWindow;

    private WeatherLocation? _weatherPlace;
    private bool _weatherFahrenheit;

    private void InitializeTray()
    {
        _tray = new TrayIcon("Islet");
        _tray.Clicked += ShowSettings;
        _tray.MenuRequested += () => ShowMenu();
        _tray.SettingsRequested += ShowSettings;
        Closed += (_, _) => _tray.Dispose();

        _settings.Changed += OnSettingsChanged;
        IsVisibleChanged += (_, _) => UpdateVisualizer();
    }

    private ContextMenu BuildMenu()
    {
        _hideItem = MenuEntry("", "Hide the island", ToggleIslandVisible);

        var menu = new ContextMenu
        {
            Items =
            {
                MenuEntry("", "Settings", ShowSettings),
                _hideItem,
                new Separator(),
                MenuEntry("", "Quit Islet", () => Application.Current.Shutdown()),
            },
        };
        menu.Closed += (_, _) => _tray?.MenuClosed();
        return menu;
    }

    private static MenuItem MenuEntry(string glyph, string text, System.Action action)
    {
        var item = new MenuItem
        {
            Header = text,
            Icon = new TextBlock
            {
                Text = glyph,
                FontFamily = new FontFamily("Segoe MDL2 Assets"),
                FontSize = 13,
                Foreground = Brushes.White,
                Opacity = 0.8,
            },
        };
        item.Click += (_, _) => action();
        return item;
    }

    private void ShowMenu(Point? at = null)
    {
        if (_tray is null) return;
        _menu ??= BuildMenu();

        _hideItem!.Header = IsVisible ? "Hide the island" : "Show the island";
        ((TextBlock)_hideItem.Icon).Text = IsVisible ? "" : "";

        _menu.Placement = at is null ? PlacementMode.MousePoint : PlacementMode.AbsolutePoint;
        _menu.HorizontalOffset = at?.X ?? 0;
        _menu.VerticalOffset = at?.Y ?? 0;
        _tray.Open(_menu);
    }

    private void OnIslandRightClick(object sender, MouseButtonEventArgs e)
    {
        if (CityBox.IsMouseOver) return;
        e.Handled = true;
        ShowMenu();
    }

    private void ShowSettings()
    {
        if (_settingsWindow is null)
        {
            _settingsWindow = new SettingsWindow(_settings);
            _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        }

        if (_settingsWindow.WindowState == WindowState.Minimized)
            _settingsWindow.WindowState = WindowState.Normal;
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    private void ToggleIslandVisible()
    {
        if (IsVisible)
        {
            SetState(IslandState.Collapsed, animate: false);
            Hide();
        }
        else
        {
            Show();
        }
    }

    private void OnSettingsChanged()
    {
        _screen = Screens.Find(_settings.Screen);
        if (_shownStyle != _settings.Style) ApplyStyle(animate: true);
        else UpdateAppBar();
        ApplyColors();
        UpdateVisualizer();
        OnPresenceSettingsChanged();

        Dash.Status = _settings.Status;
        Eclipse.Status = _settings.Status;

        bool weatherOutdated = _weather is not null
            && (!ReferenceEquals(_weatherPlace, _settings.Location) || _weatherFahrenheit != UseFahrenheit);
        if (weatherOutdated) _weather = null;

        if (IsDashboard || IsEclipse)
        {
            SyncDashboardWeather();
            if (_settings.Location is not null && WeatherIsStale) RefreshWeather();
        }
        else if (_state == IslandState.Expanded && _tab == IslandTab.Weather && !IsEditingCity)
        {
            RefreshWeather(force: weatherOutdated);
        }
    }

    private void UpdateVisualizer()
    {
        bool show = _settings.ShowVisualizer;
        Visibility bars = _media.HasSession && show ? Visibility.Visible : Visibility.Hidden;
        CompactBars.Visibility = bars;
        ExpandedBars.Visibility = bars;
        Dash.Bars.Visibility = bars;
        Eclipse.SetBarsVisible(show);

        bool run = _media.IsPlaying && show && IsVisible && !_away;
        if (_barsPlaying == run) return;
        _barsPlaying = run;

        if (run) _visualizer.Start();
        else _visualizer.Stop();

        _barTimer.Start();
    }
}
