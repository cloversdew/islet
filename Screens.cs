using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;

namespace DynamicIsland;

// One connected screen. Bounds are in pixels, as Windows reports them to this app.
internal sealed record ScreenInfo(IntPtr Handle, string Device, Int32Rect Bounds, bool Primary)
{
    // "\\.\DISPLAY2" becomes "Screen 2".
    public string Label
    {
        get
        {
            string digits = new(Device.Reverse().TakeWhile(char.IsDigit).Reverse().ToArray());
            string name = digits.Length > 0 ? "Screen " + digits : "Screen";
            return Primary ? name + " (main)" : name;
        }
    }
}

internal static class Screens
{
    // Pixels per WPF unit.
    public static double Scale
    {
        get
        {
            double units = SystemParameters.PrimaryScreenWidth;
            return units > 0 ? GetSystemMetrics(SM_CXSCREEN) / units : 1;
        }
    }

    public static List<ScreenInfo> All()
    {
        var found = new List<ScreenInfo>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr monitor, IntPtr dc, ref RECT area, IntPtr data) =>
        {
            var info = new MONITORINFOEX { cbSize = Marshal.SizeOf<MONITORINFOEX>() };
            if (GetMonitorInfo(monitor, ref info))
            {
                RECT r = info.rcMonitor;
                found.Add(new ScreenInfo(
                    monitor,
                    info.szDevice,
                    new Int32Rect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top),
                    (info.dwFlags & MONITORINFOF_PRIMARY) != 0));
            }
            return true;
        }, IntPtr.Zero);

        if (found.Count == 0)
        {
            found.Add(new ScreenInfo(IntPtr.Zero, "", new Int32Rect(0, 0,
                GetSystemMetrics(SM_CXSCREEN), GetSystemMetrics(SM_CYSCREEN)), true));
        }

        return found.OrderByDescending(s => s.Primary).ThenBy(s => s.Device, StringComparer.Ordinal).ToList();
    }

    // The screen with that device name, or the main screen when it is not connected.
    public static ScreenInfo Find(string? device)
    {
        List<ScreenInfo> all = All();
        return all.FirstOrDefault(s => device is { Length: > 0 } && s.Device == device)
            ?? all.FirstOrDefault(s => s.Primary)
            ?? all[0];
    }

    // The window in front, when it covers that whole screen the way a game or a fullscreen video
    // does; otherwise zero. While one of Islet's own windows is in front (its menu, Settings), the
    // answer stays "previous" for as long as that window is still there and still fullscreen.
    public static IntPtr FullscreenInFront(ScreenInfo screen, IntPtr previous)
    {
        IntPtr window = GetForegroundWindow();
        if (window != IntPtr.Zero)
        {
            GetWindowThreadProcessId(window, out uint process);
            if (process == (uint)Environment.ProcessId) window = previous;
        }

        return window != IntPtr.Zero && IsFullscreen(window, screen) ? window : IntPtr.Zero;
    }

    private static bool IsFullscreen(IntPtr window, ScreenInfo screen)
    {
        if (!IsWindow(window) || !IsWindowVisible(window) || IsIconic(window)) return false;

        var name = new StringBuilder(64);
        GetClassName(window, name, name.Capacity);
        if (name.ToString() is "Progman" or "WorkerW" or "Shell_TrayWnd") return false;

        if (screen.Handle != IntPtr.Zero && MonitorFromWindow(window, MONITOR_DEFAULTTONEAREST) != screen.Handle)
            return false;
        if (!GetWindowRect(window, out RECT r)) return false;

        Int32Rect b = screen.Bounds;
        int right = b.X + b.Width, bottom = b.Y + b.Height;
        bool covers = r.Left <= b.X && r.Top <= b.Y && r.Right >= right && r.Bottom >= bottom;
        if (!covers) return false;

        // A maximized window with the taskbar set to hide itself also covers the screen, but it
        // overhangs the edges and keeps its title bar. A fullscreen one fits exactly or has no title bar.
        bool exact = r.Left == b.X && r.Top == b.Y && r.Right == right && r.Bottom == bottom;
        bool titled = (GetWindowLong(window, GWL_STYLE) & WS_CAPTION) == WS_CAPTION;
        return exact || !titled;
    }

    public static Point Cursor()
    {
        GetCursorPos(out POINT p);
        return new Point(p.X, p.Y);
    }

    private const int SM_CXSCREEN = 0;
    private const int SM_CYSCREEN = 1;
    private const int MONITORINFOF_PRIMARY = 1;
    private const int MONITOR_DEFAULTTONEAREST = 2;
    private const int GWL_STYLE = -16;
    private const int WS_CAPTION = 0x00C00000;

    private delegate bool MonitorEnumProc(IntPtr monitor, IntPtr dc, ref RECT area, IntPtr data);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MONITORINFOEX
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public int dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szDevice;
    }

    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorEnumProc callback, IntPtr data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFOEX info);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr window, int flags);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr window);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr window);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr window);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr window, StringBuilder name, int capacity);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr window, out RECT area);

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr window, int index);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT point);
}
