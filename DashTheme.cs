using System.Windows.Media;

namespace DynamicIsland;

public sealed record DashTheme(
    Color Body, Color Tile, Color Well, Color Text, Color Dim, Color Faded, Color Accent, Color Ink, Color Bars)
{
    public static DashTheme From(AppSettings settings)
    {
        const IslandStyle style = IslandStyle.Dashboard;
        Color Chosen(string key) => Palette.Get(settings, style, key);

        return new DashTheme(
            Body: Chosen(Palette.Background),
            Tile: Chosen(Palette.Surface),
            Well: Chosen(Palette.Edge),
            Text: Chosen(Palette.Text),
            Dim: Chosen(Palette.Soft),
            Faded: Palette.Blend(settings, style, "#55655F", Palette.Surface, Palette.Soft, 0.5),
            Accent: Chosen(Palette.Accent),
            Ink: Palette.Ink(settings, style, "#0E1513"),
            Bars: Chosen(Palette.Bars));
    }
}
