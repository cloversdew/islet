using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace DynamicIsland;

public partial class MainWindow
{
    private enum IslandTab { Media, Calendar, Weather }

    private static readonly TimeSpan WeatherMaxAge = TimeSpan.FromMinutes(15);
    private static readonly Brush DayBrush = FrozenBrush("#E6FFFFFF");
    private static readonly Brush OtherMonthBrush = FrozenBrush("#40FFFFFF");

    private readonly AppSettings _settings = AppSettings.Load();
    private readonly Border[] _dayCells = new Border[42];
    private IslandTab _tab = IslandTab.Media;

    private DateTime _calendarMonth = FirstOfMonth(DateTime.Today);

    private WeatherReport? _weather;
    private bool _weatherLoading;
    private bool _lookingUpCity;
    private IntPtr _previousForeground;

    private void InitializeTabs()
    {
        BuildTabBar();
        BuildPages();
        BuildCalendarCells();

        AimTabVisuals(_tab);
        foreach (Spring spring in TabSprings) spring.Snap();
        ApplyTabs();
        ApplyPages();

        Deactivated += (_, _) => Keyboard.ClearFocus();
    }

    private sealed class TabVisual
    {
        public TabVisual(IslandTab tab, Grid root, TextBlock icon, TextBlock label, double collapsedWidth, double fullWidth)
        {
            Tab = tab;
            Root = root;
            Icon = icon;
            Label = label;
            CollapsedWidth = collapsedWidth;
            FullWidth = fullWidth;
            Width = new Spring(collapsedWidth, TabStiffness, TabDamping);
        }

        public IslandTab Tab { get; }
        public Grid Root { get; }
        public TextBlock Icon { get; }
        public TextBlock Label { get; }
        public double CollapsedWidth { get; }
        public double FullWidth { get; }
        public Spring Width { get; }
        public bool Hovered { get; set; }
    }

    private const double TabStiffness = 320;
    private const double TabDamping = 28;
    private const double TabPadding = 11;

    private readonly List<TabVisual> _tabs = new();
    private readonly Spring _highlightX = new(0, TabStiffness, TabDamping);
    private readonly Spring _highlightWidth = new(0, TabStiffness, TabDamping);

    private void BuildTabBar()
    {
        AddTab(IslandTab.Media, "", "Playing");
        AddTab(IslandTab.Calendar, "", "Calendar");
        AddTab(IslandTab.Weather, "", "Weather");
    }

