using System.Text.Json.Serialization;

namespace DeskPet;

internal enum FarmCropQuality { Normal = 0, Silver = 1, Gold = 2 }

internal sealed record FarmCropDef(
    string Id,
    string Name,
    int UnlockFarmLevel,
    int SeedPrice,
    int SellPriceNormal,
    double FirstSeasonHours,
    double NextSeasonHours,
    int TotalSeasons,
    int BaseYield,
    int HarvestExp,
    string Description,
    bool CanMutateGiant = false);

internal sealed record FertilizerDef(
    string Id,
    string Name,
    int Price,
    double ReduceMinutes,
    string IconRelPath,
    string Description);

internal sealed class FarmPlotState
{
    public int Index { get; set; }
    public bool Unlocked { get; set; }
    public int SoilGrade { get; set; } // 0=黄土, 1=红土, 2=黑土
    public string CropId { get; set; } = string.Empty;
    public DateTime? PlantedAt { get; set; }
    public double EffectiveElapsedMinutes { get; set; }
    public int SeasonIndex { get; set; } = 1; // 1-based season (for multi-season QQ Farm crops)
    public DateTime? WateredUntil { get; set; }
    public bool HasWeed { get; set; }
    public bool HasBug { get; set; }
    public bool IsGiant { get; set; }
    public int LastEventStageChecked { get; set; }

    [JsonIgnore] public bool HasCrop => !string.IsNullOrEmpty(CropId);

    public bool IsWet(DateTime now, WeatherKind weather) =>
        weather == WeatherKind.Rain || (WateredUntil.HasValue && WateredUntil.Value > now);

    public double GetRequiredMinutes()
    {
        if (!HasCrop) return 1.0;
        var def = FarmCatalog.FindCrop(CropId);
        var hrs = SeasonIndex <= 1 ? def.FirstSeasonHours : def.NextSeasonHours;
        var soilMult = SoilGrade switch { 2 => 0.80, 1 => 0.90, _ => 1.00 };
        return Math.Max(1.0, hrs * 60.0 * soilMult);
    }

    public double GetProgressRatio()
    {
        if (!HasCrop) return 0.0;
        return Math.Clamp(EffectiveElapsedMinutes / GetRequiredMinutes(), 0.0, 1.0);
    }

    public bool IsMature => HasCrop && EffectiveElapsedMinutes >= GetRequiredMinutes();

    /// <summary>0=种子, 1=发芽, 2=幼苗, 3=开花茂盛, 4=成熟可采</summary>
    public int GetVisualStage()
    {
        if (!HasCrop) return 0;
        var p = GetProgressRatio();
        if (p >= 1.0) return 4;
        if (p >= 0.72) return 3;
        if (p >= 0.42) return 2;
        if (p >= 0.16) return 1;
        return 0;
    }

    public TimeSpan GetRemainingTime()
    {
        if (!HasCrop || IsMature) return TimeSpan.Zero;
        return TimeSpan.FromMinutes(Math.Max(0, GetRequiredMinutes() - EffectiveElapsedMinutes));
    }
}

/// <summary>
/// 活鱼鱼护单条捕获记录（供 v0.92 统一仓库、v0.93 杂货铺售卖、v0.94 24种纯河鱼垂钓共用）
/// </summary>
internal sealed class CaughtFishEntry
{
    public string Uid { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string FishId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Rarity { get; set; } = "常见";
    public double WeightGrams { get; set; }
    public double LengthCm { get; set; }
    public int BaseSellPrice { get; set; }
    public bool IsRecord { get; set; }
    public DateTime CaughtAt { get; set; } = DateTime.Now;
}

internal static class FarmCatalog
{
    public const int GridCols = 6;
    public const int GridRows = 4;
    public const int TotalPlots = GridCols * GridRows; // 24 块大菜地！
    public const int InitialUnlockedPlots = 8;

    public static readonly int[] WaterCanUpgradePrices = { 0, 140, 320 }; // Lv1木 -> Lv2铜(3格) -> Lv3金(整行6格)
    public static readonly string[] WaterCanNames = { "原木小水壶(1格)", "红铜洒水壶(3格)", "黄金喷淋壶(整行6格)" };
    public static readonly int[] SoilUpgradePrices = { 0, 160, 320 }; // 0->1红土, 1->2黑土
    public static readonly string[] SoilGradeNames = { "普通黄土", "肥沃红土", "极品黑土" };

