using System;
using NAudio.CoreAudioApi;

namespace DynamicIsland;

internal sealed class VolumeLevel : IDisposable
{
    private readonly MMDeviceEnumerator _devices = new();
    private MMDevice? _device;
    private int _age;

    public bool Available { get; private set; }

    public int Percent { get; private set; }

    public bool Muted { get; private set; }

    public void Sample()
    {
        try
        {
            if (_device is null || ++_age >= 10)
            {
                _device?.Dispose();
                _device = _devices.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                _age = 0;
            }

            AudioEndpointVolume volume = _device.AudioEndpointVolume;
            Percent = (int)Math.Round(volume.MasterVolumeLevelScalar * 100);
            Muted = volume.Mute;
            Available = true;
        }
        catch
        {
            Forget();
        }
    }

    public void Nudge(int steps)
    {
        try
        {
            if (_device is null) Sample();
            if (_device is null) return;

            AudioEndpointVolume volume = _device.AudioEndpointVolume;
            volume.MasterVolumeLevelScalar = Math.Clamp(volume.MasterVolumeLevelScalar + steps * 0.02f, 0f, 1f);
            Sample();
        }
        catch
        {
            Forget();
        }
    }

    public void ToggleMute()
    {
        try
        {
            if (_device is null) Sample();
            if (_device is null) return;

            AudioEndpointVolume volume = _device.AudioEndpointVolume;
            volume.Mute = !volume.Mute;
            Sample();
        }
        catch
        {
            Forget();
        }
    }

    public void Dispose()
    {
        Forget();
        _devices.Dispose();
    }

    private void Forget()
    {
        try { _device?.Dispose(); } catch { }
        _device = null;
        Available = false;
    }
}
