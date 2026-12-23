using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace DynamicIsland;

public partial class MainWindow : Window
{
    private readonly record struct IslandSize(double W, double H, double Top, double Bottom);

    private enum IslandState { Collapsed, Hover, Expanded }

    private static readonly IslandSize CollapsedSize = new(196, 30, 6, 10);
    private static readonly IslandSize HoverSize = new(212, 34, 6, 12);

    private const double ExpandedWidth = 400;
    private const double MinExpandedHeight = 178;

    private static IslandSize ExpandedSizeFor(IslandTab tab) => tab switch
    {
        IslandTab.Calendar => new(ExpandedWidth, 214, 10, 26),
        IslandTab.Weather => new(ExpandedWidth, MinExpandedHeight, 10, 26),
        _ => new(ExpandedWidth, 194, 10, 26),
    };

    private readonly Spring _w = new(CollapsedSize.W, stiffness: 300, damping: 25);
    private readonly Spring _h = new(CollapsedSize.H, stiffness: 250, damping: 22);
    private readonly Spring _top = new(CollapsedSize.Top);
    private readonly Spring _bottom = new(CollapsedSize.Bottom);

    private readonly DropShadowEffect _shadow = new()
    {
        Color = Colors.Black,
        BlurRadius = 28,
        ShadowDepth = 8,
        Direction = 270,
        Opacity = 0,
    };

    private readonly DispatcherTimer _collapseTimer;
    private readonly DispatcherTimer _hoverOpenTimer;
    private readonly DispatcherTimer _progressTimer;
    private readonly MediaService _media;

    private const double RestingBarScale = 0.2;
    private readonly AudioVisualizer _visualizer;
    private readonly DispatcherTimer _barTimer;
    private readonly ScaleTransform[] _compactBarScales;
    private readonly ScaleTransform[] _expandedBarScales;
    private readonly float[] _barTargets = new float[AudioVisualizer.BandCount];
    private readonly float[] _barLevels = new float[AudioVisualizer.BandCount];

    private IslandState _state = IslandState.Collapsed;
    private bool _animating;
    private TimeSpan _lastFrame;
    private IntPtr _hwnd;
    private bool? _barsPlaying;
    private ImageSource? _shownArt;

    public MainWindow()
    {
        InitializeComponent();
        InitializeColors();

        _collapseTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        _collapseTimer.Tick += (_, _) =>
        {
            _collapseTimer.Stop();
            if (!HostIsMouseOver && !IsEditingCity) SetState(IslandState.Collapsed);
        };

        _hoverOpenTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(280) };
        _hoverOpenTimer.Tick += (_, _) =>
        {
            _hoverOpenTimer.Stop();
            if (_settings.OpenOnHover && Island.IsMouseOver && _state == IslandState.Hover)
                SetState(IslandState.Expanded);
        };

        InitializeTabs();

        _progressTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _progressTimer.Tick += (_, _) => UpdateProgress();

        _compactBarScales = CreateBarScales(CompactBars);
        _expandedBarScales = CreateBarScales(ExpandedBars);
        _visualizer = new AudioVisualizer(Dispatcher);
        _barTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
        _barTimer.Tick += (_, _) => UpdateBars();
        Closed += (_, _) => _visualizer.Dispose();

        _media = new MediaService(Dispatcher);
        _media.Changed += OnMediaChanged;
        OnMediaChanged();
        InitializeTray();
        InitializePresence();
        InitializeGlass();
        InitializeEclipse();
        InitializeDashboard();
        Loaded += async (_, _) => await _media.StartAsync();

