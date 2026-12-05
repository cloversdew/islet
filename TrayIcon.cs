using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;

namespace DynamicIsland;

internal sealed class TrayIcon : IDisposable
{
    private const int CallbackMessage = 0x8001;
    private const int IconId = 1;

    private static readonly int TaskbarCreated = RegisterWindowMessage("TaskbarCreated");
    private static readonly int ShowSettingsMessage = RegisterWindowMessage("Islet.ShowSettings");

    private readonly HwndSource _window;
    private readonly IntPtr _icon;
    private readonly string _tooltip;
    private IntPtr _previousForeground;
    private bool _disposed;

    public event Action? Clicked;
    public event Action? MenuRequested;
    public event Action? SettingsRequested;

    public TrayIcon(string tooltip)
    {
        _tooltip = tooltip;
        _icon = LoadIcon();

        _window = new HwndSource(new HwndSourceParameters("Islet tray")
        {
            Width = 0,
            Height = 0,
            WindowStyle = unchecked((int)WS_POPUP),
            ExtendedWindowStyle = WS_EX_TOOLWINDOW,
        });
        _window.AddHook(WndProc);

        Add();
    }

    public static void AskRunningCopyToShowSettings()
    {
        AllowSetForegroundWindow(ASFW_ANY);
        PostMessage(HWND_BROADCAST, ShowSettingsMessage, IntPtr.Zero, IntPtr.Zero);
    }

    public void Open(ContextMenu menu)
    {
        IntPtr foreground = GetForegroundWindow();
        if (foreground != _window.Handle) _previousForeground = foreground;

        SetForegroundWindow(_window.Handle);
        menu.IsOpen = true;
    }

    public void MenuClosed()
    {
        _window.Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            if (_previousForeground != IntPtr.Zero && GetForegroundWindow() == _window.Handle)
                SetForegroundWindow(_previousForeground);
            _previousForeground = IntPtr.Zero;
        });
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        NOTIFYICONDATA data = NewData();
        Shell_NotifyIcon(NIM_DELETE, ref data);
        _window.RemoveHook(WndProc);
        _window.Dispose();
        if (_icon != IntPtr.Zero) DestroyIcon(_icon);
    }

    private void Add()
    {
        NOTIFYICONDATA data = NewData();
        data.uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP;
        data.uCallbackMessage = CallbackMessage;
        data.hIcon = _icon;
        data.szTip = _tooltip;
        Shell_NotifyIcon(NIM_ADD, ref data);
    }

    private NOTIFYICONDATA NewData() => new()
    {
        cbSize = Marshal.SizeOf<NOTIFYICONDATA>(),
        hWnd = _window.Handle,
        uID = IconId,
        szTip = "",
        szInfo = "",
        szInfoTitle = "",
    };

    private IntPtr WndProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == CallbackMessage)
        {
            int mouse = (int)(lParam.ToInt64() & 0xFFFF);
            if (mouse == WM_LBUTTONUP) Raise(Clicked);
            else if (mouse == WM_RBUTTONUP || mouse == WM_CONTEXTMENU) Raise(MenuRequested);
            handled = true;
        }
        else if (message == TaskbarCreated)
        {
            Add();
        }
        else if (message == ShowSettingsMessage)
        {
            Raise(SettingsRequested);
        }

        return IntPtr.Zero;
    }

    private void Raise(Action? handler)
    {
        if (handler is not null) _window.Dispatcher.BeginInvoke(DispatcherPriority.Normal, handler);
    }

    private static IntPtr LoadIcon()
    {
        try
        {
            var resource = Application.GetResourceStream(new Uri("pack://application:,,,/islet.ico"));
            using var buffer = new MemoryStream();
            resource.Stream.CopyTo(buffer);
            byte[] file = buffer.ToArray();

            int wanted = GetSystemMetrics(SM_CXSMICON);
            int count = BitConverter.ToUInt16(file, 4);
            int bestSize = 0, bestOffset = 0, bestLength = 0;

            for (int i = 0; i < count; i++)
            {
                int entry = 6 + i * 16;
                int size = file[entry] == 0 ? 256 : file[entry];
                bool better = bestSize == 0
                    || (bestSize < wanted && size > bestSize)
                    || (size >= wanted && size < bestSize);
                if (!better) continue;

                bestSize = size;
                bestLength = BitConverter.ToInt32(file, entry + 8);
                bestOffset = BitConverter.ToInt32(file, entry + 12);
            }

            byte[] image = new byte[bestLength];
            Array.Copy(file, bestOffset, image, 0, bestLength);
            IntPtr icon = CreateIconFromResourceEx(image, bestLength, true, 0x00030000, wanted, wanted, 0);
            if (icon != IntPtr.Zero) return icon;
        }
        catch
        {
        }

        return LoadIconW(IntPtr.Zero, (IntPtr)IDI_APPLICATION);
    }

    private const uint WS_POPUP = 0x80000000;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WM_LBUTTONUP = 0x0202;
    private const int WM_RBUTTONUP = 0x0205;
    private const int WM_CONTEXTMENU = 0x007B;
    private const int NIM_ADD = 0;
    private const int NIM_DELETE = 2;
    private const int NIF_MESSAGE = 1;
    private const int NIF_ICON = 2;
    private const int NIF_TIP = 4;
    private const int SM_CXSMICON = 49;
    private const int IDI_APPLICATION = 32512;
    private const int ASFW_ANY = -1;
    private static readonly IntPtr HWND_BROADCAST = (IntPtr)0xFFFF;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATA
    {
        public int cbSize;
        public IntPtr hWnd;
        public int uID;
        public int uFlags;
        public int uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
        public int dwState;
        public int dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
        public int uVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
        public int dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIcon(int message, ref NOTIFYICONDATA data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int RegisterWindowMessage(string name);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int processId);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    [DllImport("user32.dll")]
    private static extern IntPtr CreateIconFromResourceEx(byte[] bits, int size, bool icon, int version, int width, int height, int flags);

    [DllImport("user32.dll")]
    private static extern IntPtr LoadIconW(IntPtr instance, IntPtr name);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr icon);
}
