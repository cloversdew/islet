using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DynamicIsland;

public partial class DashboardView : UserControl
{
    private static readonly Brush AwayBrush = Frozen("#FFF2C879");
    private static readonly Brush BusyBrush = Frozen("#FFF0686B");

    private readonly Border[] _dayCells = new Border[42];

    private UserStatus _status;

    public MediaService? Media { get; set; }

    public Panel Bars => BarsPanel;

    public event Action? StatusChanged;
    public event Action? WeatherClicked;
    public event Action? TimerChanged;

    public DashboardView()
    {
        InitializeComponent();

        BuildCalendar();
        LoadProfile();
        Status = UserStatus.Online;

        FocusTimer.Shared.Changed += ShowTimer;
        ShowTimer();
    }

    public UserStatus Status
    {
        get => _status;
        set
        {
            _status = value;
            StatusText.Text = value switch
            {
                UserStatus.Away => "away",
                UserStatus.DoNotDisturb => "do not disturb",
                _ => "online",
            };

            if (value == UserStatus.Away) StatusDot.Fill = AwayBrush;
            else if (value == UserStatus.DoNotDisturb) StatusDot.Fill = BusyBrush;
            else StatusDot.Use(System.Windows.Shapes.Shape.FillProperty, "MintBrush");
        }
    }

    public string? TimerBarText => FocusTimer.Shared.BarText;

    private void LoadProfile()
    {
        UserNameText.Text = UserProfile.Name.ToLower();
        MachineText.Text = "on " + UserProfile.Machine.ToLower();
        AvatarInitial.Text = UserProfile.Initial.ToLower();

        if (UserProfile.Picture is { } picture)
        {
            AvatarImage.Fill = new ImageBrush(picture) { Stretch = Stretch.UniformToFill };
            AvatarImage.Visibility = Visibility.Visible;
        }
    }

    public void ApplyTheme(DashTheme theme)
    {
        Paint.Set(Resources, "TileBrush", theme.Tile);
        Paint.Set(Resources, "TileEdgeBrush", theme.TileEdge);
        Paint.Set(Resources, "WellBrush", theme.Well);
        Paint.Set(Resources, "DimBrush", theme.Dim);
        Paint.Set(Resources, "MintBrush", theme.Accent);
        Paint.Set(Resources, "BarsBrush", theme.Bars);
        Paint.Set(Resources, "TextBrush", theme.Text);
        Paint.Set(Resources, "FadedBrush", theme.Faded);
        Paint.Set(Resources, "InkBrush", theme.Ink);
        Paint.Set(Resources, "PlayGlyphBrush", theme.Dim);
    }

    public void SetProgress(double fraction, string text, bool visible)
    {
        ProgressRow.Visibility = visible ? Visibility.Visible : Visibility.Hidden;
        ProgressText.Text = visible ? text : "";
        ProgressDone.Width = new GridLength(fraction, GridUnitType.Star);
        ProgressLeft.Width = new GridLength(1 - fraction, GridUnitType.Star);
    }

    private void OnStatusClick(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        Status = (UserStatus)(((int)_status + 1) % 3);
        StatusChanged?.Invoke();
    }

    public void SetClock(DateTime now)
    {
        bool twelveHour = CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern.Contains('t');
        string date = now.ToString("dddd, MMMM d").ToLower();

        TimeText.Text = now.ToString(twelveHour ? "h:mm" : "HH:mm");
        DateText.Text = twelveHour ? now.ToString("tt").ToLower() + " • " + date : date;

        TimeSpan up = TimeSpan.FromMilliseconds(Environment.TickCount64);
        UptimeText.Text = up.TotalDays >= 1 ? $"up {(int)up.TotalDays}d {up.Hours}h"
            : up.TotalHours >= 1 ? $"up {up.Hours}h {up.Minutes}m"
            : $"up {up.Minutes}m";
    }

    private static int FirstDayOfWeek => (int)CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;

    private void BuildCalendar()
    {
        var mono = (FontFamily)FindResource("Mono");
        string[] names = CultureInfo.CurrentCulture.DateTimeFormat.ShortestDayNames;

        for (int i = 0; i < 7; i++)
        {
            CalendarGrid.Children.Add(new TextBlock
            {
                Text = names[(FirstDayOfWeek + i) % 7][..1].ToLower(),
                FontFamily = mono,
                FontSize = 11,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            });
            ((TextBlock)CalendarGrid.Children[i]).SetResourceReference(TextBlock.ForegroundProperty, "DimBrush");
        }

        for (int i = 0; i < _dayCells.Length; i++)
        {
            _dayCells[i] = new Border
            {
                Width = 24,
                Height = 17,
                CornerRadius = new CornerRadius(8.5),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    FontFamily = mono,
                    FontSize = 11,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            };
            CalendarGrid.Children.Add(_dayCells[i]);
        }
    }

