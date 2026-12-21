using System;
using System.Windows.Threading;

namespace DynamicIsland;

internal sealed class FocusTimer
{
    public static FocusTimer Shared { get; } = new();

    private readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private int _minutes = 25;
    private TimeSpan _left = TimeSpan.FromMinutes(25);
    private DateTime _endsUtc;

    private FocusTimer()
    {
        _tick.Tick += (_, _) => OnTick();
    }

    public event Action? Changed;

    public bool Running { get; private set; }

    public bool Done { get; private set; }

    public bool Idle => !Running && !Done;

    public string Text { get; private set; } = "25:00";

    public string? BarText => Done ? "done" : Running || _left.TotalMinutes < _minutes ? Text : null;

    public void Toggle()
    {
        if (Done)
        {
            Stop();
        }
        else if (Running)
        {
            _left = _endsUtc - DateTime.UtcNow;
            Running = false;
            _tick.Stop();
        }
        else
        {
            _endsUtc = DateTime.UtcNow + _left;
            Running = true;
            _tick.Start();
        }

        Publish();
    }

    public void Reset()
    {
        Stop();
        Publish();
    }

    public void ChangeLength(int minutes)
    {
        _minutes = Math.Clamp(_minutes + minutes, 5, 90);
        Stop();
        Publish();
    }

    private void Stop()
    {
        _tick.Stop();
        Running = false;
        Done = false;
        _left = TimeSpan.FromMinutes(_minutes);
    }

    private void OnTick()
    {
        _left = _endsUtc - DateTime.UtcNow;
        if (_left <= TimeSpan.Zero)
        {
            _tick.Stop();
            Running = false;
            Done = true;
            _left = TimeSpan.Zero;
            System.Media.SystemSounds.Asterisk.Play();
        }

        Publish();
    }

    private void Publish()
    {
        var shown = TimeSpan.FromSeconds(Math.Ceiling(Math.Max(_left.TotalSeconds, 0)));
        Text = $"{(int)shown.TotalMinutes:00}:{shown.Seconds:00}";
        Changed?.Invoke();
    }
}
