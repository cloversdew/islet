using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;

namespace DynamicIsland;

// The blur behind the island when Glass is on. Windows 10 can blur behind a window, but only a whole
// rectangular one: it ignores any outline cut into it. So each solid part of the island gets one empty
// window ("pane") placed right behind it, a little inside its rounded corners. Panes never take the
// mouse or the keyboard.
//
// Following the curve with a stack of thin strips was tried and dropped: on Windows 10 (19045) thin
// panes next to a big one keep showing an old picture when the window under them changes.
//
// Windows' heavier "acrylic" blur (accent state 4) was tried too. It looks better, but on the same
// Windows 10 it goes dark whenever what is under the pane changes, so the plain blur is the one used.
internal sealed class GlassBackdrop : IDisposable
{
    private const string ClassName = "IsletGlassPane";

    private static readonly WindowProc Proc = PaneProc;
    private static bool _registered;

    private readonly List<IntPtr> _panes = new();
    private string _layout = "";
    private int _shown;

    // Puts a pane behind each box. Boxes are in pixels, measured from the island window's top-left corner.
    public void Show(IntPtr island, IReadOnlyList<Int32Rect> boxes)
    {
        if (!GetWindowRect(island, out RECT area)) return;

        var key = new System.Text.StringBuilder();
        key.Append(area.Left).Append(',').Append(area.Top);
        foreach (Int32Rect box in boxes)
            key.Append('|').Append(box.X).Append(',').Append(box.Y).Append(',').Append(box.Width).Append(',').Append(box.Height);

        string wanted = key.ToString();
        if (wanted == _layout) return;
        _layout = wanted;

        while (_panes.Count < boxes.Count) _panes.Add(CreatePane());

        // All panes move in one step, so the blur never shows half-moved.
        IntPtr batch = BeginDeferWindowPos(_panes.Count);
        for (int i = 0; i < _panes.Count && batch != IntPtr.Zero; i++)
        {
            if (i < boxes.Count)
            {
                Int32Rect box = boxes[i];
                batch = DeferWindowPos(batch, _panes[i], island, area.Left + box.X, area.Top + box.Y,
                    box.Width, box.Height, SWP_NOACTIVATE | SWP_SHOWWINDOW);
            }
            else if (i < _shown)
            {
                batch = DeferWindowPos(batch, _panes[i], IntPtr.Zero, 0, 0, 0, 0,
                    SWP_NOACTIVATE | SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_HIDEWINDOW);
            }
        }
        if (batch != IntPtr.Zero) EndDeferWindowPos(batch);
        _shown = boxes.Count;
    }

    public void Hide()
    {
        if (_shown == 0) return;

        for (int i = 0; i < _shown && i < _panes.Count; i++) ShowWindow(_panes[i], SW_HIDE);
        _shown = 0;
        _layout = "";
    }

    public void Dispose()
    {
        foreach (IntPtr pane in _panes) DestroyWindow(pane);
        _panes.Clear();
        _shown = 0;
        _layout = "";
    }

    // How far a pane is pulled in from an edge whose corners are rounded with this radius. A square
    // pane behind a rounded shape either pokes out at the corners or leaves a rim unblurred; this
    // splits the difference, a few pixels each way.
    public static double Inset(double radius) => radius * 0.15;

    // Adds the box, in whole pixels, if there is anything left of it.
    public static void Add(List<Int32Rect> boxes, double left, double top, double right, double bottom)
    {
        int l = (int)Math.Ceiling(left), t = (int)Math.Ceiling(top), r = (int)Math.Floor(right), b = (int)Math.Floor(bottom);
        if (r - l >= 8 && b - t >= 4) boxes.Add(new Int32Rect(l, t, r - l, b - t));
    }