    // QQ 农场规律：快熟 2-4h，常规 6-10h，多季复收首季 11-14h / 续季 5.5-7h，压轴瓜果 20-24h（约一天！）
    public static readonly FarmCropDef[] Crops =
    {
        new("bokchoy",    "脆嫩小白菜", 1,  8,  6,  2.0,  2.0, 1, 4,  10, "2小时速熟 · 清甜爽口，新手起步首选"),
        new("radish",     "水灵白萝卜", 1, 12,  8,  3.5,  3.5, 1, 4,  14, "3.5小时成熟 · 炖河鱼汤的绝佳配菜"),
        new("carrot",     "甜脆胡萝卜", 1, 18, 11,  6.0,  6.0, 1, 5,  20, "6小时成熟 · 既可做菜也可掺入钓鱼窝料"),
        new("potato",     "黄金大土豆", 2, 22, 13,  7.0,  7.0, 1, 5,  24, "7小时成熟 · 酸辣土豆丝与暖心炖锅核心原料"),
        new("garlic",     "紫皮香大蒜", 2, 24, 14,  8.0,  8.0, 1, 5,  26, "8小时成熟 · 厨房炒菜烤鱼去腥提香必备"),
        new("pepper",     "灯笼脆青椒", 2, 28, 15,  9.0,  9.0, 1, 5,  30, "9小时成熟 · 鲜辣爽脆，家常菜常客"),
        new("tomato",     "阳光红番茄", 3, 36, 16, 11.0,  5.5, 3, 5,  36, "三季作物！首季11h，二三季仅5.5h，性价比之王"),
        new("cucumber",   "脆青小黄瓜", 3, 40, 17, 12.0,  6.0, 3, 5,  40, "三季作物！首季12h，续季6h，清爽多汁"),
        new("corn",       "金甜大玉米", 4, 46, 20, 13.0,  6.5, 2, 5,  46, "两季作物！首季13h，续季6.5h，可制作大青鱼甜窝料"),
        new("eggplant",   "紫玉圆茄子", 4, 50, 22, 14.0,  7.0, 2, 5,  50, "两季作物！首季14h，续季7h，油润软糯"),
        new("pumpkin",    "金黄大南瓜", 5, 68, 38, 20.0, 20.0, 1, 4,  78, "20小时长周期压轴菜 · 黑土2×2连种可变异巨型南瓜！", CanMutateGiant: true),
        new("watermelon", "冰甜大西瓜", 6, 85, 48, 24.0, 24.0, 1, 4, 100, "整整24小时(1天)终极瓜王 · 黑土2×2连种可变异巨型西瓜！", CanMutateGiant: true)
    };

    public static readonly FertilizerDef[] Fertilizers =
    {
        new("fert_normal", "普通有机肥", 12,  60.0, "yard/fert_normal.png", "缩短当前阶段生长时间 1 小时"),
        new("fert_fast",   "高速促长肥", 28, 150.0, "yard/fert_fast.png",   "缩短当前阶段生长时间 2.5 小时"),
        new("fert_super",  "极速丰收肥", 55, 330.0, "yard/fert_super.png",  "缩短当前阶段生长时间 5.5 小时")
    };

    public static FarmCropDef FindCrop(string? id)
    {
        foreach (var c in Crops)
            if (string.Equals(c.Id, id, StringComparison.OrdinalIgnoreCase)) return c;
        return Crops[0];
    }

    public static FertilizerDef FindFertilizer(string? id)
    {
        foreach (var f in Fertilizers)
            if (string.Equals(f.Id, id, StringComparison.OrdinalIgnoreCase)) return f;
        return Fertilizers[0];
    }

    public static int GetPlotUnlockPrice(int plotIndex)
    {
        if (plotIndex < InitialUnlockedPlots) return 0;
        var extra = plotIndex - InitialUnlockedPlots;
        return 45 + extra * 18;
    }

    public static int GetPlotUnlockRequiredLevel(int plotIndex)
    {
        if (plotIndex < InitialUnlockedPlots) return 1;
        return 1 + (plotIndex - InitialUnlockedPlots) / 3;
    }

    public static int ExpForNextLevel(int farmLevel) => 60 + Math.Max(0, farmLevel - 1) * 45;

