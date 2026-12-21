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

public sealed class AppSettings
{
    public WeatherLocation? Location { get; set; }

    public TemperatureUnits Units { get; set; } = TemperatureUnits.Auto;

    public bool OpenOnHover { get; set; }

    public bool ShowVisualizer { get; set; } = true;

    public IslandStyle Style { get; set; } = IslandStyle.Classic;

    public UserStatus Status { get; set; } = UserStatus.Online;

    public bool ReserveBarSpace { get; set; } = true;

    public Dictionary<string, Dictionary<string, string>> Colors { get; set; } = new();

    public event Action? Changed;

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
