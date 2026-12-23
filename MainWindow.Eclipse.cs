using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace DynamicIsland;

public partial class MainWindow
{
    private const double StandardWidth = 880;
    private const double StandardHeight = 350;

    private readonly Spring _eclipseOpen = new(0, stiffness: 340, damping: 30);
    private readonly DispatcherTimer _eclipseHoverTimer = new() { Interval = TimeSpan.FromMilliseconds(280) };
    private readonly VolumeLevel _volume = new();
    private readonly AppBarSpace _appBar = new();
    private readonly float[] _spectrumTargets = new float[AudioVisualizer.SpectrumCount];
    private readonly float[] _spectrumLevels = new float[AudioVisualizer.SpectrumCount];

    private bool IsEclipse => _settings.Style == IslandStyle.Eclipse;

    private bool HostIsMouseOver => IsEclipse ? Eclipse.IsMouseOver : Island.IsMouseOver;

    private void InitializeEclipse()
    {
        Eclipse.Media = _media;
        Eclipse.Status = _settings.Status;
        Eclipse.StatusChanged += () =>
        {
            _settings.Status = Eclipse.Status;
            _settings.Save();
        };

        Eclipse.SectionRequested += OnEclipseSection;
        Eclipse.HoverChanged += section =>
        {
            _eclipseHoverTimer.Stop();
            if (section is not null && _settings.OpenOnHover) _eclipseHoverTimer.Start();
        };
        Eclipse.BarClicked += () =>
        {
            if (_state == IslandState.Expanded) SetState(IslandState.Collapsed);
        };
        Eclipse.MenuRequested += () => ShowMenu();
        Eclipse.SettingsRequested += ShowSettings;
        Eclipse.HideRequested += ToggleIslandVisible;
        Eclipse.WeatherClicked += () =>
        {
            if (_settings.Location is null) ShowSettings();
            else RefreshWeather(force: true);
        };
        Eclipse.VolumeNudged += steps =>
        {
            _volume.Nudge(steps);
            ShowVolume();
        };
        Eclipse.MuteRequested += () =>
        {
            _volume.ToggleMute();
            ShowVolume();
        };

        Eclipse.MouseEnter += (_, _) => _collapseTimer.Stop();
        Eclipse.MouseLeave += (_, _) =>
        {
            _eclipseHoverTimer.Stop();
            if (_state == IslandState.Expanded) _collapseTimer.Start();
        };
        Eclipse.MouseRightButtonUp += (_, e) =>
        {
            e.Handled = true;
            ShowMenu();
        };

        _eclipseHoverTimer.Tick += (_, _) =>
        {
            _eclipseHoverTimer.Stop();
            if (!_settings.OpenOnHover || Eclipse.Hovered is not { } section) return;

            Eclipse.ShowSection(section);
            if (_state != IslandState.Expanded) SetState(IslandState.Expanded);
        };

        _appBar.FullscreenChanged += _ => CheckFullscreen();
        _appBar.Moved += PlaceWindow;
        IsVisibleChanged += (_, _) => UpdateAppBar();
        Closed += (_, _) =>
        {
            ReleaseBarSpace();
            _volume.Dispose();
        };
        AppDomain.CurrentDomain.ProcessExit += (_, _) => ReleaseBarSpace();
        Application.Current.DispatcherUnhandledException += (_, _) => ReleaseBarSpace();
    }

    private void OnEclipseSection(EclipseSection section)
    {
        bool open = _state == IslandState.Expanded;
        if (open && Eclipse.Current == section && !_settings.OpenOnHover)
        {
            SetState(IslandState.Collapsed);
            return;
        }

        Eclipse.ShowSection(section);
        if (!open) SetState(IslandState.Expanded);
    }

    private double ClosedEclipseHeight => EclipseView.BarStripHeight;

    private void PlaceWindow()
    {
        double scale = Screens.Scale;
        double left = _screen.Bounds.X / scale;
        double top = _screen.Bounds.Y / scale;
        double width = _screen.Bounds.Width / scale;

        if (IsEclipse)
        {
            bool open = _state == IslandState.Expanded || _eclipseOpen.Value > 0.001;

            Width = width;
            Height = open ? EclipseView.OpenHeight : ClosedEclipseHeight;
            Left = left;
            Top = _appBar.Reserved ? _appBar.TopPixels / scale : top;
        }
        else
        {
            IslandPosition where = _settings.Position;
            Island.HorizontalAlignment = where switch
            {
                IslandPosition.Left => HorizontalAlignment.Left,
                IslandPosition.Right => HorizontalAlignment.Right,
                _ => HorizontalAlignment.Center,
            };
            Island.Margin = where switch
            {
                IslandPosition.Left => new Thickness(EdgeGap, 0, 0, 0),
                IslandPosition.Right => new Thickness(0, 0, EdgeGap, 0),
                _ => default,
            };

            Width = StandardWidth;
            Height = StandardHeight;
            Left = where switch
            {
                IslandPosition.Left => left,
                IslandPosition.Right => left + width - StandardWidth,
                _ => left + (width - StandardWidth) / 2,
            };
            Top = top;
        }
    }

