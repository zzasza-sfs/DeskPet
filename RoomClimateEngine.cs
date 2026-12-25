namespace DeskPet;

internal sealed record RoomClimateSnapshot(
    int TemperatureC,
    int Lighting,
    int Comfort,
    bool IsIdeal,
    bool IsTooCold,
    bool IsTooHot,
    bool IsTooDark,
    bool HasLitFireplace,
    bool HasActiveFan,
    bool HasSunbeam,
    bool IsRainNourished,
    string StatusLabel,
    string AdviceText,
    double WorkCoinBonusRate,
    double SleepHealthBonusPerMin,
    double GreenhouseGrowthMult);

internal static class RoomClimateEngine
{
    public static RoomClimateSnapshot Compute(
        RoomLayout layout,
        DayTimePhase phase,
        WeatherKind weather,
        bool focusActive)
    {
        // 1. Outdoor base temperature influenced by weather and time-of-day
        var baseTemp = weather switch
        {
            WeatherKind.Snow => 6,
            WeatherKind.Rain => 15,
            WeatherKind.Cloudy => 20,
            _ => 24
        };
        baseTemp += phase switch
        {
            DayTimePhase.Night => -4,
            DayTimePhase.Morning => -1,
            DayTimePhase.Dusk => -1,
            _ => 2
        };

        // 2. Outdoor window lighting contribution
        var hasWindow = layout.IsItemPlaced("weather_window");
        var baseLight = phase switch
        {
            DayTimePhase.Day => 76,
            DayTimePhase.Morning => 66,
            DayTimePhase.Dusk => 48,
            _ => 22
        };
        if (weather == WeatherKind.Rain) baseLight -= 14;
        else if (weather == WeatherKind.Cloudy) baseLight -= 8;
        else if (weather == WeatherKind.Snow) baseLight -= 6;
        if (!hasWindow) baseLight -= 18;

        // 3. Indoor appliances, lights & greenery
        var hasLitFireplace = false;
        var hasActiveFan = false;
        var lightBonus = 0;
        var greenPoints = 0;

        foreach (var item in layout.PlacedItems)
        {
            var id = item.ItemId.ToLowerInvariant();
            switch (id)
            {
                case "fireplace":
                    if (item.LightOn)
                    {
                        hasLitFireplace = true;
                        baseTemp += 10;
                        lightBonus += 20;
                    }
                    break;
                case "retro_fan":
                    if (item.LightOn)
                    {
                        hasActiveFan = true;
                        baseTemp -= 5;
                        greenPoints += 6;
                    }
                    break;
                case "focus_lamp":
                    if (item.LightOn || focusActive) lightBonus += 24;
                    break;
                case "fairy_lights":
                    if (item.LightOn) lightBonus += 18;
                    break;
                case "neon_sign":
                    if (item.LightOn) lightBonus += 14;
                    break;
                case "focus_plant":
                    greenPoints += 8;
                    break;
                case "greenhouse_rack":
                    greenPoints += 14;
                    break;
                case "hanging_plant":
                    greenPoints += 7;
                    break;
                case "potted_monstera":
                    greenPoints += 10;
                    break;
            }
        }

        var temp = Math.Clamp(baseTemp, 2, 34);
        var light = Math.Clamp(baseLight + lightBonus, 8, 100);

        var isTooCold = temp < 16;
        var isTooHot = temp > 27;
        var isTooDark = light < 42;

        // 4. Comfort score combines temp optimality, light suitability & indoor greenery
        var comfort = 66 + Math.Min(26, greenPoints);
        if (isTooCold) comfort -= (16 - temp) * 3;
        if (isTooHot) comfort -= (temp - 27) * 3;
        if (isTooDark) comfort -= (42 - light) / 2;
        if (hasLitFireplace && weather == WeatherKind.Snow) comfort += 10;
        if (hasActiveFan && temp >= 22) comfort += 6;
        comfort = Math.Clamp(comfort, 20, 100);

        var isIdeal = !isTooCold && !isTooHot && !isTooDark && comfort >= 75;
        var hasSunbeam = hasWindow && weather == WeatherKind.Clear && phase is DayTimePhase.Morning or DayTimePhase.Day;
        var isRainNourished = weather == WeatherKind.Rain;

        string status;
        string advice;
        if (isIdeal)
        {
            status = "理想小窝";
            advice = "温湿度与采光完美！打工金币 +8% · 睡眠恢复 +0.4/分 · 温室生长 +35%";
        }
        else if (isTooCold)
        {
            status = "偏冷微寒";
            advice = "室内偏冷，点亮「像素暖心小壁炉」可瞬间升温 +10°C 哦～";
        }
        else if (isTooHot)
        {
            status = "略显闷热";
            advice = "室内偏热，开启「复古薄荷小风扇」可清凉降温 -5°C 哦～";
        }
        else if (isTooDark)
        {
            status = "光线偏暗";
            advice = "小窝有点暗，点击台灯、暖光彩灯串或霓虹招牌即可补光！";
        }
        else
        {
            status = "舒适宜居";
            advice = "添置绿植、温室花架或调光即可达到「理想小窝」全加成！";
        }

        var workBonus = isIdeal ? 0.08 : 0.0;
        var sleepBonus = (isIdeal ? 0.4 : 0.0) + (hasLitFireplace && weather == WeatherKind.Snow ? 0.35 : 0.0);
        var growthMult = 1.0 + (isIdeal ? 0.35 : 0.0) + (isRainNourished ? 0.25 : 0.0);

        return new RoomClimateSnapshot(
            temp, light, comfort,
            isIdeal, isTooCold, isTooHot, isTooDark,
            hasLitFireplace, hasActiveFan, hasSunbeam, isRainNourished,
            status, advice,
            workBonus, sleepBonus, growthMult);
    }

    public static (double GrowthMult, double QualityBonus, string MatchNote) EvaluateCropPreference(
        CropDef crop,
        RoomClimateSnapshot climate,
        WeatherKind weather)
    {
        var mult = climate.GreenhouseGrowthMult;
        var qualBonus = 0.0;
        var tags = new List<string>();

        if (climate.TemperatureC >= crop.MinIdealTemp && climate.TemperatureC <= crop.MaxIdealTemp)
        {
            mult += 0.20;
            qualBonus += 0.08;
            tags.Add("温度适宜");
        }

        if (crop.PreferredWeather is not null && crop.PreferredWeather.Value == weather)
        {
            mult += 0.30;
            qualBonus += 0.14;
            tags.Add("天气绝配");
        }
        else if (weather == WeatherKind.Rain && crop.Id == "tomato")
        {
            mult += 0.20;
            qualBonus += 0.06;
            tags.Add("雨露滋润");
        }

        if (crop.Id == "mint" && climate.HasActiveFan)
        {
            mult += 0.28;
            qualBonus += 0.12;
            tags.Add("微风拂面");
        }

        var lightMatch = crop.PrefersBrightLight ? climate.Lighting >= 58 : climate.Lighting <= 64;
        if (lightMatch)
        {
            mult += 0.15;
            qualBonus += 0.06;
            tags.Add(crop.PrefersBrightLight ? "采光充沛" : "柔光护苗");
        }

        var note = tags.Count > 0 ? string.Join(" · ", tags) : "普通环境（调整灯光/家电可加速）";
        return (Math.Round(mult, 2), Math.Min(0.45, qualBonus), note);
    }
}
