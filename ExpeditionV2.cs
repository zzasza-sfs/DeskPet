namespace DeskPet;

internal enum ExpeditionTier { Normal, Deep, Secret }
internal enum ExpeditionStrategy { Steady, Treasure, Encounter }

internal sealed record ExpeditionRegionDef(
    string Id,
    string Name,
    string ThemeTag,
    string[] Places,
    string[] SouvenirIds,
    string[] HiddenFurnitureIds,
    string RecommendedGearId,
    string[] DropCropIds,
    string Description);

internal sealed record ExpeditionGearDef(
    string Id,
    string Name,
    int Price,
    string CounterRegionId,
    double CoinBoost,
    double RareBoost,
    string Summary);

internal sealed record ExpeditionTelegramDef(
    string Id,
    string Title,
    string Message,
    string ChoiceALabel,
    string ChoiceAResult,
    int CoinsA,
    double RareBoostA,
    string? CropRewardA,
    string ChoiceBLabel,
    string ChoiceBResult,
    int CoinsB,
    double RareBoostB,
    string? CropRewardB);

internal sealed record ExpeditionStatsProfile(
    int Stamina,
    int Curiosity,
    int Luck,
    double TotalCoinBonus,
    double TotalRareBonus);

internal sealed record RoomSetBonusDef(
    string Id,
    string Name,
    string[] RequiredItemIds,
    double WorkCoinBonus,
    double ExpeditionRareBonus,
    double SleepHealthBonus,
    string EffectSummary);

internal static class ExpeditionV2Catalog
{
    public static readonly ExpeditionRegionDef[] Regions =
    {
        new("coast", "海风群岛", "海洋与市集",
            new[] { "海风海岸", "雾港码头", "烈阳峡谷" },
            new[] { "shell", "compass", "feather" },
            new[] { "ship_bottle", "lucky_cat" },
            "radar",
            new[] { "tomato", "mint" },
            "海风、码头与峡谷 · 盛产航海纪念品与雾港瓶中帆船"),

        new("neon", "霓虹电玩都市", "赛博与爵士",
            new[] { "电玩商店街", "午夜车站", "爵士旧书街" },
            new[] { "gameboy", "ticket", "vinyl" },
            new[] { "cyber_poster", "lucky_cat" },
            "radar",
            new[] { "coffee", "mint" },
            "复古街机街与午夜列车 · 掉落限定赛博霓虹海报"),

        new("star", "星光秘境", "矿洞与天文",
            new[] { "星光矿洞", "银河天文台", "萤火森林" },
            new[] { "crystal", "starbottle", "mushroom" },
            new[] { "star_projector" },
            "headlamp",
            new[] { "mushroom", "succulent" },
            "星屑矿洞与银河天文台 · 掉落限定银河星空投影仪"),

        new("retro", "治愈和风乡", "樱花与雪国",
            new[] { "樱吹雪神社", "云端茶屋", "雪国小镇" },
            new[] { "sakura", "teapot", "snowglobe" },
            new[] { "sakura_bonsai", "lantern_scroll" },
            "thermos",
            new[] { "sakura", "coffee" },
            "樱花神社、茶屋与雪国 · 掉落限定樱花盆景与灯笼挂轴")
    };

    public static readonly ExpeditionGearDef[] Gears =
    {
        new("none",     "轻装出发",   0,   "",      0.00, 0.00, "默认不带工具"),
        new("headlamp", "星光探洞灯", 65,  "star",  0.10, 0.12, "星光秘境克制：秘宝与隐藏家具率大增"),
        new("thermos",  "暖心保温杯", 65,  "retro", 0.10, 0.12, "治愈和风乡克制：雪国与神社收益大增"),
        new("radar",    "像素寻宝仪", 75,  "neon",  0.14, 0.10, "群岛与霓虹都市克制：金币与稀有掉落双升")
    };

    public static readonly ExpeditionTelegramDef[] Telegrams =
    {
        new("fork_cave", "旅途电报 · 岔路微光",
            "滴滴！我在半路发现了两条岔路：左边是闪着像素星光的晶洞，右边是挂着风铃的小茶摊，要往哪边走？",
            "深入晶洞探宝", "在晶洞里撬出一小袋发光晶石和稀有孢子！（+18币 · 秘宝率↑）", 18, 0.14, "mushroom",
            "逛逛风铃茶摊", "茶摊老板请我喝热茶还送了一把咖啡豆和路费！（+26币 · 咖啡豆+1）", 26, 0.06, "coffee"),

        new("merchant", "旅途电报 · 像素游商",
            "滴滴！遇到背着大包裹的旅行像素商贩，他愿意帮我免费指一条近路，或跟我交换藏宝图碎片！",
            "交换藏宝图", "照着藏宝图找到了隐藏储物盒，带回限定家具的几率飙升！（+12币 · 秘宝率↑↑）", 12, 0.22, "succulent",
            "走近路搜金币", "沿途捡到一整串亮晶晶的像素金币！（+32币）", 32, 0.04, null),

        new("sakura_wind", "旅途电报 · 樱花阵风",
            "滴滴！突然吹来一阵暖呼呼的花瓣风，树梢上卡着一个闪光小盒子，下面草丛里也在沙沙响！",
            "爬树拿小盒", "拿到闪光盲盒，感觉这次能带回特别稀有的纪念品！（+15币 · 樱花+1）", 15, 0.18, "sakura",
            "翻翻草丛", "是一只抱着薄荷叶和金币袋的小刺猬分了我一半！（+24币 · 薄荷+1）", 24, 0.08, "mint"),

        new("arcade_boss", "旅途电报 · 街头挑战",
            "滴滴！路过一台发光的街头像素机台，围观群众起哄让我挑战高分榜，要不要露一手？",
            "上台破纪录", "一币通关赢下奖金与限定贴纸！（+30币 · 秘宝率↑）", 30, 0.12, null,
            "低调逛二手摊", "在旁边旧物摊淘到了稀奇小零件与种子！（+14币 · 秘宝率↑↑）", 14, 0.20, "coffee")
    };

