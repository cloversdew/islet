using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace DynamicIsland;

// Where the island sits, and how it gets out of the way of a game or a fullscreen app.
public partial class MainWindow
{
    private const double EdgeGap = 24;
    private const int ShortcutId = 0x15E7;
    private const int WM_DISPLAYCHANGE = 0x007E;
    private const int WS_EX_TRANSPARENT = 0x00000020;

    // Both run from 0 to 100: how solid the window is, and how far it has slid off the top.
    private readonly Spring _fade = new(100, stiffness: 240, damping: 31);
    private readonly Spring _tuck = new(0, stiffness: 300, damping: 34);
    private readonly TranslateTransform _tuckShift = new();

    private readonly DispatcherTimer _watchTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly DispatcherTimer _edgeTimer = new() { Interval = TimeSpan.FromMilliseconds(80) };
    private readonly DispatcherTimer _demoTimer = new() { Interval = TimeSpan.FromMilliseconds(1500) };

    private ScreenInfo _screen = Screens.Find(null);
    private bool _fullscreen;
    private IntPtr _fullscreenWindow;
    private bool _peek;
    private bool _revealed;
    private bool _demo;
    private bool _away;
    private DateTime? _leftAt;
    private string? _shortcut;
    private FullscreenRule _shownRule;
    private int _shownLevel;

    private void InitializePresence()
    {
        _screen = Screens.Find(_settings.Screen);
        _shownRule = _settings.WhenFullscreen;
        _shownLevel = _settings.FullscreenOpacity;
        Root.RenderTransform = _tuckShift;

        _watchTimer.Tick += (_, _) => CheckFullscreen();
        _edgeTimer.Tick += (_, _) => WatchEdge();
        _demoTimer.Tick += (_, _) =>
        {
            _demoTimer.Stop();
            _demo = false;
            UpdatePresence();
        };

        Loaded += (_, _) => UpdateWatch();
        IsVisibleChanged += (_, _) => UpdateWatch();
        Closed += (_, _) =>
        {
            if (_hwnd != IntPtr.Zero) Hotkey.Unregister(_hwnd, ShortcutId);
        };
    }

    // The rule in force right now. Nothing while no fullscreen app is in front, or while the
    // shortcut has called the island back.
    private FullscreenRule ActiveRule =>
        (_fullscreen || _demo) && !_peek ? _settings.WhenFullscreen : FullscreenRule.Nothing;

    private void UpdateWatch()
    {
        bool run = IsLoaded && IsVisible && _settings.WhenFullscreen != FullscreenRule.Nothing;
        if (_watchTimer.IsEnabled != run) _watchTimer.IsEnabled = run;

        if (run)
        {
            CheckFullscreen();
        }
        else if (_fullscreen)
        {
            _fullscreen = false;
            _fullscreenWindow = IntPtr.Zero;
            _peek = false;
            UpdatePresence();
        }
    }

    private void CheckFullscreen()
    {
        _fullscreenWindow = Screens.FullscreenInFront(_screen, _fullscreenWindow);
        bool on = _fullscreenWindow != IntPtr.Zero;
        if (on == _fullscreen) return;

        _fullscreen = on;
        _peek = false;
        _revealed = false;
        UpdatePresence();
    }

    private void UpdatePresence()
    {
        FullscreenRule rule = ActiveRule;
        bool tucked = rule == FullscreenRule.Tuck && !_revealed;
        bool away = tucked || rule == FullscreenRule.Hide;

        if (rule != FullscreenRule.Nothing && !(rule == FullscreenRule.Tuck && _revealed)
            && _state != IslandState.Collapsed)
        {
            SetState(IslandState.Collapsed);
        }

        _fade.Target = rule switch
        {
            FullscreenRule.Fade => _settings.FullscreenOpacity,
            FullscreenRule.Hide => 0,
            _ => 100,
        };
        _tuck.Target = tucked ? 100 : 0;

        // A faded or hidden island lets every click through to whatever is under it.
        SetClickThrough(rule is FullscreenRule.Fade or FullscreenRule.Hide);

        bool watchEdge = rule == FullscreenRule.Tuck;
        if (_edgeTimer.IsEnabled != watchEdge)
        {
            _leftAt = null;
            _edgeTimer.IsEnabled = watchEdge;
        }

        if (_away != away)
        {
            _away = away;
            UpdateVisualizer();
            UpdateDashTimer();
        }

        if (IsLoaded)
        {
            StartAnimating();
        }
        else
        {
            _fade.Snap();
            _tuck.Snap();
            ApplyPresence();
        }
    }

