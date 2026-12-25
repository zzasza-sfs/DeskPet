namespace DeskPet;

internal enum CropQuality { Normal, Shiny, Legendary }

internal sealed record CropDef(
    string Id,
    string Name,
    int SeedPrice,
    double GrowthRequired,
    string IconRelPath,
    WeatherKind? PreferredWeather,
    int MinIdealTemp,
    int MaxIdealTemp,
    bool PrefersBrightLight,
    double EatHungerGain,
    double EatMoodGain,
    double EatHealthGain,
    int BaseCoinValue,
    string PreferenceHint,
    string Description);

internal sealed class GreenhouseSlot
{
    public int SlotIndex { get; set; }
    public bool Unlocked { get; set; }
    public string CropId { get; set; } = "tomato";
    public double GrowthPoints { get; set; }
    public int WaterCount { get; set; }
    public DateTime LastWateredAt { get; set; } = DateTime.MinValue;

    public double ProgressRatio
    {
        get
        {
            var def = GreenhouseCatalog.Find(CropId);
            return Math.Clamp(GrowthPoints / Math.Max(1.0, def.GrowthRequired), 0.0, 1.0);
        }
    }

    public int VisualStage
    {
        get
        {
            var r = ProgressRatio;
            if (r >= 1.0) return 3;
            if (r >= 0.66) return 2;
            if (r >= 0.33) return 1;
            return 0;
        }
    }

    public bool IsMature => ProgressRatio >= 1.0;
}

internal sealed record CropHarvestResult(
    CropDef Crop,
    CropQuality Quality,
    bool IsNewDiscovery,
    bool StoredInInventory,
    int CoinsEarned,
    string Summary);

internal static class GreenhouseCatalog
{
    public static readonly int[] SlotUnlockPrices = { 0, 80, 150 };

    public static readonly CropDef[] All =
    {
        new("tomato",    "元气番茄果", 0,  3.0, "crops/crop_tomato.png",    null,              16, 27, true,  35, 22, 10, 20, "百搭易种 · 雨天获雨露加成",   "经典番茄钟灵果，酸甜多汁，均衡回复各项状态"),
        new("coffee",    "晨光咖啡豆", 18, 3.6, "crops/crop_coffee.png",    WeatherKind.Clear, 20, 28, true,  18, 24,  6, 32, "喜晴天与高采光 (20-28°C)",    "醇香像素咖啡豆，打工提神与厨房拿铁必备原料"),
        new("succulent", "星光小多肉", 22, 3.4, "crops/crop_succulent.png", WeatherKind.Cloudy, 12, 24, false, 15, 28, 12, 30, "耐寒喜柔光 (12-24°C)",        "胖乎乎会发微光的星光多肉，带来满满治愈感"),
        new("sakura",    "樱花小树苗", 30, 4.2, "crops/crop_sakura.png",    WeatherKind.Clear, 18, 26, true,  22, 36,  8, 44, "喜晴天日光 (18-26°C)",        "绽放浪漫像素樱花瓣，极大幅提升亲密与心情"),
        new("mint",      "薄荷清新草", 20, 3.2, "crops/crop_mint.png",      null,              14, 23, true,  16, 20, 22, 28, "喜凉爽通风 (开风扇加速)",     "清凉醒脑的薄荷嫩叶，泡茶解乏恢复健康度"),
        new("mushroom",  "荧光小蘑菇", 26, 3.8, "crops/crop_mushroom.png",  WeatherKind.Rain,  12, 22, false, 24, 26, 16, 40, "喜雨天与偏暗微光 (12-22°C)",  "在雨露与暗光下闪闪发光的珍稀夜光蘑菇")
    };

    public static CropDef Find(string? id)
    {
        foreach (var c in All)
            if (string.Equals(c.Id, id, StringComparison.OrdinalIgnoreCase)) return c;
        return All[0];
    }

    public static string QualityLabel(CropQuality q) => q switch
    {
        CropQuality.Legendary => "传说",
        CropQuality.Shiny => "闪光",
        _ => "普通"
    };

    public static double QualityMultiplier(CropQuality q) => q switch
    {
        CropQuality.Legendary => 1.85,
        CropQuality.Shiny => 1.35,
        _ => 1.0
    };
}
