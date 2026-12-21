using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DynamicIsland;

public partial class ColorPicker : UserControl
{
    private readonly SolidColorBrush _hueBrush = new();

    private double _hue;
    private double _saturation;
    private double _value = 1;

    public ColorPicker()
    {
        InitializeComponent();
        HueFill.Background = _hueBrush;
        HueThumbFill.Fill = _hueBrush;
        Show();
    }

    public event Action<Color>? ColorChanged;
    public event Action? Committed;

    public Color Color
    {
        get => FromHsv(_hue, _saturation, _value);
        set
        {
            if (value == Color) return;

            ToHsv(value, out double hue, out _saturation, out _value);
            // Greys have no hue of their own, so keep the one the strip is already on.
            if (_saturation > 0 && _value > 0) _hue = hue;
            Show();
        }
    }

    private void Show()
    {
        _hueBrush.Color = FromHsv(_hue, 1, 1);

        Canvas.SetLeft(SquareThumb, _saturation * Square.ActualWidth - SquareThumb.Width / 2);
        Canvas.SetTop(SquareThumb, (1 - _value) * Square.ActualHeight - SquareThumb.Height / 2);
        Canvas.SetLeft(HueThumb, _hue / 360 * HueStrip.ActualWidth - HueThumb.Width / 2);
    }

    private void OnSized(object sender, SizeChangedEventArgs e) => Show();

    private void OnSquareDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        Square.CaptureMouse();
        PickFromSquare(e.GetPosition(Square));
    }

    private void OnSquareMove(object sender, MouseEventArgs e)
    {
        if (Square.IsMouseCaptured) PickFromSquare(e.GetPosition(Square));
    }

    private void OnHueDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        HueStrip.CaptureMouse();
        PickFromStrip(e.GetPosition(HueStrip));
    }

    private void OnHueMove(object sender, MouseEventArgs e)
    {
        if (HueStrip.IsMouseCaptured) PickFromStrip(e.GetPosition(HueStrip));
    }

    private void OnDragEnd(object sender, MouseButtonEventArgs e)
    {
        var area = (UIElement)sender;
        if (!area.IsMouseCaptured) return;

        e.Handled = true;
        area.ReleaseMouseCapture();
        Committed?.Invoke();
    }

    private void PickFromSquare(Point at)
    {
        if (Square.ActualWidth < 1 || Square.ActualHeight < 1) return;

        _saturation = Math.Clamp(at.X / Square.ActualWidth, 0, 1);
        _value = 1 - Math.Clamp(at.Y / Square.ActualHeight, 0, 1);
        Show();
        ColorChanged?.Invoke(Color);
    }

    private void PickFromStrip(Point at)
    {
        if (HueStrip.ActualWidth < 1) return;

        _hue = Math.Clamp(at.X / HueStrip.ActualWidth, 0, 1) * 360;
        Show();
        ColorChanged?.Invoke(Color);
    }

    private static Color FromHsv(double hue, double saturation, double value)
    {
        double sector = hue % 360 / 60;
        double chroma = value * saturation;
        double middle = chroma * (1 - Math.Abs(sector % 2 - 1));
        double floor = value - chroma;

        (double r, double g, double b) = (int)sector switch
        {
            0 => (chroma, middle, 0.0),
            1 => (middle, chroma, 0.0),
            2 => (0.0, chroma, middle),
            3 => (0.0, middle, chroma),
            4 => (middle, 0.0, chroma),
            _ => (chroma, 0.0, middle),
        };

        static byte Channel(double amount) => (byte)Math.Round(Math.Clamp(amount, 0, 1) * 255);
        return Color.FromRgb(Channel(r + floor), Channel(g + floor), Channel(b + floor));
    }

    private static void ToHsv(Color color, out double hue, out double saturation, out double value)
    {
        double r = color.R / 255.0, g = color.G / 255.0, b = color.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        double chroma = max - min;

        hue = chroma == 0 ? 0
            : max == r ? 60 * (((g - b) / chroma + 6) % 6)
            : max == g ? 60 * ((b - r) / chroma + 2)
            : 60 * ((r - g) / chroma + 4);
        saturation = max == 0 ? 0 : chroma / max;
        value = max;
    }
}