    private void ApplyPresence()
    {
        double solid = Math.Clamp(_fade.Value / 100, 0, 1);
        if (Math.Abs(Opacity - solid) > 0.001) Opacity = solid;

        double distance = (IsEclipse ? EclipseView.BarStripHeight : Math.Max(Island.Height, CollapsedSize.H)) + 12;
        _tuckShift.Y = -Math.Clamp(_tuck.Value / 100, 0, 1) * distance;
    }

    private void SetClickThrough(bool on)
    {
        if (_hwnd == IntPtr.Zero) return;

        int style = GetWindowLong(_hwnd, GWL_EXSTYLE);
        int wanted = on ? style | WS_EX_TRANSPARENT : style & ~WS_EX_TRANSPARENT;
        if (wanted != style) SetWindowLong(_hwnd, GWL_EXSTYLE, wanted);
    }

    // The island's left and right edges on the screen, in pixels.
    private (double Left, double Right) IslandSpan()
    {
        double scale = Screens.Scale;
        if (IsEclipse) return (_screen.Bounds.X, _screen.Bounds.X + _screen.Bounds.Width);

        double width = Island.Width;
        double left = _settings.Position switch
        {
            IslandPosition.Left => Left + EdgeGap,
            IslandPosition.Right => Left + Width - EdgeGap - width,
            _ => Left + (Width - width) / 2,
        };
        return (left * scale, (left + width) * scale);
    }

    // Under the Tuck rule: bring the island down when the mouse touches the top edge above it,
    // and send it back up a moment after the mouse has moved away.
    private void WatchEdge()
    {
        Point cursor = Screens.Cursor();
        (double left, double right) = IslandSpan();
        double scale = Screens.Scale;
        double top = _screen.Bounds.Y;

        if (!_revealed)
        {
            bool touching = cursor.Y >= top && cursor.Y <= top + 2
                && cursor.X >= left - 16 && cursor.X <= right + 16;
            if (!touching) return;

            _revealed = true;
            _leftAt = null;
            UpdatePresence();
            return;
        }

        double height = IsEclipse ? EclipseView.BarStripHeight : Island.Height;
        bool near = cursor.Y >= top && cursor.Y <= top + (height + 36) * scale
            && cursor.X >= left - 40 && cursor.X <= right + 40;
        bool busy = near || _state == IslandState.Expanded || HostIsMouseOver || IsEditingCity
            || _menu?.IsOpen == true;

        if (busy)
        {
            _leftAt = null;
        }
        else if (_leftAt is not { } since)
        {
            _leftAt = DateTime.UtcNow;
        }
        else if (DateTime.UtcNow - since > TimeSpan.FromMilliseconds(700))
        {
            _revealed = false;
            _leftAt = null;
            UpdatePresence();
        }
    }

    private void OnPresenceSettingsChanged()
    {
        RegisterShortcut();

        bool changed = _shownRule != _settings.WhenFullscreen || _shownLevel != _settings.FullscreenOpacity;
        if (changed)
        {
            _shownRule = _settings.WhenFullscreen;
            _shownLevel = _settings.FullscreenOpacity;
            _revealed = false;

            // Outside a game, act the new rule out for a moment so the choice can be seen.
            _demoTimer.Stop();
            _demo = !_fullscreen && _settings.WhenFullscreen != FullscreenRule.Nothing && IsVisible;
            if (_demo) _demoTimer.Start();
        }

        UpdateWatch();
        UpdatePresence();
    }

    private void RegisterShortcut()
    {
        if (_hwnd == IntPtr.Zero) return;

        string wanted = _settings.ShortcutPaused ? "" : _settings.Shortcut ?? "";
        if (wanted == _shortcut) return;

        if (!string.IsNullOrEmpty(_shortcut)) Hotkey.Unregister(_hwnd, ShortcutId);
        _shortcut = wanted;
        _settings.ShortcutTaken = wanted.Length > 0
            && !(Hotkey.TryParse(wanted, out ModifierKeys modifiers, out Key key)
                && Hotkey.Register(_hwnd, ShortcutId, modifiers, key));
    }

    // The shortcut hides the island or brings it back. While a fullscreen rule has it faded, tucked
    // or hidden, it calls the island back to full strength instead, and sends it away again.
    private void OnShortcut()
    {
        if (!IsVisible)
        {
            Show();
        }
        else if (_fullscreen && _settings.WhenFullscreen != FullscreenRule.Nothing)
        {
            _peek = !_peek;
            _revealed = false;
            UpdatePresence();
        }
        else
        {
            ToggleIslandVisible();
        }
    }

    private IntPtr PresenceWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Hotkey.WM_HOTKEY && wParam.ToInt32() == ShortcutId)
        {
            handled = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(OnShortcut));
        }
        else if (msg == WM_DISPLAYCHANGE)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(() =>
            {
                _screen = Screens.Find(_settings.Screen);
                UpdateAppBar();
            }));
        }

        return IntPtr.Zero;
    }
}
