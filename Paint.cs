using System.Windows;
using System.Windows.Media;

namespace DynamicIsland;

// Colours live in resource dictionaries as frozen brushes. WPF freezes any brush a style or template
// touches, so a colour change swaps the brush for a new one instead of editing it in place.
internal static class Paint
{
    public static void Set(ResourceDictionary resources, string key, Color color)
    {
        if (resources[key] is SolidColorBrush current && current.Color == color) return;

        var brush = new SolidColorBrush(color);
        brush.Freeze();
        resources[key] = brush;
    }

    public static void Use(this FrameworkElement element, DependencyProperty property, string key) =>
        element.SetResourceReference(property, key);
}