    private void UpdateAppBar()
    {
        bool want = IsEclipse && IsVisible && _settings.ReserveBarSpace && _hwnd != IntPtr.Zero;
        if (want)
        {
            double scale = VisualTreeHelper.GetDpi(this).DpiScaleY;
            _appBar.Reserve(_hwnd, (int)Math.Round(EclipseView.BarStripHeight * scale), _screen.Bounds);
            if (_appBar.Reserved) MarkBarSpace(true);
        }
        else if (_hwnd != IntPtr.Zero)
        {
            if (!_appBar.Reserved && File.Exists(BarSpaceMarker)) _appBar.Reserve(_hwnd, 1, _screen.Bounds);
            ReleaseBarSpace();
        }

        PlaceWindow();
        ShowOrHideEclipse();
    }

    private static string BarSpaceMarker => Path.Combine(AppSettings.DataFolder, "bar-space");

    private void ReleaseBarSpace()
    {
        _appBar.Release();
        MarkBarSpace(false);
    }

    private static void MarkBarSpace(bool reserved)
    {
        try
        {
            bool marked = File.Exists(BarSpaceMarker);
            if (reserved && !marked) File.WriteAllText(BarSpaceMarker, "");
            else if (!reserved && marked) File.Delete(BarSpaceMarker);
        }
        catch
        {
        }
    }

    private void ShowOrHideEclipse() =>
        Eclipse.Visibility = IsEclipse ? Visibility.Visible : Visibility.Collapsed;

    private void ApplyEclipse()
    {
        Eclipse.SetOpen(_eclipseOpen.Value);

        bool closed = _eclipseOpen.Target == 0 && _eclipseOpen.Value <= 0.001;
        if (closed && Height != ClosedEclipseHeight) Height = ClosedEclipseHeight;
    }

    private void SyncEclipse()
    {
        _dashDay = DateTime.Today;
        Eclipse.RenderCalendar();
        Eclipse.SetMedia(_media);
        Eclipse.SetClock(DateTime.Now);
        SampleEclipseStats();
        ShowVolume();
        SyncEclipseWeather();
        CheckDashboardWeather();
    }

    private void RefreshEclipse()
    {
        Eclipse.SetClock(DateTime.Now);
        Eclipse.RenderCalendar();
        if (_settings.Location is not null && WeatherIsStale) RefreshWeather();
    }

    private void OnEclipseTick()
    {
        _dashTicks++;
        Eclipse.SetClock(DateTime.Now);
        ShowVolume();

        if (_dashTicks % 2 == 0) SampleEclipseStats();

        if (DateTime.Today != _dashDay)
        {
            _dashDay = DateTime.Today;
            Eclipse.RenderCalendar();
        }

        CheckDashboardWeather();
    }

    private void SampleEclipseStats()
    {
        _stats.Sample(network: true);
        Eclipse.SetSystem(_stats.CpuPercent, _stats.RamPercent, _stats.DownBytesPerSecond, _stats.UpBytesPerSecond);
    }

    private void ShowVolume()
    {
        _volume.Sample();
        Eclipse.SetVolume(_volume.Available, _volume.Percent, _volume.Muted);
    }

    private void SyncEclipseWeather()
    {
        if (_settings.Location is not { } place)
        {
            Eclipse.SetWeatherMessage("No location", "Click to set one in Settings");
        }
        else if (_weather is not { } weather)
        {
            if (_weatherLoading) Eclipse.SetWeatherMessage("…", "Loading the weather");
            else Eclipse.SetWeatherMessage("Offline", "Click to try again");
        }
        else
        {
            DayForecast? today = weather.Days.FirstOrDefault();
            string range = today is null ? "" : $"H {Degrees(today.High)}   L {Degrees(today.Low)}";
            var days = weather.Days.Skip(1).Take(3).Select(day => new EclipseForecast(
                day.Date.ToString("ddd"),
                WeatherService.Icon(day.Code, isDay: true),
                Degrees(day.High),
                Degrees(day.Low)));

            Eclipse.SetWeather(
                place.Name,
                WeatherService.Icon(weather.Code, weather.IsDay),
                Degrees(weather.Temperature),
                WeatherService.Describe(weather.Code),
                range,
                days);
        }
    }

    private bool UpdateSpectrum()
    {
        _visualizer.ReadSpectrum(_spectrumTargets);

        bool moving = false;
        for (int i = 0; i < _spectrumLevels.Length; i++)
        {
            float target = _spectrumTargets[i];
            float level = _spectrumLevels[i];
            level += (target - level) * (target > level ? 0.6f : 0.2f);

            if (level < 0.005f) level = 0;
            else moving = true;
            _spectrumLevels[i] = level;
        }

        Eclipse.SetSpectrum(_spectrumLevels);
        return moving;
    }
}
