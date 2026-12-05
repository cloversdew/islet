using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace DynamicIsland;

using PlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus;
using Session = GlobalSystemMediaTransportControlsSession;
using SessionManager = GlobalSystemMediaTransportControlsSessionManager;

public sealed class MediaService
{
    private readonly Dispatcher _ui;
    private SessionManager? _manager;
    private Session? _session;
    private int _propertiesVersion;

    private TimeSpan _position;
    private DateTimeOffset _positionAsOf;
    private double _rate = 1;

    public MediaService(Dispatcher ui) => _ui = ui;

    public event Action? Changed;

    public bool HasSession => _session is not null;
    public string Title { get; private set; } = "";
    public string Artist { get; private set; } = "";
    public ImageSource? Art { get; private set; }
    public bool IsPlaying { get; private set; }
    public bool CanTogglePlayPause { get; private set; }
    public bool CanNext { get; private set; }
    public bool CanPrevious { get; private set; }
    public TimeSpan Duration { get; private set; }

    public TimeSpan Position
    {
        get
        {
            TimeSpan p = _position;
            if (IsPlaying && IsRealTime(_positionAsOf))
                p += (DateTimeOffset.UtcNow - _positionAsOf) * _rate;
            if (p > Duration) p = Duration;
            if (p < TimeSpan.Zero) p = TimeSpan.Zero;
            return p;
        }
    }

    public async Task StartAsync()
    {
        try
        {
            _manager = await SessionManager.RequestAsync();
        }
        catch
        {
            return;
        }

        _manager.CurrentSessionChanged += (_, _) => _ui.InvokeAsync(() => PickSession(reattach: true));
        _manager.SessionsChanged += (_, _) => _ui.InvokeAsync(() => PickSession(reattach: true));
        PickSession(reattach: true);
    }

    public async void TogglePlayPause()
    {
        try { if (_session is { } s) await s.TryTogglePlayPauseAsync(); } catch { }
    }

    public async void Next()
    {
        try { if (_session is { } s) await s.TrySkipNextAsync(); } catch { }
    }

    public async void Previous()
    {
        try { if (_session is { } s) await s.TrySkipPreviousAsync(); } catch { }
    }

    private void PickSession(bool reattach)
    {
        if (_manager is null) return;

        Session? pick = null;
        try
        {
            Session? current = _manager.GetCurrentSession();
            pick = current;
            if (current is null || !IsSessionPlaying(current))
                pick = _manager.GetSessions().FirstOrDefault(IsSessionPlaying) ?? current;
        }
        catch { }

        if (!reattach && SameApp(pick, _session)) return;

        if (_session is { } old)
        {
            old.MediaPropertiesChanged -= OnMediaPropertiesChanged;
            old.PlaybackInfoChanged -= OnPlaybackInfoChanged;
            old.TimelinePropertiesChanged -= OnTimelinePropertiesChanged;
        }

        bool sameApp = SameApp(pick, _session);
        _session = pick;
        _propertiesVersion++;

        if (pick is null)
        {
            Title = Artist = "";
            Art = null;
            IsPlaying = CanTogglePlayPause = CanNext = CanPrevious = false;
            Duration = _position = TimeSpan.Zero;
            _positionAsOf = default;
            Changed?.Invoke();
            return;
        }

        pick.MediaPropertiesChanged += OnMediaPropertiesChanged;
        pick.PlaybackInfoChanged += OnPlaybackInfoChanged;
        pick.TimelinePropertiesChanged += OnTimelinePropertiesChanged;

        if (!sameApp)
        {
            Title = Artist = "";
            Art = null;
            _positionAsOf = default;
        }

        UpdatePlayback();
        UpdateTimeline();
        Changed?.Invoke();
        _ = UpdatePropertiesAsync();
    }

    private static bool IsSessionPlaying(Session session)
    {
        try { return session.GetPlaybackInfo().PlaybackStatus == PlaybackStatus.Playing; }
        catch { return false; }
    }

    private static bool SameApp(Session? a, Session? b)
    {
        if (a is null || b is null) return a is null && b is null;
        try { return a.SourceAppUserModelId == b.SourceAppUserModelId; }
        catch { return false; }
    }

