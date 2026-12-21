using System.Windows.Documents;
using System.Windows.Media;

namespace DynamicIsland;

public partial class MainWindow
{
    private void InitializeColors()
    {
        BarView.Use(TextElement.ForegroundProperty, "HyprTextBrush");
        _settings.ColorsChanged += ApplyColors;
        ApplyColors();
    }

    private void ApplyColors()
    {
        const IslandStyle style = IslandStyle.Classic;

        Color text = Palette.Get(_settings, style, Palette.Text);
        Paint.Set(Resources, "IslandBodyBrush", Palette.Get(_settings, style, Palette.Background));
        Paint.Set(Resources, "IslandTextBrush", text);
        Paint.Set(Resources, "IslandSoftBrush", Palette.Get(_settings, style, Palette.Soft));
        Paint.Set(Resources, "IslandAccentBrush", Palette.Get(_settings, style, Palette.Accent));
        Paint.Set(Resources, "IslandBarsBrush", Palette.Get(_settings, style, Palette.Bars));
        Paint.Set(Resources, "IslandInkBrush", Palette.Ink(_settings, style, "#FFFFFF"));

        Paint.Set(Resources, "IslandDayBrush", Palette.Faint(text, 0.9));
        Paint.Set(Resources, "IslandOtherDayBrush", Palette.Faint(text, 0.25));
        Paint.Set(Resources, "IslandFaintBrush", Palette.Faint(text, 0.07));
        Paint.Set(Resources, "IslandHighlightBrush", Palette.Faint(text, 0.17));
        Paint.Set(Resources, "IslandHoverBrush", Palette.Faint(text, 0.15));
        Paint.Set(Resources, "IslandPressedBrush", Palette.Faint(text, 0.25));
        Paint.Set(Resources, "IslandTrackBrush", Palette.Faint(text, 0.2));

        DashTheme hypr = DashTheme.From(_settings);
        Paint.Set(Resources, "HyprBodyBrush", hypr.Body);
        Paint.Set(Resources, "HyprTextBrush", hypr.Text);
        Paint.Set(Resources, "BarAccentBrush", hypr.Accent);
        Dash.ApplyTheme(hypr);

        Eclipse.ApplyPalette(_settings);
    }
}
