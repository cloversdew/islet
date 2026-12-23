using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DynamicIsland;

[JsonConverter(typeof(JsonStringEnumConverter<TemperatureUnits>))]
public enum TemperatureUnits { Auto, Celsius, Fahrenheit }

[JsonConverter(typeof(JsonStringEnumConverter<IslandStyle>))]
public enum IslandStyle { Classic, Dashboard, Eclipse }

[JsonConverter(typeof(JsonStringEnumConverter<UserStatus>))]
public enum UserStatus { Online, Away, DoNotDisturb }

[JsonConverter(typeof(JsonStringEnumConverter<IslandPosition>))]
public enum IslandPosition { Left, Center, Right }

[JsonConverter(typeof(JsonStringEnumConverter<FullscreenRule>))]
public enum FullscreenRule { Nothing, Fade, Tuck, Hide }

public sealed class AppSettings
{
    public const string DefaultShortcut = "Ctrl+Alt+F10";

    public IslandPosition Position { get; set; } = IslandPosition.Center;

    // The device name of the screen the island sits on. Null means the main screen.
    public string? Screen { get; set; }

    public FullscreenRule WhenFullscreen { get; set; } = FullscreenRule.Fade;

    // How solid the island stays under the Fade rule, in percent.
    public int FullscreenOpacity { get; set; } = 35;

    // Glass: a see-through body with whatever is behind the island blurred.
    public bool Glass { get; set; }

    // How much of the body colour stays under Glass, in percent.
    public int GlassTint { get; set; } = 55;

    // Empty means no shortcut.
    public string Shortcut { get; set; } = DefaultShortcut;

    // True when Windows refused the shortcut, usually because another app holds it.
    [JsonIgnore]
    public bool ShortcutTaken { get; set; }

    public WeatherLocation? Location { get; set; }

    public TemperatureUnits Units { get; set; } = TemperatureUnits.Auto;

    public bool OpenOnHover { get; set; }

    public bool ShowVisualizer { get; set; } = true;

    public IslandStyle Style { get; set; } = IslandStyle.Classic;

    public UserStatus Status { get; set; } = UserStatus.Online;

    public bool ReserveBarSpace { get; set; } = true;

    public Dictionary<string, Dictionary<string, string>> Colors { get; set; } = new();

    // True while Settings is listening for a new shortcut, so that pressing the current one
    // reaches the Settings window and does not hide the island.
    [JsonIgnore]
    public bool ShortcutPaused { get; set; }

    public event Action? Changed;

    // Tells listeners something changed that is not kept in the file.
    public void Notify() => Changed?.Invoke();

    public event Action? ColorsChanged;

    public void PreviewColors() => ColorsChanged?.Invoke();

    private static string Folder(string name) =>
        Environment.GetEnvironmentVariable("ISLET_SETTINGS_DIR") is { Length: > 0 } custom
            ? custom
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), name);

    public static string DataFolder => Folder("Islet");

    private static string FilePath => Path.Combine(Folder("Islet"), "settings.json");

    private static string OldFilePath => Path.Combine(Folder("DynamicIsland"), "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (!File.Exists(FilePath) && File.Exists(OldFilePath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                File.Copy(OldFilePath, FilePath);
            }

            if (File.Exists(FilePath))
            {
                AppSettings loaded = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
                loaded.Colors ??= new Dictionary<string, Dictionary<string, string>>();
                loaded.Shortcut ??= "";
                loaded.FullscreenOpacity = Math.Clamp(loaded.FullscreenOpacity, 10, 90);
                loaded.GlassTint = Math.Clamp(loaded.GlassTint, 10, 90);
                return loaded;
            }
        }
        catch
        {
        }

        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
        }

        Changed?.Invoke();
    }
}
