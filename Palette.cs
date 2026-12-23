using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Media;

namespace DynamicIsland;

public sealed record ColorSlot(string Key, string Label, string Note, string Default, string? Follows = null);

public sealed record ColorPreset(string Name, IReadOnlyDictionary<string, string> Colors);

public static class Palette
{
    public const string Background = "Background";
    public const string Surface = "Surface";
    public const string Edge = "Edge";
    public const string Text = "Text";
    public const string Soft = "Soft";
    public const string Accent = "Accent";
    public const string Playing = "Playing";
    public const string Bars = "Bars";

    private static readonly ColorSlot[] Midnight =
    {
        new(Background, "Island", "The island itself", "#000000"),
        new(Text, "Text", "Titles, numbers, buttons and the progress line", "#FFFFFF"),
        new(Soft, "Soft text", "Artist, dates and other quieter text", "#999999"),
        new(Accent, "Accent", "Today in the calendar", "#FF7A9C"),
        new(Bars, "Sound bars", "The bars that move with the music", "#FF7A9C", Follows: Accent),
    };

    private static readonly ColorSlot[] Hypr =
    {
        new(Background, "Background", "The bar and the space between tiles", "#0E1513"),
        new(Surface, "Tiles", "Each tile on the dashboard", "#17201D"),
        new(Edge, "Insets", "Meter tracks, the progress track and empty cover art", "#26332F"),
        new(Text, "Text", "Names, the clock and other main text", "#E6F0EC"),
        new(Soft, "Soft text", "Labels and quieter text", "#8FA39B"),
        new(Accent, "Accent", "Icons, meters, today in the calendar and the online dot", "#A6F4D0"),
        new(Bars, "Sound bars", "The bars that move with the music", "#A6F4D0", Follows: Accent),
    };

    private static readonly ColorSlot[] Eclipse =
    {
        new(Background, "Background", "The bar and the drop-down card", "#17162B"),
        new(Surface, "Pills", "Each pill on the bar and the buttons in the card", "#262545"),
        new(Edge, "Outline", "The thin line around the bar and the card", "#302F55"),
        new(Text, "Text", "Main text", "#E4E3F7"),
        new(Soft, "Soft text", "Icons, labels and quieter text", "#9C9AC4"),
        new(Accent, "Accent", "The open section, meters, the progress line and today", "#B7B4FF"),
        new(Playing, "Now playing", "The song pill, its outline and the online dot", "#7EE2A0"),
        new(Bars, "Sound bars", "The bars that move with the music", "#B7B4FF", Follows: Accent),
    };

    public static readonly IReadOnlyList<ColorPreset> Presets = new[]
    {
        Preset("Mocha", "#1E1E2E", "#313244", "#45475A", "#CDD6F4", "#A6ADC8", "#CBA6F7", "#A6E3A1"),
        Preset("Nord", "#2E3440", "#3B4252", "#4C566A", "#ECEFF4", "#AEB7C7", "#88C0D0", "#A3BE8C"),
        Preset("Gruvbox", "#282828", "#3C3836", "#504945", "#EBDBB2", "#A89984", "#FABD2F", "#B8BB26"),
        Preset("Rosé", "#191724", "#26233A", "#403D52", "#E0DEF4", "#908CAA", "#EBBCBA", "#9CCFD8"),
        Preset("Tokyo", "#1A1B26", "#24283B", "#414868", "#C0CAF5", "#7F88B5", "#7AA2F7", "#9ECE6A"),
        Preset("Paper", "#F2EEE6", "#E4DED2", "#D0C8B8", "#2A2824", "#7A746A", "#C4532F", "#3E8E5A"),
    };

    private static ColorPreset Preset(string name, string background, string surface, string edge,
        string text, string soft, string accent, string playing) =>
        new(name, new Dictionary<string, string>
        {
            [Background] = background,
            [Surface] = surface,
            [Edge] = edge,
            [Text] = text,
            [Soft] = soft,
            [Accent] = accent,
            [Playing] = playing,
        });

    public static IReadOnlyList<ColorSlot> SlotsFor(IslandStyle style) => style switch
    {
        IslandStyle.Dashboard => Hypr,
        IslandStyle.Eclipse => Eclipse,
        _ => Midnight,
    };

    private static ColorSlot? Slot(IslandStyle style, string key) =>
        SlotsFor(style).FirstOrDefault(slot => slot.Key == key);

    private static Dictionary<string, string>? Chosen(AppSettings settings, IslandStyle style) =>
        settings.Colors.TryGetValue(style.ToString(), out Dictionary<string, string>? chosen) ? chosen : null;

