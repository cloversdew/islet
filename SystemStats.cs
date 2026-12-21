using System;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace DynamicIsland;

internal sealed class SystemStats
{
    private ulong _lastIdle;
    private ulong _lastTotal;

    public int CpuPercent { get; private set; }

    public int RamPercent { get; private set; }

    public long DownBytesPerSecond { get; private set; }

    public long UpBytesPerSecond { get; private set; }

    private long _lastReceived;
    private long _lastSent;
    private long _lastNetworkTick;

    private void SampleNetwork()
    {
        long received = 0;
        long sent = 0;
        try
        {
            foreach (NetworkInterface adapter in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (adapter.OperationalStatus != OperationalStatus.Up) continue;
                if (adapter.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;

                IPInterfaceStatistics numbers = adapter.GetIPStatistics();
                received += numbers.BytesReceived;
                sent += numbers.BytesSent;
            }
        }
        catch
        {
            return;
        }

        long now = Environment.TickCount64;
        if (_lastNetworkTick != 0 && now > _lastNetworkTick)
        {
            double seconds = (now - _lastNetworkTick) / 1000.0;
            DownBytesPerSecond = (long)Math.Max(0, (received - _lastReceived) / seconds);
            UpBytesPerSecond = (long)Math.Max(0, (sent - _lastSent) / seconds);
        }

        _lastReceived = received;
        _lastSent = sent;
        _lastNetworkTick = now;
    }

    public void Sample(bool network = false)
    {
        if (network) SampleNetwork();

        if (GetSystemTimes(out ulong idle, out ulong kernel, out ulong user))
        {
            ulong total = kernel + user;
            ulong totalDelta = total - _lastTotal;
            ulong idleDelta = idle - _lastIdle;

            if (_lastTotal != 0 && totalDelta > 0)
                CpuPercent = (int)Math.Clamp(Math.Round(100.0 * (totalDelta - idleDelta) / totalDelta), 0, 100);

            _lastIdle = idle;
            _lastTotal = total;
        }

        var memory = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (GlobalMemoryStatusEx(ref memory)) RamPercent = (int)memory.dwMemoryLoad;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);

    [DllImport("kernel32.dll")]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX status);
}
