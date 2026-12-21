using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using NAudio.Dsp;
using NAudio.Wave;

namespace DynamicIsland;

public sealed class AudioVisualizer : IMMNotificationClient, IDisposable
{
    public const int BandCount = 4;
    public const int SpectrumCount = 12;

    private const int FftBits = 10;
    private const int FftSize = 1 << FftBits;

    private const double WindowDb = 30;
    private const double PeakFloorDb = -72;
    private const double PeakDecayDb = 0.06;
    private const double Emphasis = 1.2;

    private static readonly double[] BandEdgesHz = { 50, 200, 800, 3200, 12000 };
    private static readonly double[] SpectrumEdgesHz = BuildEdges(60, 12000, SpectrumCount);

    private readonly Dispatcher _ui;
    private readonly MMDeviceEnumerator _devices = new();
    private readonly Complex[] _fft = new Complex[FftSize];
    private readonly float[] _window = new float[FftSize];
    private readonly double[] _peakDb = new double[BandCount];
    private readonly float[] _levels = new float[BandCount];
    private readonly double[] _spectrumPeakDb = new double[SpectrumCount];
    private readonly float[] _spectrum = new float[SpectrumCount];
    private long _lastAnalysis;
    private int _fftPosition;
    private WasapiLoopbackCapture? _capture;
    private bool _wanted;

    public AudioVisualizer(Dispatcher ui)
    {
        _ui = ui;
        for (int i = 0; i < FftSize; i++)
            _window[i] = (float)(0.5 * (1 - Math.Cos(2 * Math.PI * i / (FftSize - 1))));

        try { _devices.RegisterEndpointNotificationCallback(this); } catch { }
    }

    public void Start()
    {
        _wanted = true;
        if (_capture is null) Open();
    }

    public void Stop()
    {
        _wanted = false;
        Close();
    }

    public void ReadLevels(Span<float> levels)
    {
        bool fresh = Environment.TickCount64 - Interlocked.Read(ref _lastAnalysis) < 150;
        for (int i = 0; i < BandCount && i < levels.Length; i++)
            levels[i] = fresh ? Volatile.Read(ref _levels[i]) : 0;
    }

    public void ReadSpectrum(Span<float> levels)
    {
        bool fresh = Environment.TickCount64 - Interlocked.Read(ref _lastAnalysis) < 150;
        for (int i = 0; i < SpectrumCount && i < levels.Length; i++)
            levels[i] = fresh ? Volatile.Read(ref _spectrum[i]) : 0;
    }

    private static double[] BuildEdges(double low, double high, int bands)
    {
        var edges = new double[bands + 1];
        for (int i = 0; i <= bands; i++)
            edges[i] = low * Math.Pow(high / low, (double)i / bands);
        return edges;
    }

    public void Dispose()
    {
        Stop();
        try { _devices.UnregisterEndpointNotificationCallback(this); } catch { }
        _devices.Dispose();
    }

    private void Open()
    {
        WasapiLoopbackCapture? capture = null;
        try
        {
            capture = new WasapiLoopbackCapture();
            capture.DataAvailable += OnData;
            capture.RecordingStopped += OnStopped;

            _fftPosition = 0;
            Array.Fill(_peakDb, PeakFloorDb);
            Array.Fill(_spectrumPeakDb, PeakFloorDb);

            capture.StartRecording();
            _capture = capture;
        }
        catch
        {
            capture?.Dispose();
            _capture = null;
        }
    }

    private void Close()
    {
        if (_capture is not { } capture) return;
        _capture = null;

        capture.DataAvailable -= OnData;
        capture.RecordingStopped -= OnStopped;
        try { capture.Dispose(); } catch { }

        Array.Clear(_levels);
        Array.Clear(_spectrum);
    }

    private void OnStopped(object? sender, StoppedEventArgs e) => _ui.InvokeAsync(async () =>
    {
        if (!ReferenceEquals(sender, _capture)) return;
        Close();

        await Task.Delay(2000);
        if (_wanted && _capture is null) Open();
    });

    private void OnData(object? sender, WaveInEventArgs e)
    {
        WaveFormat format = ((WasapiLoopbackCapture)sender!).WaveFormat;
        int channels = format.Channels;
        int frameBytes = format.BlockAlign;
        bool isFloat = format.BitsPerSample == 32 && format.Encoding != WaveFormatEncoding.Pcm;
        bool isPcm16 = format.BitsPerSample == 16;
        if (!isFloat && !isPcm16) return;

        byte[] buffer = e.Buffer;
        for (int offset = 0; offset + frameBytes <= e.BytesRecorded; offset += frameBytes)
        {
            float sum = 0;
            for (int c = 0; c < channels; c++)
            {
                sum += isFloat
                    ? BitConverter.ToSingle(buffer, offset + c * 4)
                    : BitConverter.ToInt16(buffer, offset + c * 2) / 32768f;
            }

            _fft[_fftPosition].X = sum / channels * _window[_fftPosition];
            _fft[_fftPosition].Y = 0;

            if (++_fftPosition == FftSize)
            {
                _fftPosition = 0;
                Analyze(format.SampleRate);
            }
        }
    }

    private void Analyze(int sampleRate)
    {
        FastFourierTransform.FFT(true, FftBits, _fft);

        Measure(sampleRate, BandEdgesHz, _peakDb, _levels);
        Measure(sampleRate, SpectrumEdgesHz, _spectrumPeakDb, _spectrum);

        Interlocked.Exchange(ref _lastAnalysis, Environment.TickCount64);
    }

    private void Measure(int sampleRate, double[] edgesHz, double[] peakDb, float[] levels)
    {
        for (int band = 0; band < levels.Length; band++)
        {
            int low = Math.Max(1, (int)(edgesHz[band] * FftSize / sampleRate));
            int high = Math.Min(FftSize / 2 - 1, (int)(edgesHz[band + 1] * FftSize / sampleRate));
            if (high < low) high = low;

            float power = 0;
            for (int bin = low; bin <= high; bin++)
            {
                float p = _fft[bin].X * _fft[bin].X + _fft[bin].Y * _fft[bin].Y;
                if (p > power) power = p;
            }

            double db = 10 * Math.Log10(power + 1e-20);
            double peak = Math.Max(Math.Max(db, peakDb[band] - PeakDecayDb), PeakFloorDb);
            peakDb[band] = peak;

            double level = Math.Clamp((db - (peak - WindowDb)) / WindowDb, 0, 1);
            Volatile.Write(ref levels[band], (float)Math.Pow(level, Emphasis));
        }
    }

    public void OnDefaultDeviceChanged(DataFlow flow, Role role, string defaultDeviceId)
    {
        if (flow != DataFlow.Render || role != Role.Multimedia) return;

        _ui.InvokeAsync(() =>
        {
            if (!_wanted) return;
            Close();
            Open();
        });
    }

    public void OnDeviceStateChanged(string deviceId, DeviceState newState) { }
    public void OnDeviceAdded(string pwstrDeviceId) { }
    public void OnDeviceRemoved(string deviceId) { }
    public void OnPropertyValueChanged(string pwstrDeviceId, PropertyKey key) { }
}
