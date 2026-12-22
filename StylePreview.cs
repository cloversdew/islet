using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace DynamicIsland;

// The small drawings on the style cards in Settings, painted in each style's own colours.
internal static class StylePreview
{
    private const double Width = 184;
    private const double Height = 104;

    private static readonly Brush Desktop = MakeDesktop();

    public static Canvas Build(AppSettings settings, IslandStyle style)
    {
        var canvas = new Canvas
        {
            Width = Width,
            Height = Height,
            Background = Desktop,
            Clip = new RectangleGeometry(new Rect(0, 0, Width, Height), 9, 9),
            IsHitTestVisible = false,
        };

        Color Of(string key) => Palette.Get(settings, style, key);
        Color body = Of(Palette.Background);
        Color text = Of(Palette.Text);
        Color soft = Of(Palette.Soft);
        Color accent = Of(Palette.Accent);
        Color bars = Of(Palette.Bars);

        switch (style)
        {
            case IslandStyle.Dashboard:
                DrawHypr(canvas, body, Of(Palette.Surface), Of(Palette.Edge), text, soft, accent, bars);
                break;
            case IslandStyle.Eclipse:
                DrawEclipse(canvas, body, Of(Palette.Surface), Of(Palette.Edge), text, soft, accent,
                    Of(Palette.Playing), bars);
                break;
            default:
                DrawMidnight(canvas, body, text, soft, accent, bars);
                break;
        }

        return canvas;
    }

    private static void DrawMidnight(Canvas c, Color body, Color text, Color soft, Color accent, Color bars)
    {
        Box(c, 38, -14, 108, 76, 14, body);

        Box(c, 68, 7, 48, 9, 4.5, Palette.Faint(text, 0.1));
        Box(c, 69, 8, 20, 7, 3.5, Palette.Faint(text, 0.2));

        Box(c, 48, 23, 18, 18, 5, accent);
        Box(c, 72, 25, 40, 5, 2.5, text);
        Box(c, 72, 34, 26, 4, 2, soft);

        double[] heights = { 6, 11, 8, 12 };
        for (int i = 0; i < heights.Length; i++)
            Box(c, 120 + i * 4.5, 38 - heights[i], 2.5, heights[i], 1.25, bars);

        Box(c, 48, 49, 88, 2.5, 1.25, Palette.Faint(text, 0.2));
        Box(c, 48, 49, 56, 2.5, 1.25, text);
    }

    private static void DrawHypr(Canvas c, Color body, Color tile, Color well, Color text, Color soft,
        Color accent, Color bars)
    {
        Box(c, 12, -14, 160, 94, 14, body);

        Box(c, 18, 6, 50, 20, 5, tile);
        Box(c, 72, 6, 44, 20, 5, tile);
        Box(c, 120, 6, 46, 42, 5, tile);
        Box(c, 18, 30, 98, 18, 5, tile);
        Box(c, 18, 52, 50, 22, 5, tile);
        Box(c, 72, 52, 44, 22, 5, tile);
        Box(c, 120, 52, 46, 22, 5, tile);

        // profile
        Box(c, 22, 10, 12, 12, 6, well);
        Box(c, 38, 11, 22, 4, 2, text);
        Box(c, 38, 18, 4, 4, 2, accent);
        Box(c, 45, 18.5, 14, 3, 1.5, soft);

        // clock
        Box(c, 77, 10, 22, 6, 2, text);
        Box(c, 77, 19, 30, 3, 1.5, soft);

        // calendar
        Box(c, 125, 10, 20, 3.5, 1.75, text);
        for (int row = 0; row < 4; row++)
        {
            for (int column = 0; column < 5; column++)
            {
                bool today = row == 2 && column == 1;
                Box(c, 125.5 + column * 7.5, 18 + row * 7, today ? 5 : 3.5, today ? 5 : 3.5, today ? 2.5 : 1.75,
                    today ? accent : soft);
            }
        }

        // now playing
        Box(c, 22, 33, 12, 12, 3, well);
        Box(c, 38, 34, 30, 4, 2, text);
        double[] heights = { 4, 7, 5, 8 };
        for (int i = 0; i < heights.Length; i++)
            Box(c, 96 + i * 4, 42 - heights[i], 2.5, heights[i], 1.25, bars);
        Box(c, 38, 42, 52, 2, 1, well);
        Box(c, 38, 42, 34, 2, 1, accent);

        // weather
        Box(c, 23, 57, 18, 6, 2, text);
        Box(c, 23, 67, 34, 3, 1.5, soft);

        // system
        Box(c, 77, 59, 34, 3, 1.5, well);
        Box(c, 77, 59, 9, 3, 1.5, accent);
        Box(c, 77, 66, 34, 3, 1.5, well);
        Box(c, 77, 66, 20, 3, 1.5, accent);

        // timer
        Box(c, 125, 57, 24, 7, 2, text);
        Box(c, 125, 68, 14, 3, 1.5, soft);
    }

    private static void DrawEclipse(Canvas c, Color body, Color pill, Color edge, Color text, Color soft,
        Color accent, Color playing, Color bars)
    {
        Box(c, -4, -4, 192, 17, 0, body);
        Box(c, 0, 13, Width, 1, 0, edge);

        Box(c, 6, 3.5, 16, 6, 3, pill);
        Box(c, 42, 3.5, 44, 6, 3, pill, playing);
        Box(c, 46, 5.5, 26, 2, 1, playing);
        Box(c, 90, 3.5, 18, 6, 3, pill);
        Box(c, 112, 3.5, 24, 6, 3, pill);
        Box(c, 140, 3.5, 14, 6, 3, pill);
        Box(c, 162, 3.5, 16, 6, 3, pill);

        Box(c, 42, 18, 100, 66, 9, body, edge);

        for (int i = 0; i < 5; i++)
            Box(c, 47, 23 + i * 11.5, 9.5, 9.5, 3, i == 0 ? accent : pill);

        Box(c, 62, 23, 17, 17, 4.5, soft);
        Box(c, 84, 25, 36, 4.5, 2.25, text);
        Box(c, 84, 33.5, 24, 3.5, 1.75, soft);

        double[] heights = { 9, 5, 12, 7, 10, 13, 6, 14, 8, 11, 12, 7 };
        for (int i = 0; i < heights.Length; i++)
            Box(c, 62 + i * 6.2, 66 - heights[i], 5, heights[i], 1, bars);

        Box(c, 62, 73, 74, 2.5, 1.25, pill);
        Box(c, 62, 73, 50, 2.5, 1.25, accent);
    }

    private static void Box(Canvas canvas, double x, double y, double width, double height, double radius,
        Color fill, Color? outline = null)
    {
        var shape = new Rectangle
        {
            Width = width,
            Height = height,
            RadiusX = radius,
            RadiusY = radius,
            Fill = Frozen(fill),
        };

        if (outline is { } line)
        {
            shape.Stroke = Frozen(line);
            shape.StrokeThickness = 1;
        }

        Canvas.SetLeft(shape, x);
        Canvas.SetTop(shape, y);
        canvas.Children.Add(shape);
    }

    private static SolidColorBrush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static Brush MakeDesktop()
    {
        var brush = new LinearGradientBrush(
            Color.FromRgb(0x4A, 0x3D, 0x8A), Color.FromRgb(0x1E, 0x15, 0x3C), new Point(0.3, 0), new Point(0.7, 1));
        brush.Freeze();
        return brush;
    }
}
