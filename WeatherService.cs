using System.Net.Http;
using System.Text.Json;

namespace DeskPet;

internal enum DayTimePhase { Morning, Day, Dusk, Night }
internal enum WeatherKind { Clear, Cloudy, Rain, Snow }
internal enum SeasonKind { Spring, Summer, Autumn, Winter }

internal sealed record WeatherSnapshot(
    WeatherKind Condition,
    string LocationName,
    int? TemperatureC,
    bool IsLive,
    DateTime FetchedAt);

internal static class WeatherService
{
    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(6)
    };

    static WeatherService()
    {
        try { Http.DefaultRequestHeaders.UserAgent.ParseAdd("DeskPet/0.21"); } catch { }
    }

    public static SeasonKind ResolveSeason(DateTime now) => now.Month switch
    {
        >= 3 and <= 5  => SeasonKind.Spring,
        >= 6 and <= 8  => SeasonKind.Summer,
        >= 9 and <= 11 => SeasonKind.Autumn,
        _              => SeasonKind.Winter
    };

    public static string SeasonKey(SeasonKind season) => season switch
    {
        SeasonKind.Spring => "spring",
        SeasonKind.Summer => "summer",
        SeasonKind.Autumn => "autumn",
        _                 => "winter"
    };

    public static string SeasonLabel(SeasonKind season) => season switch
    {
        SeasonKind.Spring => "春",
        SeasonKind.Summer => "夏",
        SeasonKind.Autumn => "秋",
        _                 => "冬"
    };

    public static DayTimePhase ResolveTimePhase(DateTime now) => now.Hour switch
    {
        >= 6 and <= 10 => DayTimePhase.Morning,
        >= 11 and <= 16 => DayTimePhase.Day,
        >= 17 and <= 19 => DayTimePhase.Dusk,
        _ => DayTimePhase.Night
    };

    public static string TimePhaseKey(DayTimePhase phase) => phase switch
    {
        DayTimePhase.Morning => "morning",
        DayTimePhase.Day => "day",
        DayTimePhase.Dusk => "dusk",
        _ => "night"
    };

    public static string TimePhaseLabel(DayTimePhase phase) => phase switch
    {
        DayTimePhase.Morning => "清晨",
        DayTimePhase.Day => "白天",
        DayTimePhase.Dusk => "傍晚",
        _ => "夜晚"
    };

    public static string WeatherKey(WeatherKind kind) => kind switch
    {
        WeatherKind.Cloudy => "cloudy",
        WeatherKind.Rain => "rain",
        WeatherKind.Snow => "snow",
        _ => "clear"
    };

    public static string WeatherLabel(WeatherKind kind) => kind switch
    {
        WeatherKind.Cloudy => "多云",
        WeatherKind.Rain => "下雨",
        WeatherKind.Snow => "下雪",
        _ => "晴朗"
    };

    public static WeatherKind? ParseOverrideMode(string? mode) => (mode ?? "auto").Trim().ToLowerInvariant() switch
    {
        "clear" => WeatherKind.Clear,
        "cloudy" => WeatherKind.Cloudy,
        "rain" => WeatherKind.Rain,
        "snow" => WeatherKind.Snow,
        _ => null
    };

    public static WeatherKind MapWwoCode(int code)
    {
        if (code is 179 or 227 or 230 or 392 or 395 or (>= 323 and <= 338) or (>= 368 and <= 377))
            return WeatherKind.Snow;
        if (code is 176 or 200 or 386 or 389 or (>= 263 and <= 314) or (>= 353 and <= 365))
            return WeatherKind.Rain;
        if (code is 116 or 119 or 122 or 143 or 248 or 260)
            return WeatherKind.Cloudy;
        return WeatherKind.Clear;
    }

    public static async Task<WeatherSnapshot> FetchAsync(string? city)
    {
        try
        {
            var trimmed = (city ?? string.Empty).Trim();
            var url = string.IsNullOrEmpty(trimmed)
                ? "https://wttr.in/?format=j1"
                : $"https://wttr.in/{Uri.EscapeDataString(trimmed)}?format=j1";

            using var resp = await Http.GetAsync(url);
            if (!resp.IsSuccessStatusCode)
                return new WeatherSnapshot(WeatherKind.Clear, trimmed, null, false, DateTime.Now);

            var json = await resp.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var cond = WeatherKind.Clear;
            int? tempC = null;
            if (root.TryGetProperty("current_condition", out var ccArr) && ccArr.ValueKind == JsonValueKind.Array && ccArr.GetArrayLength() > 0)
            {
                var cc = ccArr[0];
                if (cc.TryGetProperty("weatherCode", out var wcProp) && int.TryParse(wcProp.GetString(), out var wwo))
                    cond = MapWwoCode(wwo);
                if (cc.TryGetProperty("temp_C", out var tProp) && int.TryParse(tProp.GetString(), out var tVal))
                    tempC = tVal;
            }

            var loc = trimmed;
            if (string.IsNullOrEmpty(loc)
                && root.TryGetProperty("nearest_area", out var areaArr)
                && areaArr.ValueKind == JsonValueKind.Array
                && areaArr.GetArrayLength() > 0)
            {
                var area0 = areaArr[0];
                if (area0.TryGetProperty("areaName", out var nameArr)
                    && nameArr.ValueKind == JsonValueKind.Array
                    && nameArr.GetArrayLength() > 0
                    && nameArr[0].TryGetProperty("value", out var vProp))
                {
                    loc = vProp.GetString() ?? string.Empty;
                }
            }

            return new WeatherSnapshot(cond, loc, tempC, true, DateTime.Now);
        }
        catch
        {
            return new WeatherSnapshot(WeatherKind.Clear, (city ?? string.Empty).Trim(), null, false, DateTime.Now);
        }
    }
}
