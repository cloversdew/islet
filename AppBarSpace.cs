using System;
using System.Runtime.InteropServices;

namespace DynamicIsland;

internal sealed class AppBarSpace
{
    private const uint ABM_NEW = 0;
    private const uint ABM_REMOVE = 1;
    private const uint ABM_QUERYPOS = 2;
    private const uint ABM_SETPOS = 3;
    private const uint ABE_TOP = 1;
    private const int ABN_POSCHANGED = 1;
    private const int ABN_FULLSCREENAPP = 2;

    private readonly uint _callback = RegisterWindowMessage("Islet.AppBar");
    private IntPtr _hwnd;
    private int _height;
    private System.Windows.Int32Rect _screen;
    private bool _placing;

    public bool Reserved { get; private set; }

    public int TopPixels { get; private set; }

    public event Action<bool>? FullscreenChanged;

    public event Action? Moved;

    // screen is the whole screen the bar sits on, in pixels.
    public void Reserve(IntPtr hwnd, int heightPixels, System.Windows.Int32Rect screen)
    {
        if (hwnd == IntPtr.Zero) return;
        if (Reserved && (hwnd != _hwnd)) Release();

        _hwnd = hwnd;
        _height = heightPixels;
        _screen = screen;

        if (!Reserved)
        {
            APPBARDATA data = NewData();
            data.uCallbackMessage = _callback;
            if (SHAppBarMessage(ABM_NEW, ref data) == UIntPtr.Zero) return;
            Reserved = true;
        }

        Place();
    }

    public void Release()
    {
        if (!Reserved) return;

        APPBARDATA data = NewData();
        SHAppBarMessage(ABM_REMOVE, ref data);
        Reserved = false;
        TopPixels = 0;
    }

    public IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if ((uint)msg != _callback || !Reserved) return IntPtr.Zero;

        handled = true;
        switch (wParam.ToInt32())
        {
            case ABN_POSCHANGED:
                if (!_placing)
                {
                    Place();
                    Moved?.Invoke();
                }
                break;
            case ABN_FULLSCREENAPP:
                FullscreenChanged?.Invoke(lParam != IntPtr.Zero);
                break;
        }

        return IntPtr.Zero;
    }

    private void Place()
    {
        _placing = true;
        try
        {
            APPBARDATA data = NewData();
            data.uEdge = ABE_TOP;
            data.rc = new RECT
            {
                Left = _screen.X,
                Top = _screen.Y,
                Right = _screen.X + _screen.Width,
                Bottom = _screen.Y + _height,
            };
            SHAppBarMessage(ABM_QUERYPOS, ref data);

            data.rc.Bottom = data.rc.Top + _height;
            SHAppBarMessage(ABM_SETPOS, ref data);
            TopPixels = data.rc.Top;
        }
        finally
        {
            _placing = false;
        }
    }

    private APPBARDATA NewData() => new()
    {
        cbSize = Marshal.SizeOf<APPBARDATA>(),
        hWnd = _hwnd,
    };

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct APPBARDATA
    {
        public int cbSize;
        public IntPtr hWnd;
        public uint uCallbackMessage;
        public uint uEdge;
        public RECT rc;
        public IntPtr lParam;
    }

    [DllImport("shell32.dll")]
    private static extern UIntPtr SHAppBarMessage(uint message, ref APPBARDATA data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string name);
}