    public static bool IsSet(AppSettings settings, IslandStyle style, string key) =>
        Chosen(settings, style) is { } chosen && chosen.TryGetValue(key, out string? hex) && TryParse(hex, out _);

    public static bool IsCustom(AppSettings settings, IslandStyle style, params string[] keys)
    {
        foreach (string key in keys)
        {
            if (IsSet(settings, style, key)) return true;
            if (Slot(style, key)?.Follows is { } parent && IsCustom(settings, style, parent)) return true;
        }
        return false;
    }

    public static Color Get(AppSettings settings, IslandStyle style, string key)
    {
        if (Chosen(settings, style) is { } chosen
            && chosen.TryGetValue(key, out string? hex) && TryParse(hex, out Color color))
        {
            return color;
        }

        ColorSlot? slot = Slot(style, key);
        if (slot is null) return Colors.Magenta;
        return slot.Follows is { } parent ? Get(settings, style, parent) : Parse(slot.Default);
    }

    public static void Set(AppSettings settings, IslandStyle style, string key, Color color)
    {
        if (!settings.Colors.TryGetValue(style.ToString(), out Dictionary<string, string>? chosen))
            settings.Colors[style.ToString()] = chosen = new Dictionary<string, string>();
        chosen[key] = Hex(color);
    }

    public static void Clear(AppSettings settings, IslandStyle style, string key) =>
        Chosen(settings, style)?.Remove(key);

    public static void Reset(AppSettings settings, IslandStyle style) =>
        settings.Colors.Remove(style.ToString());

    public static void Apply(AppSettings settings, IslandStyle style, ColorPreset preset)
    {
        Reset(settings, style);
        foreach (ColorSlot slot in SlotsFor(style))
        {
            if (preset.Colors.TryGetValue(slot.Key, out string? hex)) Set(settings, style, slot.Key, Parse(hex));
        }
    }

    public static Color Blend(AppSettings settings, IslandStyle style, string literal, string from, string to, double amount) =>
        IsCustom(settings, style, from, to)
            ? Mix(Get(settings, style, from), Get(settings, style, to), amount)
            : Parse(literal);

    public static Color Ink(AppSettings settings, IslandStyle style, string literal)
    {
        if (!IsCustom(settings, style, Accent, Background, Text)) return Parse(literal);

        Color accent = Get(settings, style, Accent);
        Color background = Get(settings, style, Background);
        Color text = Get(settings, style, Text);
        return Contrast(accent, background) >= Contrast(accent, text) ? background : text;
    }

    public static Color Mix(Color from, Color to, double amount)
    {
        static byte Channel(byte a, byte b, double t) => (byte)Math.Round(a + (b - a) * t);
        return Color.FromRgb(Channel(from.R, to.R, amount), Channel(from.G, to.G, amount), Channel(from.B, to.B, amount));
    }

    public static Color Faint(Color color, double opacity) =>
        Color.FromArgb((byte)Math.Round(255 * opacity), color.R, color.G, color.B);

    // A body colour as it is painted: see-through when Glass is on, solid otherwise.
    public static Color Body(AppSettings settings, Color color) =>
        settings.Glass ? Faint(color, settings.GlassTint / 100.0) : color;

    // A tile or pill that sits on a glass body. Painted like the body it would vanish into it, so
    // it becomes its own frosted panel: a shade towards the text colour, and a little see-through.
    public static Color Frost(AppSettings settings, Color panel, Color text) =>
        settings.Glass ? Faint(Mix(panel, text, 0.14), 0.16 + 0.45 * settings.GlassTint / 100.0) : panel;

    // The hairline around a frosted panel: light catching its edge. Invisible when Glass is off.
    public static Color FrostEdge(AppSettings settings, Color text) =>
        settings.Glass ? Faint(text, 0.16) : Colors.Transparent;

    private static double Luminance(Color color)
    {
        static double Linear(byte channel)
        {
            double value = channel / 255.0;
            return value <= 0.03928 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B);
    }

    private static double Contrast(Color a, Color b)
    {
        double first = Luminance(a), second = Luminance(b);
        return (Math.Max(first, second) + 0.05) / (Math.Min(first, second) + 0.05);
    }

    public static string Hex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";

    public static Color Parse(string hex) => TryParse(hex, out Color color) ? color : Colors.Magenta;

    public static bool TryParse(string? text, out Color color)
    {
        color = default;
        if (text is null) return false;

        string digits = text.Trim().TrimStart('#');
        if (digits.Length == 3) digits = string.Concat(digits.Select(c => $"{c}{c}"));
        if (digits.Length != 6
            || !int.TryParse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int value))
        {
            return false;
        }

        color = Color.FromRgb((byte)(value >> 16), (byte)(value >> 8), (byte)value);
        return true;
    }
}