    private void AddTab(IslandTab tab, string glyph, string name)
    {
        var icon = new TextBlock
        {
            Text = glyph,
            FontFamily = new FontFamily("Segoe MDL2 Assets"),
            FontSize = 12,
            Foreground = Brushes.White,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var label = new TextBlock
        {
            Text = name,
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = Brushes.White,
            Margin = new Thickness(7, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(TabPadding, 0, TabPadding, 0),
            Children = { icon, label },
        };

        var press = new ScaleTransform(1, 1);
        var root = new Grid
        {
            Height = 24,
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            ClipToBounds = true,
            RenderTransform = press,
            RenderTransformOrigin = new Point(0.5, 0.5),
            Children = { content },
        };
        TabStrip.Children.Add(root);

        content.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double fullWidth = Math.Ceiling(content.DesiredSize.Width);
        double collapsedWidth = Math.Ceiling(icon.DesiredSize.Width + TabPadding * 2);

        var visual = new TabVisual(tab, root, icon, label, collapsedWidth, fullWidth);
        _tabs.Add(visual);

        root.MouseEnter += (_, _) => { visual.Hovered = true; ApplyTabs(); };
        root.MouseLeave += (_, _) => { visual.Hovered = false; AnimatePress(press, 1); ApplyTabs(); };
        root.MouseLeftButtonDown += (_, e) => { e.Handled = true; AnimatePress(press, 0.9); };
        root.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            AnimatePress(press, 1);
            ShowTab(tab);
        };
    }

    private static void AnimatePress(ScaleTransform scale, double to)
    {
        var animation = new DoubleAnimation(to, TimeSpan.FromMilliseconds(120))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut },
        };
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
    }

    private void OnTabBarClick(object sender, MouseButtonEventArgs e) => e.Handled = true;

    private void AimTabVisuals(IslandTab tab)
    {
        double highlightX = 0;
        foreach (TabVisual visual in _tabs)
        {
            bool selected = visual.Tab == tab;
            visual.Width.Target = selected ? visual.FullWidth : visual.CollapsedWidth;

            if (selected) _highlightWidth.Target = visual.FullWidth;
            else if (visual.Tab < tab) highlightX += visual.CollapsedWidth;
        }

        _highlightX.Target = highlightX;
        _page.Target = (int)tab;
    }

    private void ApplyTabs()
    {
        foreach (TabVisual visual in _tabs)
        {
            double width = Math.Max(visual.Width.Value, 0);
            visual.Root.Width = width;

            double open = Math.Clamp((width - visual.CollapsedWidth) / (visual.FullWidth - visual.CollapsedWidth), 0, 1);
            visual.Label.Opacity = open;
            visual.Icon.Opacity = Math.Min(1, 0.5 + 0.5 * open + (visual.Hovered ? 0.3 : 0));
        }

        Canvas.SetLeft(TabHighlight, _highlightX.Value);
        TabHighlight.Width = Math.Max(_highlightWidth.Value, 0);
    }

    private const double PageDistance = 300;

    private readonly Spring _page = new(0, stiffness: 260, damping: 26);
    private FrameworkElement[] _pages = Array.Empty<FrameworkElement>();
    private TranslateTransform[] _pageShifts = Array.Empty<TranslateTransform>();
    private ScaleTransform[] _pageScales = Array.Empty<ScaleTransform>();
    private int _wheelDelta;

    private IEnumerable<Spring> TabSprings =>
        _tabs.Select(visual => visual.Width).Concat(new[] { _highlightX, _highlightWidth, _page });

    private void BuildPages()
    {
        _pages = new FrameworkElement[] { MediaView, CalendarView, WeatherView };
        _pageShifts = new TranslateTransform[_pages.Length];
        _pageScales = new ScaleTransform[_pages.Length];

        for (int i = 0; i < _pages.Length; i++)
        {
            _pageScales[i] = new ScaleTransform();
            _pageShifts[i] = new TranslateTransform();
            _pages[i].RenderTransformOrigin = new Point(0.5, 0.5);
            _pages[i].RenderTransform = new TransformGroup { Children = { _pageScales[i], _pageShifts[i] } };
        }
    }

    private void ApplyPages()
    {
        double position = _page.Value;

        for (int i = 0; i < _pages.Length; i++)
        {
            FrameworkElement page = _pages[i];
            double offset = i - position;
            double distance = Math.Abs(offset);

            if (distance >= 0.98)
            {
                if (page.Visibility != Visibility.Collapsed) page.Visibility = Visibility.Collapsed;
                continue;
            }

            if (page.Visibility != Visibility.Visible) page.Visibility = Visibility.Visible;
            page.Opacity = Math.Clamp(1 - distance * 1.6, 0, 1);
            page.IsHitTestVisible = i == (int)_tab && distance < 0.25;

            _pageShifts[i].X = offset * PageDistance;
            _pageScales[i].ScaleX = _pageScales[i].ScaleY = 1 - 0.06 * distance;
        }
    }

    private void ShowTab(IslandTab tab, bool animate = true)
    {
        EndCityEdit();
        _tab = tab;

        if (tab == IslandTab.Calendar) _calendarMonth = FirstOfMonth(DateTime.Today);

        AimTabVisuals(tab);

        if (_state == IslandState.Expanded)
        {
            SetState(IslandState.Expanded, animate);
        }
        else if (animate)
        {
            StartAnimating();
        }
        else
        {
            foreach (Spring spring in TabSprings) spring.Snap();
            ApplyTabs();
            ApplyPages();
        }

        UpdateProgressTimer();
    }

    private void OnIslandWheel(object sender, MouseWheelEventArgs e)
    {
        if (_state != IslandState.Expanded) return;
        e.Handled = true;

        _wheelDelta += e.Delta;
        if (Math.Abs(_wheelDelta) < Mouse.MouseWheelDeltaForOneLine) return;
        int step = _wheelDelta < 0 ? 1 : -1;
        _wheelDelta = 0;

        int target = (int)_tab + step;
        if (target >= 0 && target < _pages.Length)
        {
            ShowTab((IslandTab)target);
        }
        else
        {
            _page.Velocity += step * 3;
            StartAnimating();
        }
    }

    private void RefreshCurrentTab()
    {
        if (_tab == IslandTab.Calendar) RenderCalendar();
        else if (_tab == IslandTab.Weather) RefreshWeather();
    }

    private static DateTime FirstOfMonth(DateTime date) => new(date.Year, date.Month, 1);

    private static int FirstDayOfWeek => (int)CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;

    private void BuildCalendarCells()
    {
        string[] names = CultureInfo.CurrentCulture.DateTimeFormat.ShortestDayNames;
        for (int i = 0; i < 7; i++)
        {
            CalendarGrid.Children.Add(new TextBlock
            {
                Text = names[(FirstDayOfWeek + i) % 7],
                FontSize = 10,
                Foreground = (Brush)FindResource("DimTextBrush"),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            });
        }

        for (int i = 0; i < _dayCells.Length; i++)
        {
            _dayCells[i] = new Border
            {
                Width = 22,
                Height = 15,
                CornerRadius = new CornerRadius(7.5),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    FontSize = 11,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            };
            CalendarGrid.Children.Add(_dayCells[i]);
        }
    }

    private void RenderCalendar()
    {
        DateTime today = DateTime.Today;
        TodayWeekday.Text = today.ToString("dddd").ToUpper();
        TodayNumber.Text = today.Day.ToString();
        TodayMonth.Text = today.ToString("MMMM");
        CalendarTitle.Text = _calendarMonth.ToString("MMMM yyyy");

        int lead = ((int)_calendarMonth.DayOfWeek - FirstDayOfWeek + 7) % 7;
        DateTime start = _calendarMonth.AddDays(-lead);

        for (int i = 0; i < _dayCells.Length; i++)
        {
            DateTime day = start.AddDays(i);
            bool isToday = day == today;
            bool inMonth = day.Month == _calendarMonth.Month;

            var text = (TextBlock)_dayCells[i].Child;
            text.Text = day.Day.ToString();
            text.FontWeight = isToday ? FontWeights.SemiBold : FontWeights.Normal;
            text.Foreground = isToday ? Brushes.White : inMonth ? DayBrush : OtherMonthBrush;
            _dayCells[i].Background = isToday ? (Brush)FindResource("AccentBrush") : Brushes.Transparent;
        }
    }

    private void OnPreviousMonth(object sender, RoutedEventArgs e)
    {
        _calendarMonth = _calendarMonth.AddMonths(-1);
        RenderCalendar();
    }

    private void OnNextMonth(object sender, RoutedEventArgs e)
    {
        _calendarMonth = _calendarMonth.AddMonths(1);
        RenderCalendar();
    }

    private void OnTodayClick(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        _calendarMonth = FirstOfMonth(DateTime.Today);
        RenderCalendar();
    }

    private bool UseFahrenheit => _settings.Units switch
    {
        TemperatureUnits.Celsius => false,
        TemperatureUnits.Fahrenheit => true,
        _ => !RegionInfo.CurrentRegion.IsMetric,
    };

    private async void RefreshWeather(bool force = false)
    {
        if (_settings.Location is not { } place)
        {
            ShowWeatherPanel(WeatherSetupPanel);
            return;
        }

        bool fresh = _weather is not null && DateTime.UtcNow - _weather.FetchedAtUtc < WeatherMaxAge;
        if (fresh && !force)
        {
            RenderWeather();
            return;
        }

        if (_weatherLoading) return;
        _weatherLoading = true;

        if (_weather is null) ShowWeatherStatus("Loading weather…");
        else RenderWeather();

        bool fahrenheit = UseFahrenheit;
        bool outdated = false;
        try
        {
            WeatherReport report = await WeatherService.GetReportAsync(place, fahrenheit);
            outdated = !ReferenceEquals(place, _settings.Location) || fahrenheit != UseFahrenheit;
            if (!outdated)
            {
                _weather = report;
                _weatherPlace = place;
                _weatherFahrenheit = fahrenheit;
                RenderWeather();
            }
        }
        catch
        {
            if (_weather is null) ShowWeatherStatus("Couldn't load the weather.\nClick to try again.");
        }
        finally
        {
            _weatherLoading = false;
        }

        if (outdated) RefreshWeather(force: true);
    }

    private void RenderWeather()
    {
        if (_weather is not { } weather || _settings.Location is not { } place) return;
        if (IsEditingCity) return;

        WeatherIcon.Text = WeatherService.Icon(weather.Code, weather.IsDay);
        WeatherTemp.Text = Degrees(weather.Temperature);
        WeatherSummary.Text = WeatherService.Describe(weather.Code);
        WeatherPlace.Text = place.Name;

        DayForecast? today = weather.Days.FirstOrDefault();
        WeatherRange.Text = today is null ? "" : $"H {Degrees(today.High)}   L {Degrees(today.Low)}";

        ForecastPanel.Children.Clear();
        foreach (DayForecast day in weather.Days.Skip(1).Take(4))
            ForecastPanel.Children.Add(BuildForecastColumn(day));

        ShowWeatherPanel(WeatherReportPanel);
    }

    private UIElement BuildForecastColumn(DayForecast day)
    {
        var dim = (Brush)FindResource("DimTextBrush");
        var column = new StackPanel { Width = 42 };

        column.Children.Add(new TextBlock
        {
            Text = day.Date.ToString("ddd"),
            FontSize = 11,
            Foreground = dim,
            HorizontalAlignment = HorizontalAlignment.Center,
        });
        column.Children.Add(new TextBlock
        {
            Text = WeatherService.Icon(day.Code, isDay: true),
            FontFamily = new FontFamily("Segoe UI Emoji"),
            FontSize = 17,
            Foreground = Brushes.White,
            Margin = new Thickness(0, 5, 0, 5),
            HorizontalAlignment = HorizontalAlignment.Center,
        });
        column.Children.Add(new TextBlock
        {
            Text = Degrees(day.High),
            FontSize = 12,
            Foreground = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Center,
        });
        column.Children.Add(new TextBlock
        {
            Text = Degrees(day.Low),
            FontSize = 11,
            Foreground = dim,
            HorizontalAlignment = HorizontalAlignment.Center,
        });

        return column;
    }

    private static string Degrees(double value) => (int)Math.Round(value) + "°";

    private void ShowWeatherStatus(string message)
    {
        WeatherStatus.Text = message;
        ShowWeatherPanel(WeatherStatus);
    }

    private void ShowWeatherPanel(FrameworkElement panel)
    {
        foreach (FrameworkElement candidate in new FrameworkElement[] { WeatherReportPanel, WeatherSetupPanel, WeatherStatus })
            candidate.Visibility = ReferenceEquals(candidate, panel) ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnWeatherStatusClick(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        RefreshWeather(force: true);
    }

    private bool IsEditingCity => CityBox.IsKeyboardFocusWithin;

    private void OnWeatherPlaceClick(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;

        CityBox.Text = "";
        WeatherSetupHint.Text = "Type a ZIP code or city, then press Enter. Esc cancels.";
        ShowWeatherPanel(WeatherSetupPanel);

        ActivateForTyping();
        CityBox.Focus();
    }

    private void OnSetupPanelClick(object sender, MouseButtonEventArgs e) => e.Handled = true;

    private void OnCityBoxMouseDown(object sender, MouseButtonEventArgs e) => ActivateForTyping();

    private void OnCityBoxTextChanged(object sender, TextChangedEventArgs e) =>
        CityPlaceholder.Visibility = CityBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;

    private async void OnCityBoxKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            EndCityEdit();
            return;
        }

        if (e.Key != Key.Enter) return;
        e.Handled = true;

        string query = CityBox.Text.Trim();
        if (query.Length == 0 || _lookingUpCity) return;

        _lookingUpCity = true;
        WeatherSetupHint.Text = "Looking it up…";
        try
        {
            string homeCountry = RegionInfo.CurrentRegion.TwoLetterISORegionName;
            WeatherLocation? place = await WeatherService.FindPlaceAsync(query, homeCountry);
            if (place is null)
            {
                WeatherSetupHint.Text = WeatherService.LooksLikePostalCode(query)
                    ? $"Couldn't find the code “{query}”. Check it, or type your city instead."
                    : $"Couldn't find “{query}”. Try another spelling, or add a region: Paris, Texas";
                return;
            }

            _settings.Location = place;
            _settings.Save();
            _weather = null;
        }
        catch
        {
            WeatherSetupHint.Text = "Couldn't reach the weather service. Press Enter to try again.";
            return;
        }
        finally
        {
            _lookingUpCity = false;
        }

        EndCityEdit();
        RefreshWeather(force: true);
    }

    private void OnCityBoxLostFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (_previousForeground != IntPtr.Zero && GetForegroundWindow() == _hwnd)
            SetForegroundWindow(_previousForeground);
        _previousForeground = IntPtr.Zero;
        SetNoActivate(true);

        if (_state == IslandState.Expanded && !Island.IsMouseOver)
            _collapseTimer.Start();

        Dispatcher.InvokeAsync(() =>
        {
            if (!_lookingUpCity && !IsEditingCity && _settings.Location is not null && _tab == IslandTab.Weather)
                RefreshWeather();
        }, System.Windows.Threading.DispatcherPriority.Input);
    }

    private void ActivateForTyping()
    {
        IntPtr foreground = GetForegroundWindow();
        if (foreground == _hwnd) return;

        _previousForeground = foreground;
        SetNoActivate(false);
        SetForegroundWindow(_hwnd);
        Activate();
    }

    private void EndCityEdit()
    {
        if (IsEditingCity) Keyboard.ClearFocus();
    }

    private static Brush FrozenBrush(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }
}