        string[] args = Environment.GetCommandLineArgs();
        if (args.FirstOrDefault(a => a.StartsWith("--tab=")) is { } tabArg
            && Enum.TryParse(tabArg["--tab=".Length..], ignoreCase: true, out IslandTab startTab))
        {
            ShowTab(startTab, animate: false);
        }
        if (args.FirstOrDefault(a => a.StartsWith("--section=")) is { } sectionArg
            && Enum.TryParse(sectionArg["--section=".Length..], ignoreCase: true, out EclipseSection startSection))
        {
            Eclipse.ShowSection(startSection);
        }
        if (args.Contains("--expanded"))
            SetState(IslandState.Expanded, animate: false);
        if (args.Contains("--cycle"))
        {
            var cycle = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1600) };
            cycle.Tick += (_, _) => ShowTab((IslandTab)(((int)_tab + 1) % 3));
            cycle.Start();
        }
        if (args.Contains("--settings"))
            Loaded += (_, _) => ShowSettings();
        if (args.Contains("--menu"))
            Loaded += (_, _) => ShowMenu(new Point(Left + Width / 2 - 100, 30));

        Apply();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        _hwnd = new WindowInteropHelper(this).Handle;
        int style = GetWindowLong(_hwnd, GWL_EXSTYLE);
        SetWindowLong(_hwnd, GWL_EXSTYLE, style | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);

        HwndSource? source = HwndSource.FromHwnd(_hwnd);
        source?.AddHook(_appBar.WndProc);
        source?.AddHook(PresenceWndProc);
        UpdateAppBar();
        RegisterShortcut();
        UpdatePresence();
    }

    private void SetNoActivate(bool on)
    {
        if (_hwnd == IntPtr.Zero) return;
        int style = GetWindowLong(_hwnd, GWL_EXSTYLE);
        int wanted = on ? style | WS_EX_NOACTIVATE : style & ~WS_EX_NOACTIVATE;
        if (wanted != style) SetWindowLong(_hwnd, GWL_EXSTYLE, wanted);
    }

    private IslandSize SizeFor(IslandState state) => state switch
    {
        IslandState.Expanded => IsDashboard ? DashboardSize : ExpandedSizeFor(_tab),
        IslandState.Hover => IsDashboard ? new(_barWidth + 14, 34, 6, 12) : HoverSize,
        _ => IsDashboard ? new(_barWidth, 30, 6, 10) : CollapsedSize,
    };

    private void SetState(IslandState state, bool animate = true)
    {
        _state = state;
        IslandSize size = SizeFor(state);
        _w.Target = size.W;
        _h.Target = size.H;
        _top.Target = size.Top;
        _bottom.Target = size.Bottom;

        bool openEclipse = IsEclipse && state == IslandState.Expanded;
        _eclipseOpen.Target = openEclipse ? 1 : 0;
        Eclipse.IsOpen = openEclipse;
        if (openEclipse && Height != EclipseView.OpenHeight) Height = EclipseView.OpenHeight;

        ExpandedView.IsHitTestVisible = state == IslandState.Expanded;
        Dash.IsHitTestVisible = state == IslandState.Expanded;
        if (state == IslandState.Expanded) RefreshCurrentTab();
        else EndCityEdit();
        UpdateProgress();
        UpdateProgressTimer();

        if (animate)
        {
            StartAnimating();
        }
        else
        {
            foreach (Spring s in Springs) s.Snap();
            Apply();
        }
    }

    private Spring[] Springs => _springs ??= new[] { _w, _h, _top, _bottom, _eclipseOpen, _fade, _tuck }.Concat(TabSprings).ToArray();
    private Spring[]? _springs;

    private void StartAnimating()
    {
        if (_animating) return;
        _animating = true;
        _lastFrame = TimeSpan.Zero;
        CompositionTarget.Rendering += OnFrame;
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        TimeSpan now = ((RenderingEventArgs)e).RenderingTime;
        if (now == _lastFrame) return;

        double dt = _lastFrame == TimeSpan.Zero
            ? 1.0 / 60
            : Math.Min((now - _lastFrame).TotalSeconds, 0.05);
        _lastFrame = now;

        Spring[] springs = Springs;
        foreach (Spring s in springs) s.Step(dt);

        if (springs.All(s => s.AtRest))
        {
            foreach (Spring s in springs) s.Snap();
            CompositionTarget.Rendering -= OnFrame;
            _animating = false;
        }

        Apply();
    }

    private void Apply()
    {
        ApplyPresence();

        if (IsEclipse)
        {
            ApplyEclipse();
            UpdateGlass();
            return;
        }

        double w = Math.Max(_w.Value, 80);
        double h = Math.Max(_h.Value, 16);
        double top = Math.Clamp(_top.Value, 0, h / 2);
        double bottom = Math.Clamp(_bottom.Value, 0, Math.Min(h - top, (w - 2 * top) / 2));

        Island.Width = w;
        Island.Height = h;

        Geometry notch = BuildNotch(w, h, top, bottom);
        Shape.Data = notch;
        ContentHost.Clip = notch;

        double fullHeight = IsDashboard ? DashboardSize.H : MinExpandedHeight;
        double p = Math.Clamp((h - HoverSize.H) / (fullHeight - HoverSize.H), 0, 1);
        double compactOpacity = Math.Clamp(1 - p * 4, 0, 1);
        double expandedOpacity = Math.Clamp((p - 0.35) / 0.65, 0, 1);
        double expandedScale = 0.92 + 0.08 * p;

        if (IsDashboard)
        {
            BarView.Opacity = compactOpacity;
            PlaceBar();
            Dash.Opacity = expandedOpacity;
            DashScale.ScaleX = DashScale.ScaleY = expandedScale;
            Canvas.SetLeft(Dash, (w - DashboardWidth) / 2);
        }
        else
        {
            CompactView.Opacity = compactOpacity;
            ExpandedView.Opacity = expandedOpacity;
            ExpandedScale.ScaleX = ExpandedScale.ScaleY = expandedScale;
            Canvas.SetLeft(ExpandedView, (w - ExpandedWidth) / 2);
        }

        ApplyTabs();
        ApplyPages();

        _shadow.Opacity = 0.5 * p;
        Shape.Effect = p > 0.01 ? _shadow : null;

        UpdateGlass();
    }

    private static Geometry BuildNotch(double w, double h, double top, double bottom)
    {
        var geometry = new StreamGeometry();
        using (StreamGeometryContext c = geometry.Open())
        {
            c.BeginFigure(new Point(0, 0), isFilled: true, isClosed: true);

            c.ArcTo(new Point(top, top), new Size(top, top), 0, false, SweepDirection.Clockwise, true, false);
            c.LineTo(new Point(top, h - bottom), true, false);

            c.ArcTo(new Point(top + bottom, h), new Size(bottom, bottom), 0, false, SweepDirection.Counterclockwise, true, false);
            c.LineTo(new Point(w - top - bottom, h), true, false);
            c.ArcTo(new Point(w - top, h - bottom), new Size(bottom, bottom), 0, false, SweepDirection.Counterclockwise, true, false);

            c.LineTo(new Point(w - top, top), true, false);
            c.ArcTo(new Point(w, 0), new Size(top, top), 0, false, SweepDirection.Clockwise, true, false);
        }
        geometry.Freeze();
        return geometry;
    }

    private void OnIslandEnter(object sender, MouseEventArgs e)
    {
        _collapseTimer.Stop();
        if (_state == IslandState.Collapsed) SetState(IslandState.Hover);
        if (_settings.OpenOnHover && _state == IslandState.Hover) _hoverOpenTimer.Start();
    }

    private void OnIslandLeave(object sender, MouseEventArgs e)
    {
        _hoverOpenTimer.Stop();
        if (_state == IslandState.Expanded)
            _collapseTimer.Start();
        else
            SetState(IslandState.Collapsed);
    }

    private void OnIslandClick(object sender, MouseButtonEventArgs e)
    {
        SetState(_state == IslandState.Expanded ? IslandState.Hover : IslandState.Expanded);
    }

    private void OnPlayPause(object sender, RoutedEventArgs e) => _media.TogglePlayPause();

    private void OnPrevious(object sender, RoutedEventArgs e) => _media.Previous();

    private void OnNext(object sender, RoutedEventArgs e) => _media.Next();

    private void OnMediaChanged()
    {
        bool hasSession = _media.HasSession;

        CompactView.Visibility = IsDashboard ? Visibility.Collapsed
            : hasSession ? Visibility.Visible
            : Visibility.Hidden;

        if (IsDashboard)
        {
            Dash.SetMedia(_media);
            SyncBarMusic();
        }
        else if (IsEclipse)
        {
            Eclipse.SetMedia(_media);
        }

        TitleText.Text = !hasSession ? "Nothing playing"
            : string.IsNullOrWhiteSpace(_media.Title) ? "Unknown title"
            : _media.Title;
        ArtistText.Text = hasSession ? _media.Artist : "Play something and it shows up here";
        ArtistText.Visibility = ArtistText.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

        if (!ReferenceEquals(_shownArt, _media.Art) || ExpandedArt.Background is null)
        {
            _shownArt = _media.Art;
            Brush art = _shownArt is null
                ? (Brush)FindResource("ArtBrush")
                : new ImageBrush(_shownArt) { Stretch = Stretch.UniformToFill };
            CompactArt.Background = art;
            ExpandedArt.Background = art;
            ArtGlyph.Visibility = _shownArt is null ? Visibility.Visible : Visibility.Collapsed;
        }

        PlayButton.Content = _media.IsPlaying ? "" : "";
        PlayButton.IsEnabled = _media.CanTogglePlayPause;
        PrevButton.IsEnabled = _media.CanPrevious;
        NextButton.IsEnabled = _media.CanNext;

        UpdateVisualizer();

        UpdateProgress();
        UpdateProgressTimer();
    }

    private void UpdateProgressTimer() =>
        _progressTimer.IsEnabled = _state == IslandState.Expanded && _media.IsPlaying
            && (IsDashboard || IsEclipse || _tab == IslandTab.Media);

    private void UpdateProgress()
    {
        TimeSpan duration = _media.Duration;
        if (duration <= TimeSpan.Zero)
        {
            ProgressRow.Visibility = Visibility.Hidden;
            Dash.SetProgress(0, "", visible: false);
            Eclipse.SetProgress(0, "", "", visible: false);
            return;
        }

        TimeSpan position = _media.Position;
        double fraction = Math.Clamp(position.TotalSeconds / duration.TotalSeconds, 0, 1);

        ProgressRow.Visibility = Visibility.Visible;
        ProgressDone.Width = new GridLength(fraction, GridUnitType.Star);
        ProgressLeft.Width = new GridLength(1 - fraction, GridUnitType.Star);
        ElapsedText.Text = FormatTime(position);
        RemainingText.Text = "-" + FormatTime(duration - position);
        Dash.SetProgress(fraction, FormatTime(position) + " / " + FormatTime(duration), visible: true);
        Eclipse.SetProgress(fraction, FormatTime(position), FormatTime(duration), visible: true);
    }

    private static string FormatTime(TimeSpan time) =>
        time.TotalHours >= 1 ? time.ToString(@"h\:mm\:ss") : time.ToString(@"m\:ss");

    private static ScaleTransform[] CreateBarScales(Panel panel)
    {
        return panel.Children.OfType<Rectangle>().Select(bar =>
        {
            var scale = new ScaleTransform(1, RestingBarScale);
            bar.RenderTransform = scale;
            return scale;
        }).ToArray();
    }

    private void UpdateBars()
    {
        _visualizer.ReadLevels(_barTargets);

        bool moving = false;
        for (int i = 0; i < _barLevels.Length; i++)
        {
            float target = _barTargets[i];
            float level = _barLevels[i];
            level += (target - level) * (target > level ? 0.6f : 0.2f);

            if (level < 0.005f) level = 0;
            else moving = true;
            _barLevels[i] = level;

            double scale = RestingBarScale + (1 - RestingBarScale) * level;
            if (i < _compactBarScales.Length) _compactBarScales[i].ScaleY = scale;
            if (i < _expandedBarScales.Length) _expandedBarScales[i].ScaleY = scale;
            if (i < _dashBarScales.Length) _dashBarScales[i].ScaleY = scale;
        }

        if (IsEclipse && UpdateSpectrum()) moving = true;

        if (!moving && _barsPlaying != true) _barTimer.Stop();
    }

    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hwnd, int index);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hwnd, int index, int value);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hwnd);
}
