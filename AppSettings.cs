using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DynamicIsland;

[JsonConverter(typeof(JsonStringEnumConverter<TemperatureUnits>))]
public enum TemperatureUnits { Auto, Celsius, Fahrenheit }

public sealed class AppSettings
{
    public WeatherLocation? Location { get; set; }

    public TemperatureUnits Units { get; set; } = TemperatureUnits.Auto;

    public bool OpenOnHover { get; set; }

    public bool ShowVisualizer { get; set; } = true;

    public event Action? Changed;

    private static string Folder(string name) =>
        Environment.GetEnvironmentVariable("ISLET_SETTINGS_DIR") is { Length: > 0 } custom
            ? custom
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), name);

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
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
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