    public static readonly RoomSetBonusDef[] RoomSets =
    {
        new("set_wafuu", "和风治愈雅居",
            new[] { "sakura_bonsai", "lantern_scroll", "souv_sakura" },
            WorkCoinBonus: 0.06, ExpeditionRareBonus: 0.08, SleepHealthBonus: 0.3,
            "打工金币 +6% · 探险稀有 +8% · 睡眠恢复 +0.3/分"),

        new("set_star", "银河观星秘室",
            new[] { "star_projector", "painting", "souv_starbottle" },
            WorkCoinBonus: 0.05, ExpeditionRareBonus: 0.10, SleepHealthBonus: 0.2,
            "打工金币 +5% · 探险稀有 +10% · 睡眠恢复 +0.2/分"),

        new("set_cyber", "霓虹电玩角",
            new[] { "cyber_poster", "arcade", "neon_sign" },
            WorkCoinBonus: 0.10, ExpeditionRareBonus: 0.05, SleepHealthBonus: 0.0,
            "打工金币 +10% · 探险稀有 +5%"),

        new("set_harbor", "海风招财集市",
            new[] { "ship_bottle", "lucky_cat", "souv_compass" },
            WorkCoinBonus: 0.08, ExpeditionRareBonus: 0.08, SleepHealthBonus: 0.1,
            "打工金币 +8% · 探险稀有 +8% · 睡眠恢复 +0.1/分")
    };

    public static ExpeditionRegionDef FindRegion(string? id)
    {
        foreach (var r in Regions)
            if (string.Equals(r.Id, id, StringComparison.OrdinalIgnoreCase)) return r;
        return Regions[0];
    }

    public static ExpeditionGearDef FindGear(string? id)
    {
        foreach (var g in Gears)
            if (string.Equals(g.Id, id, StringComparison.OrdinalIgnoreCase)) return g;
        return Gears[0];
    }

    public static ExpeditionTelegramDef FindTelegram(string? id)
    {
        foreach (var t in Telegrams)
            if (string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase)) return t;
        return Telegrams[0];
    }

    public static string TierLabel(ExpeditionTier tier) => tier switch
    {
        ExpeditionTier.Secret => "隐藏秘境",
        ExpeditionTier.Deep => "深度远征",
        _ => "普通探索"
    };

    public static string StrategyLabel(ExpeditionStrategy s) => s switch
    {
        ExpeditionStrategy.Treasure => "秘宝寻踪",
        ExpeditionStrategy.Encounter => "奇遇优先",
        _ => "稳健搜刮"
    };

    public static bool IsTierUnlocked(int regionProgress, ExpeditionTier tier) => tier switch
    {
        ExpeditionTier.Secret => regionProgress >= 100,
        ExpeditionTier.Deep => regionProgress >= 40,
        _ => true
    };

    public static ExpeditionStatsProfile ComputeStatsProfile(
        PetStats stats,
        RoomLayout layout,
        string regionId,
        ExpeditionTier tier,
        ExpeditionStrategy strategy)
    {
        var stamina = Math.Clamp((int)Math.Round(stats.Health * 0.55 + stats.Hunger * 0.45), 10, 100);
        var curiosity = Math.Clamp(25 + stats.BondLevel * 9 + (layout.IsItemPlaced("bookshelf") ? 10 : 0) + (layout.IsItemPlaced("adventure_board") ? 8 : 0), 10, 100);
        var cozy = layout.ComputeCozy(stats);
        var activeSets = layout.GetActiveRoomSets();
        var setRare = activeSets.Sum(s => s.ExpeditionRareBonus);
        var luck = Math.Clamp(20 + cozy.DisplayedSouvenirs * 6 + stats.DiscoveredCrops.Count * 5 + activeSets.Count * 10, 10, 100);

        var gear = FindGear(stats.ActiveExpeditionGear);
        var gearCounterMatch = !string.IsNullOrEmpty(gear.CounterRegionId)
                               && (string.Equals(gear.CounterRegionId, regionId, StringComparison.OrdinalIgnoreCase)
                                   || (gear.Id == "radar" && regionId == "coast"));

        var coinBonus = (stamina >= 75 ? 0.12 : 0.0)
                        + gear.CoinBoost * (gearCounterMatch ? 1.5 : 1.0)
                        + (strategy == ExpeditionStrategy.Steady ? 0.25 : 0.0)
                        + (tier == ExpeditionTier.Secret ? 0.45 : (tier == ExpeditionTier.Deep ? 0.20 : 0.0));

        var rareBonus = (curiosity / 500.0) + (luck / 600.0)
                        + setRare
                        + gear.RareBoost * (gearCounterMatch ? 1.6 : 1.0)
                        + (strategy == ExpeditionStrategy.Treasure ? 0.18 : 0.0)
                        + (tier == ExpeditionTier.Secret ? 0.25 : (tier == ExpeditionTier.Deep ? 0.10 : 0.0));

        return new ExpeditionStatsProfile(stamina, curiosity, luck, Math.Round(coinBonus, 2), Math.Round(rareBonus, 2));
    }
}