    private static IntPtr CreatePane()
    {
        IntPtr module = GetModuleHandle(null);
        if (!_registered)
        {
            var type = new WNDCLASSEX
            {
                cbSize = Marshal.SizeOf<WNDCLASSEX>(),
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(Proc),
                hInstance = module,
                // Painted with nothing but zeroes, so the blur is the only thing a pane shows.
                hbrBackground = GetStockObject(BLACK_BRUSH),
                lpszClassName = ClassName,
            };
            RegisterClassEx(ref type);
            _registered = true;
        }

        // Layered and click-through, so a click that lands on a pane falls to whatever is underneath.
        IntPtr pane = CreateWindowEx(
            WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST | WS_EX_LAYERED | WS_EX_TRANSPARENT,
            ClassName, "Islet glass", WS_POPUP, 0, 0, 1, 1, IntPtr.Zero, IntPtr.Zero, module, IntPtr.Zero);
        SetLayeredWindowAttributes(pane, 0, 255, LWA_ALPHA);

        // Marks the whole pane as see-through glass.
        var sheet = new MARGINS { Left = -1, Right = -1, Top = -1, Bottom = -1 };
        DwmExtendFrameIntoClientArea(pane, ref sheet);

        var accent = new AccentPolicy { AccentState = ACCENT_ENABLE_BLURBEHIND };
        int size = Marshal.SizeOf<AccentPolicy>();
        IntPtr memory = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.StructureToPtr(accent, memory, false);
            var data = new CompositionData { Attribute = WCA_ACCENT_POLICY, Data = memory, Size = size };
            SetWindowCompositionAttribute(pane, ref data);
        }
        finally
        {
            Marshal.FreeHGlobal(memory);
        }

        return pane;
    }

    private static IntPtr PaneProc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam) =>
        message == WM_NCHITTEST ? (IntPtr)HTTRANSPARENT : DefWindowProc(hwnd, message, wParam, lParam);

    private delegate IntPtr WindowProc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);

    private const uint WS_POPUP = 0x80000000;
    private const int WS_EX_TOPMOST = 0x00000008;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const int WS_EX_LAYERED = 0x00080000;
    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const uint LWA_ALPHA = 2;
    private const uint WM_NCHITTEST = 0x0084;
    private const int HTTRANSPARENT = -1;
    private const int BLACK_BRUSH = 4;
    private const int WCA_ACCENT_POLICY = 19;
    private const int ACCENT_ENABLE_BLURBEHIND = 3;
    private const int SW_HIDE = 0;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOZORDER = 0x0004;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_SHOWWINDOW = 0x0040;
    private const uint SWP_HIDEWINDOW = 0x0080;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WNDCLASSEX
    {
        public int cbSize;
        public int style;
        public IntPtr lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        public string? lpszMenuName;
        public string lpszClassName;
        public IntPtr hIconSm;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AccentPolicy
    {
        public int AccentState;
        public int AccentFlags;
        public int GradientColor;
        public int AnimationId;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CompositionData
    {
        public int Attribute;
        public IntPtr Data;
        public int Size;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MARGINS
    {
        public int Left;
        public int Right;
        public int Top;
        public int Bottom;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmExtendFrameIntoClientArea(IntPtr window, ref MARGINS margins);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern ushort RegisterClassEx(ref WNDCLASSEX type);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWindowEx(int exStyle, string className, string title, uint style,
        int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);

    [DllImport("user32.dll")]
    private static extern bool SetLayeredWindowAttributes(IntPtr window, uint key, byte alpha, uint flags);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(IntPtr window);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr DefWindowProc(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? name);

    [DllImport("user32.dll")]
    private static extern int SetWindowCompositionAttribute(IntPtr window, ref CompositionData data);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr window, out RECT area);

    [DllImport("user32.dll")]
    private static extern IntPtr BeginDeferWindowPos(int count);

    [DllImport("user32.dll")]
    private static extern IntPtr DeferWindowPos(IntPtr batch, IntPtr window, IntPtr after,
        int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern bool EndDeferWindowPos(IntPtr batch);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr window, int command);

    [DllImport("gdi32.dll")]
    private static extern IntPtr GetStockObject(int index);
}