    public static string FormatDurationShort(TimeSpan ts)
    {
        if (ts.TotalSeconds <= 1) return "已成熟!";
        if (ts.TotalHours >= 1) return $"{(int)ts.TotalHours}时{ts.Minutes:D2}分";
        return $"{Math.Max(1, ts.Minutes)}分";
    }
}

internal sealed class FarmState
{
    public int FarmLevel { get; set; } = 1;
    public int FarmExp { get; set; }
    public int WaterCanTier { get; set; } = 1; // 1..3
    public DateTime LastTickAt { get; set; } = DateTime.Now;
    public int TotalHarvestedCount { get; set; }
    public int GiantCropsGrown { get; set; }

    public List<FarmPlotState> Plots { get; set; } = new();

    // 统一联动仓库（小窝、菜园、湖泊、实体杂货铺四处互通！）
    public Dictionary<string, int> SeedInventory { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, int> FertilizerInventory { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    // Key 格式："cropId"（普通）或 "cropId:silver" / "cropId:gold"
    public Dictionary<string, int> ProduceInventory { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> DiscoveredFarmCrops { get; set; } = new();

    // 预留给 v0.93 实体杂货铺 & v0.94 MC风装备栏/24种纯河鱼垂钓的统一仓库数据
    public List<string> OwnedFishingGear { get; set; } = new() { "rod_bamboo" };
    public Dictionary<string, int> BaitInventory { get; set; } = new(StringComparer.OrdinalIgnoreCase) { ["bait_dough"] = 99 };
    public List<CaughtFishEntry> FishInventory { get; set; } = new();
    public Dictionary<string, double> FishMaxWeightRecords { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, int> TreasureInventory { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    // 装备栏当前穿戴状态（v0.94 MC 样式垂钓装备栏）
    public string EquippedFishingRod { get; set; } = "rod_bamboo";
    public string EquippedFishingLine { get; set; } = string.Empty;
    public string EquippedFishingAux { get; set; } = string.Empty;
    public string EquippedFishingBait { get; set; } = "bait_dough";

    public void EnsureInitialized()
    {
        Plots ??= new List<FarmPlotState>();
        SeedInventory ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        FertilizerInventory ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        ProduceInventory ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        DiscoveredFarmCrops ??= new List<string>();
        OwnedFishingGear ??= new List<string> { "rod_bamboo" };
        BaitInventory ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        FishInventory ??= new List<CaughtFishEntry>();
        FishMaxWeightRecords ??= new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        TreasureInventory ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        FarmLevel = Math.Max(1, FarmLevel);
        WaterCanTier = Math.Clamp(WaterCanTier <= 0 ? 1 : WaterCanTier, 1, 3);

        var fresh = Plots.Count == 0;
        while (Plots.Count < FarmCatalog.TotalPlots)
        {
            var idx = Plots.Count;
            Plots.Add(new FarmPlotState
            {
                Index = idx,
                Unlocked = idx < FarmCatalog.InitialUnlockedPlots
            });
        }
        if (Plots.Count > FarmCatalog.TotalPlots)
            Plots.RemoveRange(FarmCatalog.TotalPlots, Plots.Count - FarmCatalog.TotalPlots);

        // Give brand-new farm starter seeds & fertilizer so player can enjoy planting immediately!
        if (fresh)
        {
            AddItem(SeedInventory, "bokchoy", 6);
            AddItem(SeedInventory, "radish", 4);
            AddItem(SeedInventory, "carrot", 2);
            AddItem(FertilizerInventory, "fert_normal", 3);
            LastTickAt = DateTime.Now;
        }
    }

    public static void AddItem(Dictionary<string, int> dict, string key, int delta)
    {
        if (delta == 0 || string.IsNullOrWhiteSpace(key)) return;
        var next = (dict.TryGetValue(key, out var cur) ? cur : 0) + delta;
        if (next <= 0) dict.Remove(key);
        else dict[key] = next;
    }

    public static int GetCount(Dictionary<string, int> dict, string key) =>
        dict.TryGetValue(key, out var cur) ? Math.Max(0, cur) : 0;

    public bool AddFarmExp(int exp)
    {
        if (exp <= 0) return false;
        var leveled = false;
        FarmExp += exp;
        while (FarmExp >= FarmCatalog.ExpForNextLevel(FarmLevel))
        {
            FarmExp -= FarmCatalog.ExpForNextLevel(FarmLevel);
            FarmLevel++;
            leveled = true;
        }
        return leveled;
    }

    public int AdvanceTime(DateTime now, WeatherKind weather)
    {
        EnsureInitialized();
        var elapsedMins = (now - LastTickAt).TotalMinutes;
        if (elapsedMins < 0) { LastTickAt = now; return 0; }
        LastTickAt = now;

        // Rainy weather automatically waters all unlocked outdoor plots!
        if (weather == WeatherKind.Rain)
        {
            var wetUntil = now.AddHours(2.5);
            foreach (var p in Plots)
                if (p.Unlocked && (!p.WateredUntil.HasValue || p.WateredUntil.Value < wetUntil))
                    p.WateredUntil = wetUntil;
        }

        if (elapsedMins < 0.02) return 0;
        var cappedMins = Math.Min(elapsedMins, 48.0 * 60.0); // Support up to 48h offline growth!
        var newlyMatured = 0;

        foreach (var p in Plots)
        {
            if (!p.Unlocked || !p.HasCrop || p.IsMature) continue;
            var wasMature = p.IsMature;

            // Calculate realistic dry/wet growth rate across elapsed interval
            var wet = p.IsWet(now, weather);
            var rate = wet ? 1.0 : 0.65;
            if (p.HasWeed) rate *= 0.90;
            if (p.HasBug) rate *= 0.88;

            p.EffectiveElapsedMinutes += cappedMins * rate;

            var stage = p.GetVisualStage();
            if (stage > p.LastEventStageChecked && stage is >= 1 and <= 3)
            {
                p.LastEventStageChecked = stage;
                if (!p.HasWeed && Random.Shared.NextDouble() < 0.16) p.HasWeed = true;
                if (!p.HasBug && Random.Shared.NextDouble() < 0.14) p.HasBug = true;
            }

            if (!wasMature && p.IsMature) newlyMatured++;
        }

        CheckGiantMutations();
        return newlyMatured;
    }

    private void CheckGiantMutations()
    {
        // Black-soil 2x2 adjacent mature pumpkins or watermelons can mutate into a giant prize crop!
        for (var r = 0; r < FarmCatalog.GridRows - 1; r++)
        {
            for (var c = 0; c < FarmCatalog.GridCols - 1; c++)
            {
                var p0 = Plots[r * FarmCatalog.GridCols + c];
                if (!p0.Unlocked || !p0.IsMature || p0.IsGiant || p0.SoilGrade < 2) continue;
                var def = FarmCatalog.FindCrop(p0.CropId);
                if (!def.CanMutateGiant) continue;

                var p1 = Plots[r * FarmCatalog.GridCols + c + 1];
                var p2 = Plots[(r + 1) * FarmCatalog.GridCols + c];
                var p3 = Plots[(r + 1) * FarmCatalog.GridCols + c + 1];
                if (p1.IsMature && p2.IsMature && p3.IsMature
                    && p1.SoilGrade >= 2 && p2.SoilGrade >= 2 && p3.SoilGrade >= 2
                    && p1.CropId == p0.CropId && p2.CropId == p0.CropId && p3.CropId == p0.CropId
                    && !p1.IsGiant && !p2.IsGiant && !p3.IsGiant)
                {
                    if (Random.Shared.NextDouble() < 0.35)
                    {
                        p0.IsGiant = true;
                        GiantCropsGrown++;
                    }
                }
            }
        }
    }

    public bool TryUnlockPlot(int plotIndex, PetStats stats, out string message)
    {
        EnsureInitialized();
        if (plotIndex < 0 || plotIndex >= Plots.Count) { message = "无效地块"; return false; }
        var p = Plots[plotIndex];
        if (p.Unlocked) { message = "这块菜地已经开垦过啦"; return true; }

        var reqLv = FarmCatalog.GetPlotUnlockRequiredLevel(plotIndex);
        if (FarmLevel < reqLv)
        {
            message = $"开垦第 {plotIndex + 1} 块菜地需要农场等级 Lv.{reqLv}（当前 Lv.{FarmLevel}），多种菜收获升等级吧！";
            return false;
        }
        var price = FarmCatalog.GetPlotUnlockPrice(plotIndex);
        if (stats.Coins < price)
        {
            message = $"开垦第 {plotIndex + 1} 块菜地需要 {price} 币（当前 {stats.Coins} 币）";
            return false;
        }

        stats.Coins -= price;
        p.Unlocked = true;
        AddFarmExp(15);
        message = $"挥锄开垦成功！解锁第 {plotIndex + 1} 块肥沃菜地（已开垦 {Plots.Count(x => x.Unlocked)}/24 块）！";
        return true;
    }

    public bool TryUpgradeSoil(int plotIndex, PetStats stats, out string message)
    {
        EnsureInitialized();
        if (plotIndex < 0 || plotIndex >= Plots.Count) { message = "无效地块"; return false; }
        var p = Plots[plotIndex];
        if (!p.Unlocked) { message = "请先开垦这块荒地"; return false; }
        if (p.SoilGrade >= 2) { message = "这块地已经是最高级「极品黑土」啦！"; return false; }

        var nextGrade = p.SoilGrade + 1;
        var price = FarmCatalog.SoilUpgradePrices[nextGrade];
        if (stats.Coins < price)
        {
            message = $"升级为「{FarmCatalog.SoilGradeNames[nextGrade]}」需要 {price} 币（当前 {stats.Coins} 币）";
            return false;
        }

        stats.Coins -= price;
        p.SoilGrade = nextGrade;
        AddFarmExp(25);
        message = $"第 {plotIndex + 1} 块地升级为「{FarmCatalog.SoilGradeNames[nextGrade]}」！（生长更快、产量更高）";
        return true;
    }

    public bool TryUpgradeWaterCan(PetStats stats, out string message)
    {
        EnsureInitialized();
        if (WaterCanTier >= 3) { message = "水壶已是满级「黄金喷淋壶(整行6格)」！"; return false; }
        var next = WaterCanTier + 1;
        var price = FarmCatalog.WaterCanUpgradePrices[next - 1];
        if (stats.Coins < price)
        {
            message = $"升级「{FarmCatalog.WaterCanNames[next - 1]}」需要 {price} 币（当前 {stats.Coins} 币）";
            return false;
        }
        stats.Coins -= price;
        WaterCanTier = next;
        AddFarmExp(20);
        message = $"农具升级成功！获得「{FarmCatalog.WaterCanNames[next - 1]}」，一次可浇更多块菜地！";
        return true;
    }

    public bool TryPlantSeed(int plotIndex, string cropId, DateTime now, out string message)
    {
        EnsureInitialized();
        if (plotIndex < 0 || plotIndex >= Plots.Count) { message = "无效地块"; return false; }
        var p = Plots[plotIndex];
        if (!p.Unlocked) { message = "请先开垦这块菜地再播种哦"; return false; }
        if (p.HasCrop) { message = "这块地已经种着作物啦"; return false; }

        var def = FarmCatalog.FindCrop(cropId);
        if (GetCount(SeedInventory, def.Id) <= 0)
        {
            message = $"仓库里没有「{def.Name}」种子啦，去杂货铺或点买种子补货吧～";
            return false;
        }

        AddItem(SeedInventory, def.Id, -1);
        p.CropId = def.Id;
        p.PlantedAt = now;
        p.EffectiveElapsedMinutes = 0;
        p.SeasonIndex = 1;
        p.HasWeed = false;
        p.HasBug = false;
        p.IsGiant = false;
        p.LastEventStageChecked = 0;
        AddFarmExp(4);
        message = $"播下「{def.Name}」种子！（预计 {def.FirstSeasonHours:0.#} 小时成熟，记得浇水哦）";
        return true;
    }

    public bool TryBuySeedDirect(string cropId, int qty, PetStats stats, out string message)
    {
        EnsureInitialized();
        var def = FarmCatalog.FindCrop(cropId);
        if (FarmLevel < def.UnlockFarmLevel)
        {
            message = $"「{def.Name}」种子需要农场等级 Lv.{def.UnlockFarmLevel} 解锁（当前 Lv.{FarmLevel}）";
            return false;
        }
        var total = def.SeedPrice * Math.Max(1, qty);
        if (stats.Coins < total)
        {
            message = $"购买「{def.Name}」种子×{qty} 需要 {total} 币（当前 {stats.Coins} 币）";
            return false;
        }
        stats.Coins -= total;
        AddItem(SeedInventory, def.Id, qty);
        message = $"购入「{def.Name}」种子×{qty}，已存入统一仓库！";
        return true;
    }

    public bool TryBuyFertilizerDirect(string fertId, int qty, PetStats stats, out string message)
    {
        EnsureInitialized();
        var def = FarmCatalog.FindFertilizer(fertId);
        var total = def.Price * Math.Max(1, qty);
        if (stats.Coins < total)
        {
            message = $"购买「{def.Name}」×{qty} 需要 {total} 币（当前 {stats.Coins} 币）";
            return false;
        }
        stats.Coins -= total;
        AddItem(FertilizerInventory, def.Id, qty);
        message = $"购入「{def.Name}」×{qty}，已存入统一仓库！";
        return true;
    }

    /// <summary>按水壶等级浇水：Lv1=1格，Lv2=相邻3格，Lv3=整行6格！返回本次浇湿的地块索引列表</summary>
    public List<int> WaterPlots(int centerIndex, DateTime now, out string message)
    {
        EnsureInitialized();
        var targets = new List<int>();
        if (centerIndex < 0 || centerIndex >= Plots.Count) { message = "无效地块"; return targets; }

        var row = centerIndex / FarmCatalog.GridCols;
        var col = centerIndex % FarmCatalog.GridCols;
        if (WaterCanTier >= 3)
        {
            for (var c = 0; c < FarmCatalog.GridCols; c++) targets.Add(row * FarmCatalog.GridCols + c);
        }
        else if (WaterCanTier == 2)
        {
            for (var dc = -1; dc <= 1; dc++)
            {
                var nc = col + dc;
                if (nc is >= 0 and < FarmCatalog.GridCols) targets.Add(row * FarmCatalog.GridCols + nc);
            }
        }
        else
        {
            targets.Add(centerIndex);
        }

        var watered = new List<int>();
        var until = now.AddHours(4.0);
        foreach (var idx in targets)
        {
            var p = Plots[idx];
            if (!p.Unlocked) continue;
            p.WateredUntil = until;
            if (p.HasCrop && !p.IsMature)
                p.EffectiveElapsedMinutes += 6.0; // instant cozy watering boost!
            watered.Add(idx);
        }

        if (watered.Count > 0) AddFarmExp(watered.Count * 2);
        message = watered.Count > 1
            ? $"用「{FarmCatalog.WaterCanNames[WaterCanTier - 1]}」一口气浇湿了 {watered.Count} 块菜地！"
            : "哗啦啦～给菜地浇透清水啦（保持湿润 4 小时）！";
        return watered;
    }

    public bool TryCleanPlot(int plotIndex, PetStats stats, out string message)
    {
        EnsureInitialized();
        if (plotIndex < 0 || plotIndex >= Plots.Count) { message = "无效地块"; return false; }
        var p = Plots[plotIndex];
        if (!p.HasWeed && !p.HasBug) { message = "这块地很干净，没有杂草和虫子哦"; return false; }

        var parts = new List<string>();
        if (p.HasWeed) { p.HasWeed = false; parts.Add("除草"); }
        if (p.HasBug) { p.HasBug = false; parts.Add("捉虫"); }
        var lvUp = AddFarmExp(8);
        stats.EarnCoins(4);
        message = $"完成{string.Join("并", parts)}！农场经验 +8 · +4 币" + (lvUp ? $"（农场升级 Lv.{FarmLevel}！）" : "");
        return true;
    }

    public bool TryApplyFertilizer(int plotIndex, string fertId, out string message)
    {
        EnsureInitialized();
        if (plotIndex < 0 || plotIndex >= Plots.Count) { message = "无效地块"; return false; }
        var p = Plots[plotIndex];
        if (!p.Unlocked || !p.HasCrop) { message = "先在这块地种上菜再施肥哦"; return false; }
        if (p.IsMature) { message = "作物已经成熟啦，直接采摘吧！"; return false; }

        var fDef = FarmCatalog.FindFertilizer(fertId);
        if (GetCount(FertilizerInventory, fDef.Id) <= 0)
        {
            message = $"仓库里没有「{fDef.Name}」啦，请先购买补货～";
            return false;
        }

        AddItem(FertilizerInventory, fDef.Id, -1);
        p.EffectiveElapsedMinutes += fDef.ReduceMinutes;
        AddFarmExp(5);
        CheckGiantMutations();
        message = p.IsMature
            ? $"施下「{fDef.Name}」后，作物瞬间成熟挂果啦！快收获吧～"
            : $"施下「{fDef.Name}」，缩短成长 {fDef.ReduceMinutes / 60.0:0.#} 小时（剩余 {FarmCatalog.FormatDurationShort(p.GetRemainingTime())}）！";
        return true;
    }

    public bool TryHarvestPlot(int plotIndex, PetStats stats, out string cropId, out int yieldCount, out FarmCropQuality quality, out string message)
    {
        EnsureInitialized();
        cropId = string.Empty;
        yieldCount = 0;
        quality = FarmCropQuality.Normal;

        if (plotIndex < 0 || plotIndex >= Plots.Count) { message = "无效地块"; return false; }
        var p = Plots[plotIndex];
        if (!p.Unlocked || !p.HasCrop || !p.IsMature) { message = "这块地的作物还没成熟呢"; return false; }

        var def = FarmCatalog.FindCrop(p.CropId);
        cropId = def.Id;
        var soilYieldBonus = p.SoilGrade switch { 2 => 1.30, 1 => 1.15, _ => 1.0 };
        var penalty = (p.HasWeed ? 0.85 : 1.0) * (p.HasBug ? 0.85 : 1.0);
        yieldCount = Math.Max(1, (int)Math.Round(def.BaseYield * soilYieldBonus * penalty));
        if (p.IsGiant) yieldCount *= 3;

        var goldChance = p.IsGiant ? 0.90 : (p.SoilGrade == 2 ? 0.32 : (p.SoilGrade == 1 ? 0.14 : 0.05));
        var silverChance = p.SoilGrade == 2 ? 0.45 : (p.SoilGrade == 1 ? 0.32 : 0.18);
        var roll = Random.Shared.NextDouble();
        quality = roll < goldChance ? FarmCropQuality.Gold : (roll < goldChance + silverChance ? FarmCropQuality.Silver : FarmCropQuality.Normal);

        var storageKey = quality switch
        {
            FarmCropQuality.Gold => $"{def.Id}:gold",
            FarmCropQuality.Silver => $"{def.Id}:silver",
            _ => def.Id
        };
        AddItem(ProduceInventory, storageKey, yieldCount);
        if (!DiscoveredFarmCrops.Contains(def.Id, StringComparer.OrdinalIgnoreCase))
            DiscoveredFarmCrops.Add(def.Id);

        TotalHarvestedCount += yieldCount;
        var lvUp = AddFarmExp(def.HarvestExp + (p.IsGiant ? 40 : 0));
        stats.AddBond(2);
        stats.RecordOrderProgress("harvest", 1);

        var qLabel = quality switch { FarmCropQuality.Gold => "★金星", FarmCropQuality.Silver => "☆银星", _ => "" };
        var giantTag = p.IsGiant ? "【巨型变异】" : "";

        // QQ Farm Multi-Season Crop regrowth!
        if (!p.IsGiant && p.SeasonIndex < def.TotalSeasons)
        {
            p.SeasonIndex++;
            p.EffectiveElapsedMinutes = 0;
            p.HasWeed = false;
            p.HasBug = false;
            p.LastEventStageChecked = 1;
            message = $"收获 {giantTag}{qLabel}「{def.Name}」×{yieldCount}（已入统一仓库）！多季作物自动进入第 {p.SeasonIndex}/{def.TotalSeasons} 季！" + (lvUp ? $" 农场升级 Lv.{FarmLevel}!" : "");
        }
        else
        {
            p.CropId = string.Empty;
            p.PlantedAt = null;
            p.EffectiveElapsedMinutes = 0;
            p.SeasonIndex = 1;
            p.HasWeed = false;
            p.HasBug = false;
            p.IsGiant = false;
            p.LastEventStageChecked = 0;
            message = $"丰收 {giantTag}{qLabel}「{def.Name}」×{yieldCount}（已存入仓库）！农场经验 +{def.HarvestExp}" + (lvUp ? $"（农场晋升 Lv.{FarmLevel}！）" : "");
        }

        return true;
    }

    public int GetTotalProduceCount(string cropId) =>
        GetCount(ProduceInventory, cropId)
        + GetCount(ProduceInventory, $"{cropId}:silver")
        + GetCount(ProduceInventory, $"{cropId}:gold");
}
