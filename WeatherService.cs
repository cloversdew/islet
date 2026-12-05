using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace DynamicIsland;

public sealed record WeatherLocation(string Name, double Latitude, double Longitude);

public sealed record DayForecast(DateOnly Date, int Code, double High, double Low);

public sealed record WeatherReport(
    double Temperature,
    int Code,
    bool IsDay,
    IReadOnlyList<DayForecast> Days,
    DateTime FetchedAtUtc);

public static class WeatherService
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };

    public static Task<WeatherLocation?> FindPlaceAsync(string query, string? homeCountry)
    {
        query = query.Trim();
        return LooksLikePostalCode(query)
            ? FindByPostalCodeAsync(query, homeCountry)
            : FindByCityNameAsync(query);
    }

    public static bool LooksLikePostalCode(string query) => query.Any(char.IsDigit);

    private static async Task<WeatherLocation?> FindByPostalCodeAsync(string code, string? homeCountry)
    {
        Match zipPlusFour = Regex.Match(code, @"^(\d{5})-\d{4}$");
        if (zipPlusFour.Success) code = zipPlusFour.Groups[1].Value;

        var attempts = new List<(string Code, string? Country)>();
        if (!string.IsNullOrEmpty(homeCountry)) attempts.Add((code, homeCountry));
        attempts.Add((code, null));

        int space = code.IndexOf(' ');
        if (space > 0)
        {
            string district = code[..space];
            if (!string.IsNullOrEmpty(homeCountry)) attempts.Add((district, homeCountry));
            attempts.Add((district, null));
        }

        foreach ((string attempt, string? country) in attempts)
        {
            JsonElement[] results = await SearchAsync(attempt, country);
            if (results.Length > 0) return ToLocation(results[0], attempt);
        }

        return null;
    }

    private static async Task<WeatherLocation?> FindByCityNameAsync(string name)
    {
        string region = "";
        int comma = name.IndexOf(',');
        if (comma > 0)
        {
            region = name[(comma + 1)..].Trim();
            name = name[..comma].Trim();
        }

        JsonElement[] results = await SearchAsync(name, country: null);
        if (results.Length == 0) return null;

        JsonElement pick = results[0];
        if (region.Length > 0)
        {
            foreach (JsonElement candidate in results)
            {
                if (Matches(candidate, "admin1", region) || Matches(candidate, "country", region)
                    || Matches(candidate, "country_code", region))
                {
                    pick = candidate;
                    break;
                }
            }
        }

        return ToLocation(pick, name);
    }

    private static async Task<JsonElement[]> SearchAsync(string name, string? country)
    {
        string url = "https://geocoding-api.open-meteo.com/v1/search?count=10&language=en&format=json&name="
            + Uri.EscapeDataString(name);
        if (!string.IsNullOrEmpty(country)) url += "&countryCode=" + Uri.EscapeDataString(country);

        using JsonDocument json = JsonDocument.Parse(await Http.GetStringAsync(url));
        if (!json.RootElement.TryGetProperty("results", out JsonElement results)) return Array.Empty<JsonElement>();

        return results.EnumerateArray().Select(result => result.Clone()).ToArray();
    }

    private static WeatherLocation ToLocation(JsonElement place, string fallbackName)
    {
        string label = Text(place, "name") ?? fallbackName;
        string? area = Text(place, "admin1") ?? Text(place, "country");
        if (!string.IsNullOrEmpty(area) && !string.Equals(area, label, StringComparison.OrdinalIgnoreCase))
            label += ", " + area;

        return new WeatherLocation(
            label,
            place.GetProperty("latitude").GetDouble(),
            place.GetProperty("longitude").GetDouble());
    }

    public static async Task<WeatherReport> GetReportAsync(WeatherLocation place, bool fahrenheit)
    {
        string url = FormattableString.Invariant(
            $"https://api.open-meteo.com/v1/forecast?latitude={place.Latitude:0.##}&longitude={place.Longitude:0.##}")
            + "&current=temperature_2m,weather_code,is_day"
            + "&daily=weather_code,temperature_2m_max,temperature_2m_min"
            + "&timezone=auto&forecast_days=5"
            + (fahrenheit ? "&temperature_unit=fahrenheit" : "");

        using JsonDocument json = JsonDocument.Parse(await Http.GetStringAsync(url));
        JsonElement current = json.RootElement.GetProperty("current");
        JsonElement daily = json.RootElement.GetProperty("daily");

        JsonElement dates = daily.GetProperty("time");
        JsonElement codes = daily.GetProperty("weather_code");
        JsonElement highs = daily.GetProperty("temperature_2m_max");
        JsonElement lows = daily.GetProperty("temperature_2m_min");

        var days = new List<DayForecast>();
        for (int i = 0; i < dates.GetArrayLength(); i++)
        {
            days.Add(new DayForecast(
                DateOnly.Parse(dates[i].GetString()!, CultureInfo.InvariantCulture),
                codes[i].GetInt32(),
                highs[i].GetDouble(),
                lows[i].GetDouble()));
        }

        return new WeatherReport(
            current.GetProperty("temperature_2m").GetDouble(),
            current.GetProperty("weather_code").GetInt32(),
            current.GetProperty("is_day").GetInt32() == 1,
            days,
            DateTime.UtcNow);
    }

    public static string Describe(int code) => code switch
    {
        0 => "Clear",
        1 => "Mostly clear",
        2 => "Partly cloudy",
        3 => "Overcast",
        45 or 48 => "Fog",
        51 or 53 or 55 => "Drizzle",
        56 or 57 => "Freezing drizzle",
        61 or 63 or 65 => "Rain",
        66 or 67 => "Freezing rain",
        71 or 73 or 75 or 77 => "Snow",
        80 or 81 or 82 => "Showers",
        85 or 86 => "Snow showers",
        95 => "Thunderstorm",
        96 or 99 => "Thunderstorm with hail",
        _ => "Unknown",
    };

    public static string Icon(int code, bool isDay) => code switch
    {
        0 or 1 => isDay ? "☀" : "\U0001F319",
        2 => isDay ? "⛅" : "☁",
        3 => "☁",
        45 or 48 => "\U0001F32B",
        71 or 73 or 75 or 77 or 85 or 86 => "\U0001F328",
        95 or 96 or 99 => "⛈",
        _ => "\U0001F327",
    };

    private static string? Text(JsonElement element, string property) =>
        element.TryGetProperty(property, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static bool Matches(JsonElement element, string property, string wanted) =>
        Text(element, property) is { } text && text.Contains(wanted, StringComparison.OrdinalIgnoreCase);
}
