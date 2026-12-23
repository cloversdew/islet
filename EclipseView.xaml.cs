using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace DynamicIsland;

public enum EclipseSection { Player, Calendar, Weather, System, Timer }

public sealed record EclipseForecast(string Day, string Icon, string High, string Low);

public partial class EclipseView : UserControl
{
    public const double BarStripHeight = 38;
    public const double OpenHeight = 290;

    private const double RestingBar = 0.1;

    private static readonly string PlayGlyph = ((char)0xE768).ToString();
    private static readonly string PauseGlyph = ((char)0xE769).ToString();
    private static readonly string VolumeOnGlyph = ((char)0xE767).ToString();
    private static readonly string VolumeOffGlyph = ((char)0xE74F).ToString();

    private static readonly Brush AwayBrush = Frozen("#FFF2C879");
    private static readonly Brush BusyBrush = Frozen("#FFF0686B");


    private readonly ScaleTransform[] _pillBars;
    private readonly ScaleTransform[] _cardBars;
    private readonly Border[] _dayCells = new Border[42];
    private readonly FrameworkElement[] _pages;

    private EclipseSection _current;
    private EclipseSection? _hovered;
    private bool _isOpen;
    private UserStatus _status;
    private ImageSource? _shownArt;
    private bool _artShown;

    public EclipseView()
    {
        InitializeComponent();

        _pages = new FrameworkElement[] { PlayerPage, CalendarPage, WeatherPage, SystemPage, TimerPage };
        _pillBars = BuildBars(PillBars, AudioVisualizer.SpectrumCount, width: 2, gap: 0.75, "EcPillBars");
        _cardBars = BuildBars(CardBars, AudioVisualizer.SpectrumCount, width: double.NaN, gap: 3, "EcCardBars");

        BuildCalendar();
        LoadProfile();
        Status = UserStatus.Online;

        FocusTimer.Shared.Changed += ShowTimer;
        ShowTimer();
        SetOpen(0);
    }

    public void ApplyPalette(AppSettings settings)
    {
        const IslandStyle style = IslandStyle.Eclipse;
        Color Chosen(string key) => Palette.Get(settings, style, key);

        Paint.Set(Resources, "EcBody", Palette.Body(settings, Chosen(Palette.Background)));
        Paint.Set(Resources, "EcPill", Palette.Body(settings, Chosen(Palette.Surface)));
        Paint.Set(Resources, "EcPillHover", Palette.Body(settings,
            Palette.Blend(settings, style, "#36355F", Palette.Surface, Palette.Text, 0.12)));
        Paint.Set(Resources, "EcEdge", Chosen(Palette.Edge));
        Paint.Set(Resources, "EcText", Chosen(Palette.Text));
        Paint.Set(Resources, "EcDim", Chosen(Palette.Soft));
        Paint.Set(Resources, "EcFaded", Palette.Blend(settings, style, "#5D5B86", Palette.Background, Palette.Soft, 0.5));
        Paint.Set(Resources, "EcAccent", Chosen(Palette.Accent));
        Paint.Set(Resources, "EcPlay", Chosen(Palette.Playing));
        Paint.Set(Resources, "EcInk", Palette.Ink(settings, style, "#151428"));

        Paint.Set(Resources, "EcCardBars", Chosen(Palette.Bars));
        Paint.Set(Resources, "EcPillBars", Chosen(Palette.IsSet(settings, style, Palette.Bars) ? Palette.Bars : Palette.Playing));
    }

    public MediaService? Media { get; set; }

    public event Action<EclipseSection>? SectionRequested;
    public event Action<EclipseSection?>? HoverChanged;
    public event Action? BarClicked;
    public event Action? MenuRequested;
    public event Action? SettingsRequested;
    public event Action? HideRequested;
    public event Action? StatusChanged;
    public event Action? WeatherClicked;
    public event Action? MuteRequested;
    public event Action<int>? VolumeNudged;

