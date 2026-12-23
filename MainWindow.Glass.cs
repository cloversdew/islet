using System;
using System.Collections.Generic;
using System.Windows;

namespace DynamicIsland;

// The Glass look: the body colours turn see-through (see Palette.Body) and a blur layer sits behind
// the island, following its outline as it moves.
public partial class MainWindow
{
    private GlassBackdrop? _glass;

    private void InitializeGlass()
    {
        Loaded += (_, _) => UpdateGlass();
        IsVisibleChanged += (_, _) => UpdateGlass();
        Closed += (_, _) => _glass?.Dispose();
    }

    private void UpdateGlass()
    {
        // The blur can't fade with the island, so it steps aside while a fullscreen rule has the island faded.
        bool show = _settings.Glass && IsVisible && IsLoaded && _hwnd != IntPtr.Zero
            && _fade.Target >= 100 && _fade.Value > 97 && _tuck.Value < 99;
        if (!show)
        {
            _glass?.Hide();
            return;
        }

        List<Int32Rect> boxes = GlassBoxes();
        if (boxes.Count == 0)
        {
            _glass?.Hide();
            return;
        }

        _glass ??= new GlassBackdrop();
        _glass.Show(_hwnd, boxes);
    }

    // One box per solid part of the island, in pixels, measured from the window's top-left corner.
    private List<Int32Rect> GlassBoxes()
    {
        double scale = Screens.Scale;
        double shift = _tuckShift.Y;
        var boxes = new List<Int32Rect>();

        // A box pulled in from every edge that has rounded corners, and never reaching above the screen.
        void Rounded(double x, double y, double width, double height, double topRadius, double bottomRadius)
        {
            double side = GlassBackdrop.Inset(Math.Max(topRadius, bottomRadius));
            GlassBackdrop.Add(boxes, (x + side) * scale, Math.Max(0, y + GlassBackdrop.Inset(topRadius)) * scale,
                (x + width - side) * scale, (y + height - GlassBackdrop.Inset(bottomRadius)) * scale);
        }

        if (IsEclipse)
        {
            Rounded(6, 4 + shift, Width - 12, 30, 12, 12);

            double open = Math.Clamp(_eclipseOpen.Value, 0, 1);
            if (open > 0.3)
            {
                double size = 0.95 + 0.05 * open;
                double width = 480 * size, height = 236 * size;
                Rounded((Width - width) / 2, 40 - 12 * (1 - open) + shift, width, height, 16 * size, 16 * size);
            }
            return boxes;
        }

        // The notch hangs from the top edge: square at the top, rounded at the bottom. The small
        // flares where it meets the edge stay unblurred.
        double w = Math.Max(_w.Value, 80);
        double h = Math.Max(_h.Value, 16);
        double top = Math.Clamp(_top.Value, 0, h / 2);
        double bottom = Math.Clamp(_bottom.Value, 0, Math.Min(h - top, (w - 2 * top) / 2));
        double left = _settings.Position switch
        {
            IslandPosition.Left => EdgeGap,
            IslandPosition.Right => Width - EdgeGap - w,
            _ => (Width - w) / 2,
        };

        Rounded(left + top, shift, w - 2 * top, h, 0, bottom);
        return boxes;
    }
}