    private void OnMediaPropertiesChanged(Session sender, MediaPropertiesChangedEventArgs args) =>
        _ui.InvokeAsync(() => _ = UpdatePropertiesAsync());

    private void OnPlaybackInfoChanged(Session sender, PlaybackInfoChangedEventArgs args) =>
        _ui.InvokeAsync(() =>
        {
            UpdatePlayback();
            Changed?.Invoke();
            if (!IsPlaying) PickSession(reattach: false);
        });

    private void OnTimelinePropertiesChanged(Session sender, TimelinePropertiesChangedEventArgs args) =>
        _ui.InvokeAsync(() =>
        {
            UpdateTimeline();
            Changed?.Invoke();
        });

    private void UpdatePlayback()
    {
        if (_session is not { } session) return;

        TimeSpan positionBefore = Position;
        bool wasPlaying = IsPlaying;

        try
        {
            var info = session.GetPlaybackInfo();
            IsPlaying = info.PlaybackStatus == PlaybackStatus.Playing;
            _rate = info.PlaybackRate ?? 1;

            var controls = info.Controls;
            CanTogglePlayPause = controls.IsPlayPauseToggleEnabled || controls.IsPlayEnabled || controls.IsPauseEnabled;
            CanNext = controls.IsNextEnabled;
            CanPrevious = controls.IsPreviousEnabled;
        }
        catch
        {
            return;
        }

        if (wasPlaying != IsPlaying && IsRealTime(_positionAsOf))
        {
            _position = positionBefore;
            _positionAsOf = DateTimeOffset.UtcNow;
        }
    }

    private void UpdateTimeline()
    {
        if (_session is not { } session) return;

        try
        {
            var timeline = session.GetTimelineProperties();

            TimeSpan duration = timeline.EndTime - timeline.StartTime;
            Duration = duration > TimeSpan.Zero ? duration : TimeSpan.Zero;

            bool stale = IsRealTime(timeline.LastUpdatedTime)
                && IsRealTime(_positionAsOf)
                && timeline.LastUpdatedTime < _positionAsOf;

            if (!stale)
            {
                _position = timeline.Position - timeline.StartTime;
                _positionAsOf = timeline.LastUpdatedTime;
            }
        }
        catch { }
    }

    private async Task UpdatePropertiesAsync()
    {
        if (_session is not { } session) return;
        int version = ++_propertiesVersion;

        try
        {
            var properties = await session.TryGetMediaPropertiesAsync();
            if (version != _propertiesVersion || properties is null) return;

            bool fromSpotify = session.SourceAppUserModelId.Contains("Spotify", StringComparison.OrdinalIgnoreCase);
            ImageSource? art = await LoadThumbnailAsync(properties.Thumbnail, fromSpotify);
            if (version != _propertiesVersion) return;

            Title = properties.Title ?? "";
            Artist = properties.Artist ?? "";
            Art = art;
        }
        catch
        {
            return;
        }

        Changed?.Invoke();
    }

    private static async Task<ImageSource?> LoadThumbnailAsync(IRandomAccessStreamReference? reference, bool fromSpotify)
    {
        if (reference is null) return null;

        try
        {
            using IRandomAccessStreamWithContentType source = await reference.OpenReadAsync();
            using Stream stream = source.AsStreamForRead();

            var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer);
            buffer.Position = 0;

            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = buffer;
            image.EndInit();

            BitmapSource result = image;
            if (fromSpotify && HasSpotifyBranding(image))
                result = new CroppedBitmap(image, SpotifyCoverArea);

            result.Freeze();
            return result;
        }
        catch
        {
            return null;
        }
    }

    private static readonly System.Windows.Int32Rect SpotifyCoverArea = new(33, 0, 234, 234);

    private static bool HasSpotifyBranding(BitmapSource image)
    {
        if (image.PixelWidth != 300 || image.PixelHeight != 300) return false;

        var corner = new byte[4];
        var bgra = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
        bgra.CopyPixels(new System.Windows.Int32Rect(5, 5, 1, 1), corner, 4, 0);
        return corner[3] == 0;
    }

    private static bool IsRealTime(DateTimeOffset time) => time.Year > 2000;
}
