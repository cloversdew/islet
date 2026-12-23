using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace DynamicIsland;

public partial class MainWindow
{
    private const double DashboardWidth = 760;
    private static readonly IslandSize DashboardSize = new(DashboardWidth + 20, 282, 10, 24);

    private readonly DispatcherTimer _dashTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly SystemStats _stats = new();
    private readonly ScaleTransform DashScale = new();
    private ScaleTransform[] _dashBarScales = Array.Empty<ScaleTransform>();

    private double _barWidth = 300;
    private int _dashTicks;
    private DateTime _dashDay;
    private DateTime _nextWeatherCheckUtc;
    private IslandStyle _shownStyle;

    private bool IsDashboard => _settings.Style == IslandStyle.Dashboard;

    private void InitializeDashboard()
    {
        _dashBarScales = CreateBarScales(Dash.Bars);
        Dash.RenderTransform = DashScale;

        Dash.Media = _media;
        Dash.Status = _settings.Status;
        Dash.StatusChanged += () =>
        {
            _settings.Status = Dash.Status;
            _settings.Save();
        };
        Dash.WeatherClicked += () =>
        {
            if (_settings.Location is null) ShowSettings();
            else RefreshWeather(force: true);
        };
        Dash.TimerChanged += SyncBarTimer;

        _dashTimer.Tick += (_, _) => OnDashTick();
        IsVisibleChanged += (_, _) => UpdateDashTimer();

        ApplyStyle(animate: false);
    }

    private void ApplyStyle(bool animate)
    {
        bool dash = IsDashboard;
        _shownStyle = _settings.Style;

        bool eclipse = IsEclipse;
        Shape.Use(System.Windows.Shapes.Shape.FillProperty, dash ? "HyprBodyBrush" : "IslandBodyBrush");
        BarView.Visibility = dash ? Visibility.Visible : Visibility.Collapsed;
        Dash.Visibility = dash ? Visibility.Visible : Visibility.Collapsed;
        ExpandedView.Visibility = dash ? Visibility.Collapsed : Visibility.Visible;
        Island.Visibility = eclipse ? Visibility.Collapsed : Visibility.Visible;

        if (!eclipse)
        {
            _eclipseOpen.Target = 0;
            _eclipseOpen.Snap();
            Eclipse.SetOpen(0);
        }
        UpdateAppBar();

        OnMediaChanged();
        UpdateDashTimer();
        if (dash || eclipse) SyncDashboard();

        SetState(_state, animate);
    }

    private void UpdateDashTimer()
    {
        bool run = (IsDashboard || IsEclipse) && IsVisible && !_away;
        if (_dashTimer.IsEnabled == run) return;

        _dashTimer.IsEnabled = run;
        if (run) SyncDashboard();
    }

    private void SyncDashboard()
    {
        if (IsEclipse)
        {
            SyncEclipse();
            return;
        }

        _dashDay = DateTime.Today;
        Dash.RenderCalendar();
        Dash.SetMedia(_media);

        _stats.Sample();
        Dash.SetSystem(_stats.CpuPercent, _stats.RamPercent);
        BarCpu.Text = $"{_stats.CpuPercent,3}%";

        SyncClock();
        SyncBarMusic();
        SyncBarTimer();
        SyncDashboardWeather();
        CheckDashboardWeather();
    }

    private void RefreshDashboard()
    {
        SyncClock();
        if (_settings.Location is not null && WeatherIsStale) RefreshWeather();
    }

    private void OnDashTick()
    {
        if (IsEclipse)
        {
            OnEclipseTick();
            return;
        }

        _dashTicks++;
        SyncClock();

        if (_dashTicks % 2 == 0)
        {
            _stats.Sample();
            Dash.SetSystem(_stats.CpuPercent, _stats.RamPercent);
            BarCpu.Text = $"{_stats.CpuPercent,3}%";
        }

        if (DateTime.Today != _dashDay)
        {
            _dashDay = DateTime.Today;
            Dash.RenderCalendar();
        }

        CheckDashboardWeather();
    }

    private bool WeatherIsStale => _weather is null || DateTime.UtcNow - _weather.FetchedAtUtc >= WeatherMaxAge;

    private void CheckDashboardWeather()
    {
        if (DateTime.UtcNow < _nextWeatherCheckUtc) return;
        _nextWeatherCheckUtc = DateTime.UtcNow + TimeSpan.FromMinutes(1);

        if (_settings.Location is not null && WeatherIsStale) RefreshWeather();
    }

    private void SyncClock()
    {
        DateTime now = DateTime.Now;
        string time = now.ToString("t").ToLower();
        if (BarClock.Text != time)
        {
            BarClock.Text = time;
            UpdateBarWidth();
        }

        Dash.SetClock(now);
    }

    private void SyncBarMusic()
    {
        string text = !_media.HasSession ? "nothing playing"
            : string.IsNullOrWhiteSpace(_media.Title) ? "unknown title"
            : _media.Title.ToLower();
        if (BarMusic.Text == text) return;

        BarMusic.Text = text;
        UpdateBarWidth();
    }

    private void SyncBarTimer()
    {
        string? text = Dash.TimerBarText;
        Visibility wanted = text is null ? Visibility.Collapsed : Visibility.Visible;
        if (BarTimerPart.Visibility == wanted && BarTimer.Text == (text ?? "")) return;

        BarTimer.Text = text ?? "";
        BarTimerPart.Visibility = wanted;
        UpdateBarWidth();
    }

    private void SyncDashboardWeather()
    {
        if (IsEclipse) SyncEclipseWeather();
        if (!IsDashboard) return;

        bool showInBar = false;
        if (_settings.Location is not { } place)
        {
            Dash.SetWeatherMessage("no location", "click to set one");
        }
        else if (_weather is not { } weather)
        {
            if (_weatherLoading) Dash.SetWeatherMessage("…", "loading");
            else Dash.SetWeatherMessage("offline", "click to try again");
        }
        else
        {
            string icon = WeatherService.Icon(weather.Code, weather.IsDay);
            string temperature = Degrees(weather.Temperature);
            DayForecast? today = weather.Days.FirstOrDefault();
            string range = today is null ? "" : $" • h {Degrees(today.High)} l {Degrees(today.Low)}";

            Dash.SetWeather(place.Name, icon, temperature, WeatherService.Describe(weather.Code) + range);
            BarWeatherIcon.Text = icon;
            BarWeather.Text = temperature;
            showInBar = true;
        }

        Visibility wanted = showInBar ? Visibility.Visible : Visibility.Collapsed;
        if (BarWeatherPart.Visibility != wanted) BarWeatherPart.Visibility = wanted;
        UpdateBarWidth();
    }

    private void UpdateBarWidth()
    {
        if (!IsDashboard) return;

        double width = Math.Ceiling(BarView.ActualWidth) + 40;
        if (BarView.ActualWidth < 1 || Math.Abs(width - _barWidth) < 1) return;

        _barWidth = width;
        if (_state == IslandState.Expanded) return;

        _w.Target = SizeFor(_state).W;
        if (IsLoaded)
        {
            StartAnimating();
        }
        else
        {
            _w.Snap();
            Apply();
        }
    }

    private void OnBarSizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateBarWidth();
        PlaceBar();
    }

    private void PlaceBar()
    {
        Canvas.SetLeft(BarView, (Island.Width - BarView.ActualWidth) / 2);
        Canvas.SetTop(BarView, (Island.Height - BarView.ActualHeight) / 2);
    }
}