    public void RenderCalendar()
    {
        DateTime today = DateTime.Today;
        var month = new DateTime(today.Year, today.Month, 1);
        MonthText.Text = month.ToString("MMMM yyyy").ToLower();

        int lead = ((int)month.DayOfWeek - FirstDayOfWeek + 7) % 7;
        DateTime start = month.AddDays(-lead);

        for (int i = 0; i < _dayCells.Length; i++)
        {
            DateTime day = start.AddDays(i);
            bool isToday = day == today;
            bool inMonth = day.Month == month.Month;

            var text = (TextBlock)_dayCells[i].Child;
            text.Text = inMonth ? day.Day.ToString() : "";
            text.FontWeight = isToday ? FontWeights.SemiBold : FontWeights.Normal;
            text.Use(TextBlock.ForegroundProperty, isToday ? "InkBrush" : inMonth ? "TextBrush" : "FadedBrush");
            if (isToday) _dayCells[i].Use(Border.BackgroundProperty, "MintBrush");
            else _dayCells[i].Background = Brushes.Transparent;
        }
    }

    public void SetMedia(MediaService media)
    {
        bool has = media.HasSession;

        TitleText.Text = !has ? "nothing playing"
            : string.IsNullOrWhiteSpace(media.Title) ? "unknown title"
            : media.Title.ToLower();
        ArtistText.Text = has ? (media.Artist ?? "").ToLower() : "play something and it shows up here";
        ArtistText.Visibility = ArtistText.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

        if (media.Art is null) ArtBox.SetResourceReference(Border.BackgroundProperty, "WellBrush");
        else ArtBox.Background = new ImageBrush(media.Art) { Stretch = Stretch.UniformToFill };

        PlayButton.Content = FindResource(media.IsPlaying ? "PauseGlyph" : "PlayGlyph");
        PlayButton.IsEnabled = media.CanTogglePlayPause;
        PrevButton.IsEnabled = media.CanPrevious;
        NextButton.IsEnabled = media.CanNext;
    }

    private void OnPlayPause(object sender, RoutedEventArgs e) => Media?.TogglePlayPause();

    private void OnPrevious(object sender, RoutedEventArgs e) => Media?.Previous();

    private void OnNext(object sender, RoutedEventArgs e) => Media?.Next();

    public void SetWeather(string place, string icon, string temperature, string line)
    {
        WeatherLabel.Text = "weather • " + place.ToLower();
        WeatherIcon.Text = icon;
        WeatherIcon.Visibility = Visibility.Visible;
        WeatherTemp.Text = temperature;
        WeatherLine.Text = line.ToLower();
    }

    public void SetWeatherMessage(string headline, string line)
    {
        WeatherLabel.Text = "weather";
        WeatherIcon.Visibility = Visibility.Collapsed;
        WeatherTemp.Text = headline;
        WeatherLine.Text = line;
    }

    private void OnWeatherClick(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        WeatherClicked?.Invoke();
    }

    public void SetSystem(int cpuPercent, int ramPercent)
    {
        CpuText.Text = $"cpu {cpuPercent,3}%";
        RamText.Text = $"ram {ramPercent,3}%";
        SetMeter(CpuUsed, CpuFree, cpuPercent);
        SetMeter(RamUsed, RamFree, ramPercent);
    }

    private static void SetMeter(ColumnDefinition used, ColumnDefinition free, int percent)
    {
        double fraction = Math.Clamp(percent / 100.0, 0, 1);
        used.Width = new GridLength(fraction, GridUnitType.Star);
        free.Width = new GridLength(1 - fraction, GridUnitType.Star);
    }

    private void OnTimerStart(object sender, RoutedEventArgs e) => FocusTimer.Shared.Toggle();

    private void OnTimerReset(object sender, RoutedEventArgs e) => FocusTimer.Shared.Reset();

    private void OnTimerLess(object sender, RoutedEventArgs e) => FocusTimer.Shared.ChangeLength(-5);

    private void OnTimerMore(object sender, RoutedEventArgs e) => FocusTimer.Shared.ChangeLength(5);

    private void ShowTimer()
    {
        FocusTimer timer = FocusTimer.Shared;

        TimerStartButton.Content = FindResource(timer.Running ? "PauseGlyph" : "PlayGlyph");
        TimerLessButton.IsEnabled = timer.Idle;
        TimerMoreButton.IsEnabled = timer.Idle;
        TimerLabel.Text = timer.Done ? "time's up" : "focus timer";
        TimerText.Use(TextBlock.ForegroundProperty, timer.Done ? "MintBrush" : "TextBrush");

        if (TimerText.Text != timer.Text) TimerText.Text = timer.Text;
        TimerChanged?.Invoke();
    }

    private static Brush Frozen(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }
}