    public EclipseSection Current => _current;

    public EclipseSection? Hovered => _hovered;

    public bool IsOpen
    {
        get => _isOpen;
        set
        {
            _isOpen = value;
            Card.IsHitTestVisible = value;
            SyncSectionButtons();
        }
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
                UserStatus.DoNotDisturb => "busy",
                _ => "online",
            };

            if (value == UserStatus.Away) StatusDot.Fill = AwayBrush;
            else if (value == UserStatus.DoNotDisturb) StatusDot.Fill = BusyBrush;
            else StatusDot.Use(Shape.FillProperty, "EcPlay");
        }
    }

    public void ShowSection(EclipseSection section)
    {
        bool changed = section != _current;
        _current = section;

        for (int i = 0; i < _pages.Length; i++)
            _pages[i].Visibility = i == (int)section ? Visibility.Visible : Visibility.Collapsed;

        if (changed && _isOpen)
        {
            var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160));
            _pages[(int)section].BeginAnimation(OpacityProperty, fade);
        }

        SyncSectionButtons();
    }

    public void SetOpen(double progress)
    {
        double p = Math.Clamp(progress, 0, 1);
        Card.Visibility = p > 0.01 ? Visibility.Visible : Visibility.Collapsed;
        Card.Opacity = Math.Clamp(p * 1.5, 0, 1);
        CardScale.ScaleX = CardScale.ScaleY = 0.95 + 0.05 * progress;
        CardShift.Y = -12 * (1 - progress);
    }

    private void SyncSectionButtons()
    {
        foreach (RadioButton button in BarSections.Children.OfType<RadioButton>())
            button.IsChecked = _isOpen && SectionOf(button) == _current;
        foreach (RadioButton button in Rail.Children.OfType<RadioButton>())
            button.IsChecked = SectionOf(button) == _current;
    }

    private static EclipseSection SectionOf(object sender) =>
        Enum.Parse<EclipseSection>((string)((FrameworkElement)sender).Tag);

    private void OnSectionClick(object sender, RoutedEventArgs e)
    {
        SectionRequested?.Invoke(SectionOf(sender));
        SyncSectionButtons();
    }

    private void OnRailClick(object sender, RoutedEventArgs e) => ShowSection(SectionOf(sender));

    private void OnOpenerEnter(object sender, MouseEventArgs e)
    {
        _hovered = SectionOf(sender);
        HoverChanged?.Invoke(_hovered);
    }

    private void OnOpenerLeave(object sender, MouseEventArgs e)
    {
        _hovered = null;
        HoverChanged?.Invoke(null);
    }

    private void OnBarClick(object sender, MouseButtonEventArgs e) => BarClicked?.Invoke();

    private void OnMenuClick(object sender, RoutedEventArgs e) => MenuRequested?.Invoke();

    private void OnSettingsClick(object sender, RoutedEventArgs e) => SettingsRequested?.Invoke();

    private void OnHideClick(object sender, RoutedEventArgs e) => HideRequested?.Invoke();

    private void OnStatusClick(object sender, RoutedEventArgs e)
    {
        Status = (UserStatus)(((int)_status + 1) % 3);
        StatusChanged?.Invoke();
    }

    private void OnVolumeClick(object sender, RoutedEventArgs e) => MuteRequested?.Invoke();

    private void OnVolumeWheel(object sender, MouseWheelEventArgs e)
    {
        e.Handled = true;
        VolumeNudged?.Invoke(e.Delta > 0 ? 1 : -1);
    }

    private void LoadProfile()
    {
        UserNameText.Text = UserProfile.Name;
        AvatarInitial.Text = UserProfile.Initial.ToUpper();

        if (UserProfile.Picture is { } picture)
        {
            AvatarImage.Fill = new ImageBrush(picture) { Stretch = Stretch.UniformToFill };
            AvatarImage.Visibility = Visibility.Visible;
        }
    }

    public void SetClock(DateTime now)
    {
        string time = now.ToString("t");
        if (ClockText.Text != time) ClockText.Text = time;

        TimeSpan up = TimeSpan.FromMilliseconds(Environment.TickCount64);
        string uptime = up.TotalDays >= 1 ? $"{(int)up.TotalDays}d {up.Hours}h"
            : up.TotalHours >= 1 ? $"{up.Hours}h {up.Minutes}m"
            : $"{up.Minutes}m";
        MachineText.Text = $"{UserProfile.Name} on {UserProfile.Machine}  •  up {uptime}";
    }

    private static int FirstDayOfWeek => (int)CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;

    private void BuildCalendar()
    {
        var mono = (FontFamily)FindResource("Mono");
        string[] names = CultureInfo.CurrentCulture.DateTimeFormat.ShortestDayNames;

        for (int i = 0; i < 7; i++)
        {
            var name = new TextBlock
            {
                Text = names[(FirstDayOfWeek + i) % 7][..1],
                FontFamily = mono,
                FontSize = 11,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            name.Use(TextBlock.ForegroundProperty, "EcDim");
            CalendarGrid.Children.Add(name);
        }

        for (int i = 0; i < _dayCells.Length; i++)
        {
            _dayCells[i] = new Border
            {
                Width = 26,
                Height = 20,
                CornerRadius = new CornerRadius(8),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    FontFamily = mono,
                    FontSize = 11.5,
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

        TodayWeekday.Text = today.ToString("dddd");
        TodayNumber.Text = today.Day.ToString();
        TodayMonth.Text = today.ToString("MMMM yyyy");

        int lead = ((int)month.DayOfWeek - FirstDayOfWeek + 7) % 7;
        DateTime start = month.AddDays(-lead);

        for (int i = 0; i < _dayCells.Length; i++)
        {
            DateTime day = start.AddDays(i);
            bool isToday = day == today;
            bool inMonth = day.Month == month.Month;

            var text = (TextBlock)_dayCells[i].Child;
            text.Text = day.Day.ToString();
            text.FontWeight = isToday ? FontWeights.SemiBold : FontWeights.Normal;
            text.Use(TextBlock.ForegroundProperty, isToday ? "EcInk" : inMonth ? "EcText" : "EcFaded");
            if (isToday) _dayCells[i].Use(Border.BackgroundProperty, "EcAccent");
            else _dayCells[i].Background = Brushes.Transparent;
        }
    }

    public void SetMedia(MediaService media)
    {
        bool has = media.HasSession;
        string title = !has ? "Nothing playing"
            : string.IsNullOrWhiteSpace(media.Title) ? "Unknown title"
            : media.Title;
        string artist = has ? media.Artist ?? "" : "";

        TitleText.Text = title;
        ArtistText.Text = has ? artist : "Play something and it shows up here";
        ArtistText.Visibility = ArtistText.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

        MediaPillText.Text = artist.Length > 0 ? $"{title} [{artist}]" : title;
        MediaPillGlyph.Text = media.IsPlaying ? PlayGlyph : PauseGlyph;
        string tone = has ? "EcPlay" : "EcDim";
        MediaPill.Use(ForegroundProperty, tone);
        MediaPillGlyph.Use(TextBlock.ForegroundProperty, tone);
        if (has) MediaPill.Use(BorderBrushProperty, "EcPlay");
        else MediaPill.BorderBrush = Brushes.Transparent;

        if (!_artShown || !ReferenceEquals(_shownArt, media.Art))
        {
            _artShown = true;
            _shownArt = media.Art;
            if (media.Art is null) ArtBox.Use(Border.BackgroundProperty, "EcPill");
            else ArtBox.Background = new ImageBrush(media.Art) { Stretch = Stretch.UniformToFill };
            ArtGlyph.Visibility = media.Art is null ? Visibility.Visible : Visibility.Collapsed;
        }

        PlayButton.Content = media.IsPlaying ? PauseGlyph : PlayGlyph;
        PlayButton.IsEnabled = media.CanTogglePlayPause;
        PrevButton.IsEnabled = media.CanPrevious;
        NextButton.IsEnabled = media.CanNext;
    }

    public void SetProgress(double fraction, string elapsed, string total, bool visible)
    {
        ProgressRow.Visibility = visible ? Visibility.Visible : Visibility.Hidden;
        ElapsedText.Text = visible ? elapsed : "";
        TotalText.Text = visible ? total : "";
        ProgressDone.Width = new GridLength(fraction, GridUnitType.Star);
        ProgressLeft.Width = new GridLength(1 - fraction, GridUnitType.Star);
    }

    private void OnPlayPause(object sender, RoutedEventArgs e) => Media?.TogglePlayPause();

    private void OnPrevious(object sender, RoutedEventArgs e) => Media?.Previous();

    private void OnNext(object sender, RoutedEventArgs e) => Media?.Next();

    public void SetBarsVisible(bool visible)
    {
        CavaPill.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        CardBars.Visibility = visible ? Visibility.Visible : Visibility.Hidden;
    }

    public void SetSpectrum(ReadOnlySpan<float> levels)
    {
        for (int i = 0; i < levels.Length && i < _pillBars.Length; i++)
        {
            double scale = RestingBar + (1 - RestingBar) * levels[i];
            _pillBars[i].ScaleY = scale;
            _cardBars[i].ScaleY = scale;
        }
    }

    private static ScaleTransform[] BuildBars(Panel panel, int count, double width, double gap, string fill)
    {
        var scales = new ScaleTransform[count];
        for (int i = 0; i < count; i++)
        {
            scales[i] = new ScaleTransform(1, RestingBar);
            var bar = new Rectangle
            {
                Width = width,
                Margin = new Thickness(gap, 0, gap, 0),
                RadiusX = double.IsNaN(width) ? 3 : 1,
                RadiusY = double.IsNaN(width) ? 3 : 1,
                Opacity = double.IsNaN(width) ? 0.85 : 1,
                RenderTransformOrigin = new Point(0.5, 1),
                RenderTransform = scales[i],
            };
            bar.Use(Shape.FillProperty, fill);
            panel.Children.Add(bar);
        }
        return scales;
    }

    public void SetWeather(string place, string icon, string temperature, string summary, string range,
        IEnumerable<EclipseForecast> days)
    {
        WeatherIcon.Text = icon;
        WeatherIcon.Visibility = Visibility.Visible;
        WeatherTemp.Text = temperature;
        WeatherSummary.Text = summary;
        WeatherRange.Text = range;
        WeatherRange.Visibility = range.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        WeatherPlace.Text = place;

        ForecastPanel.Children.Clear();
        foreach (EclipseForecast day in days) ForecastPanel.Children.Add(BuildForecast(day));

        WeatherPillIcon.Text = icon;
        WeatherPillText.Text = $"{temperature} {summary}";
        WeatherPill.Visibility = Visibility.Visible;
    }

    public void SetWeatherMessage(string headline, string line)
    {
        WeatherIcon.Visibility = Visibility.Collapsed;
        WeatherTemp.Text = headline;
        WeatherSummary.Text = line;
        WeatherRange.Visibility = Visibility.Collapsed;
        WeatherPlace.Text = "";
        ForecastPanel.Children.Clear();
        WeatherPill.Visibility = Visibility.Collapsed;
    }

    private UIElement BuildForecast(EclipseForecast day)
    {
        var name = new TextBlock
        {
            Text = day.Day,
            FontSize = 11,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        name.Use(TextBlock.ForegroundProperty, "EcDim");
        var low = new TextBlock
        {
            Text = day.Low,
            FontSize = 12,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        low.Use(TextBlock.ForegroundProperty, "EcDim");

        var column = new StackPanel { Width = 46 };
        column.Children.Add(name);
        column.Children.Add(new TextBlock
        {
            Text = day.Icon,
            FontFamily = new FontFamily("Segoe UI Emoji"),
            FontSize = 18,
            Margin = new Thickness(0, 6, 0, 6),
            HorizontalAlignment = HorizontalAlignment.Center,
        });
        column.Children.Add(new TextBlock
        {
            Text = day.High,
            FontSize = 12,
            HorizontalAlignment = HorizontalAlignment.Center,
        });
        column.Children.Add(low);

        var tile = new Border
        {
            CornerRadius = new CornerRadius(11),
            Padding = new Thickness(0, 9, 0, 9),
            Margin = new Thickness(3, 0, 3, 0),
            Child = column,
        };
        tile.Use(Border.BackgroundProperty, "EcPill");
        return tile;
    }

    private void OnWeatherClick(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        WeatherClicked?.Invoke();
    }

    public void SetSystem(int cpuPercent, int ramPercent, long downBytesPerSecond, long upBytesPerSecond)
    {
        CpuPillText.Text = $"{cpuPercent,2}%";
        RamPillText.Text = $"{ramPercent,2}%";
        CpuText.Text = $"{cpuPercent}%";
        RamText.Text = $"{ramPercent}%";
        SetMeter(CpuUsed, CpuFree, cpuPercent);
        SetMeter(RamUsed, RamFree, ramPercent);

        string down = Speed(downBytesPerSecond);
        string up = Speed(upBytesPerSecond);
        DownPillText.Text = down;
        UpPillText.Text = up;
        DownText.Text = down + "/s";
        UpText.Text = up + "/s";
    }

    private static string Speed(long bytesPerSecond)
    {
        const double Mega = 1024 * 1024;
        if (bytesPerSecond >= 10 * Mega) return (bytesPerSecond / Mega).ToString("0") + "M";
        if (bytesPerSecond >= Mega) return (bytesPerSecond / Mega).ToString("0.0") + "M";
        return (bytesPerSecond / 1024) + "K";
    }

    private static void SetMeter(ColumnDefinition used, ColumnDefinition free, int percent)
    {
        double fraction = Math.Clamp(percent / 100.0, 0, 1);
        used.Width = new GridLength(fraction, GridUnitType.Star);
        free.Width = new GridLength(1 - fraction, GridUnitType.Star);
    }

    public void SetVolume(bool available, int percent, bool muted)
    {
        VolumePill.Visibility = available ? Visibility.Visible : Visibility.Collapsed;
        VolumeGlyph.Text = muted ? VolumeOffGlyph : VolumeOnGlyph;
        VolumeText.Text = muted ? "muted" : percent + "%";
    }

    private void OnTimerStart(object sender, RoutedEventArgs e) => FocusTimer.Shared.Toggle();

    private void OnTimerReset(object sender, RoutedEventArgs e) => FocusTimer.Shared.Reset();

    private void OnTimerLess(object sender, RoutedEventArgs e) => FocusTimer.Shared.ChangeLength(-5);

    private void OnTimerMore(object sender, RoutedEventArgs e) => FocusTimer.Shared.ChangeLength(5);

    private void ShowTimer()
    {
        FocusTimer timer = FocusTimer.Shared;

        TimerStartButton.Content = timer.Running ? PauseGlyph : PlayGlyph;
        TimerLessButton.IsEnabled = timer.Idle;
        TimerMoreButton.IsEnabled = timer.Idle;
        TimerLabel.Text = timer.Done ? "Time's up" : "Focus timer";
        TimerText.Use(TextBlock.ForegroundProperty, timer.Done ? "EcAccent" : "EcText");
        if (TimerText.Text != timer.Text) TimerText.Text = timer.Text;

        string? bar = timer.BarText;
        TimerPill.Visibility = bar is null ? Visibility.Collapsed : Visibility.Visible;
        if (bar is not null && TimerPillText.Text != bar) TimerPillText.Text = bar;
    }

    private static Brush Frozen(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }
}
