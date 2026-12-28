namespace DeskPet;

internal enum FishRarity { Common, Classic, Scarce, Legendary }

internal enum FishFightStyle { Gentle, Darter, HeavyPull, FrenziedKing }

internal sealed record RiverFishDef(
    string Id,
    string Name,
    FishRarity Rarity,
    FishFightStyle FightStyle,
    string IconRelPath,
    int MinWeightGrams,
    int MaxWeightGrams,
    double MinLengthCm,
    double MaxLengthCm,
    int BaseSellPrice,
    DayTimePhase[]? PreferredPhases,
    string[] PreferredBaitIds,
    string HabitatNote);

internal sealed record CoopFishingPerk(
    string VisitorId,
    string Name,
    string SpriteRelPath,
    string PerkTitle,
    double BiteSpeedBonus,
    double GreenBarBonus,
    double RareBonus,
    double BigWeightBonus,
    string CheerLine);

internal sealed record FishingLoadoutStats(
    double BiteSpeedBonus,
    double GreenZoneRatio,
    double RareFishBonus,
    double BigFishBonus,
    double DoubleCatchChance,
    bool NightFloatBonusActive,
    string SummaryText);

internal sealed record FishingCatchResult(
    RiverFishDef Def,
    CaughtFishEntry Entry,
    CaughtFishEntry? BonusSecondEntry,
    bool IsNewSpecies,
    string BaitUsedName);

internal static class RiverFishCatalog
{
    // Exact 24 pure freshwater river & hill-lake fish species (ZERO saltwater / sea fish!)
    public static readonly RiverFishDef[] All =
    {
        // --- 8 常见河鱼 (Common, ~62% base weight) ---
        new("pseudorasbora", "麦穗鱼", FishRarity.Common, FishFightStyle.Gentle, "fishing/fish_pseudorasbora.png",
            15, 48, 6.0, 11.5, 6, null, new[] { "bait_dough" }, "浅水草丛常见的小型溪鱼"),
        new("bleak", "白条鱼", FishRarity.Common, FishFightStyle.Darter, "fishing/fish_bleak.png",
            25, 85, 9.0, 16.5, 7, new[] { DayTimePhase.Morning, DayTimePhase.Day }, new[] { "bait_dough" }, "水面成群游弋的银白小鱼"),
        new("crucian", "小河鲫", FishRarity.Common, FishFightStyle.Gentle, "fishing/fish_crucian.png",
            90, 360, 13.0, 25.0, 11, null, new[] { "bait_dough", "bait_redworm" }, "鲜美家常河鲫，清炖汤头奶白"),
        new("loach", "泥鳅", FishRarity.Common, FishFightStyle.Gentle, "fishing/fish_loach.png",
            35, 120, 11.0, 21.0, 9, new[] { DayTimePhase.Dusk, DayTimePhase.Night }, new[] { "bait_redworm" }, "藏在湖底软泥里的滑溜小河鲜"),
        new("chub", "溪哥", FishRarity.Common, FishFightStyle.Darter, "fishing/fish_chub.png",
            45, 140, 10.5, 19.0, 9, new[] { DayTimePhase.Morning, DayTimePhase.Day }, new[] { "bait_dough", "bait_redworm" }, "山溪汇入湖口处活跃的清澈鱼儿"),
        new("opsariichthys", "马口鱼", FishRarity.Common, FishFightStyle.Darter, "fishing/fish_opsariichthys.png",
            55, 195, 12.0, 22.0, 12, new[] { DayTimePhase.Morning, DayTimePhase.Day }, new[] { "bait_redworm" }, "身披青橙彩纹的洁净溪流精灵"),
        new("culter", "翘嘴鲌", FishRarity.Common, FishFightStyle.Darter, "fishing/fish_culter.png",
            180, 680, 20.0, 37.0, 15, new[] { DayTimePhase.Morning, DayTimePhase.Dusk }, new[] { "bait_redworm", "bait_loach" }, "中上层冲刺迅猛的银白掠食河鱼"),
        new("pelteobagrus", "黄颡鱼(黄辣丁)", FishRarity.Common, FishFightStyle.Gentle, "fishing/fish_pelteobagrus.png",
            100, 380, 14.0, 26.0, 14, new[] { DayTimePhase.Dusk, DayTimePhase.Night }, new[] { "bait_redworm" }, "黄昏与夜晚最爱开口的金黄嫩河鱼"),

        // --- 8 经典河鲜 (Classic, ~26% base weight) ---
        new("grass_carp", "大草鱼", FishRarity.Classic, FishFightStyle.HeavyPull, "fishing/fish_grass_carp.png",
            950, 4800, 42.0, 82.0, 24, null, new[] { "bait_corn", "bait_dough" }, "力道浑厚的经典草食大河鱼"),
        new("red_carp", "红鲤鱼", FishRarity.Classic, FishFightStyle.HeavyPull, "fishing/fish_red_carp.png",
            720, 3700, 35.0, 68.0, 26, new[] { DayTimePhase.Morning, DayTimePhase.Dusk }, new[] { "bait_corn", "bait_dough" }, "红鳞映水、寓意吉庆的野生红鲤"),
        new("bighead", "花鲢(胖头鱼)", FishRarity.Classic, FishFightStyle.HeavyPull, "fishing/fish_bighead.png",
            1250, 5600, 45.0, 84.0, 28, null, new[] { "bait_dough", "bait_corn" }, "鱼头肥美的深湖大胖头，剁椒一绝"),
        new("silver_carp", "白鲢", FishRarity.Classic, FishFightStyle.Darter, "fishing/fish_silver_carp.png",
            920, 3900, 40.0, 72.0, 22, new[] { DayTimePhase.Day }, new[] { "bait_dough" }, "受惊会跃出水面的银白滤食大鱼"),
        new("bream", "鳊鱼(武昌鱼)", FishRarity.Classic, FishFightStyle.Gentle, "fishing/fish_bream.png",
            460, 1680, 26.0, 45.0, 23, new[] { DayTimePhase.Morning, DayTimePhase.Day }, new[] { "bait_corn", "bait_redworm" }, "体宽肉嫩的江南名河鲜"),
        new("snakehead", "黑鱼(乌鳢)", FishRarity.Classic, FishFightStyle.HeavyPull, "fishing/fish_snakehead.png",
            880, 4100, 38.0, 75.0, 30, new[] { DayTimePhase.Dusk, DayTimePhase.Night }, new[] { "bait_loach", "bait_redworm" }, "潜伏荷叶阴影下的凶猛河中猎手"),
        new("perch", "河鲈", FishRarity.Classic, FishFightStyle.Darter, "fishing/fish_perch.png",
            360, 1380, 24.0, 42.0, 25, new[] { DayTimePhase.Morning, DayTimePhase.Dusk }, new[] { "bait_redworm", "bait_loach" }, "竖纹分明、肉质蒜瓣的冷水河鲈"),
        new("catfish", "土鲶鱼", FishRarity.Classic, FishFightStyle.HeavyPull, "fishing/fish_catfish.png",
            780, 3500, 36.0, 70.0, 26, new[] { DayTimePhase.Dusk, DayTimePhase.Night }, new[] { "bait_redworm", "bait_loach" }, "夜幕降临后沿着湖底巡游的长须大鲶"),

        // --- 5 稀缺大鱼 (Scarce Large, ~10% base weight — 明显低概率) ---
        new("mandarin", "鳜鱼(桂鱼)", FishRarity.Scarce, FishFightStyle.Darter, "fishing/fish_mandarin.png",
            680, 2750, 30.0, 55.0, 54, new[] { DayTimePhase.Morning, DayTimePhase.Dusk }, new[] { "bait_loach" }, "「桃花流水鳜鱼肥」，清蒸极品稀缺河鲜"),
        new("lenok", "细鳞鲑", FishRarity.Scarce, FishFightStyle.Darter, "fishing/fish_lenok.png",
            820, 3100, 34.0, 59.0, 58, new[] { DayTimePhase.Morning }, new[] { "bait_redworm", "bait_loach" }, "只栖息在山泉冷水深湾的珍稀冷水性河鱼"),
        new("trout", "虹鳟", FishRarity.Scarce, FishFightStyle.Darter, "fishing/fish_trout.png",
            940, 3650, 36.0, 65.0, 60, new[] { DayTimePhase.Morning, DayTimePhase.Day }, new[] { "bait_loach", "bait_redworm" }, "身带粉红彩虹侧线的清冽冷水名鱼"),
        new("giant_catfish", "大口鲶", FishRarity.Scarce, FishFightStyle.HeavyPull, "fishing/fish_giant_catfish.png",
            2500, 9600, 58.0, 108.0, 68, new[] { DayTimePhase.Night, DayTimePhase.Dusk }, new[] { "bait_loach" }, "深潭潜伏的巨口大鲶，拉力沉重惊人"),
        new("river_eel", "野生河鳗", FishRarity.Scarce, FishFightStyle.Darter, "fishing/fish_river_eel.png",
            720, 2450, 52.0, 94.0, 66, new[] { DayTimePhase.Night, DayTimePhase.Dusk }, new[] { "bait_redworm", "bait_loach" }, "星月之下才现身洄游的珍贵野生青鳗"),

        // --- 3 传说河鱼王 (Legendary River Kings, ~2% base weight — 极低概率巨物!) ---
        new("king_black_carp", "深潭百斤大青鱼王", FishRarity.Legendary, FishFightStyle.FrenziedKing, "fishing/fish_king_black_carp.png",
            12500, 38500, 106.0, 158.0, 175, new[] { DayTimePhase.Dusk, DayTimePhase.Night }, new[] { "bait_corn", "bait_loach" }, "镇守小山丘湖心深潭的传奇巨物螺蛳青！"),
        new("king_gold_carp", "黄金野生大鲤王", FishRarity.Legendary, FishFightStyle.FrenziedKing, "fishing/fish_king_gold_carp.png",
            6800, 16500, 78.0, 118.0, 160, new[] { DayTimePhase.Morning, DayTimePhase.Dusk }, new[] { "bait_corn" }, "通体鎏金鳞甲闪耀的百年野生锦鲤王！"),
        new("king_elu", "巨型鳡鱼(水老虎)", FishRarity.Legendary, FishFightStyle.FrenziedKing, "fishing/fish_king_elu.png",
            9800, 28500, 96.0, 148.0, 190, new[] { DayTimePhase.Morning, DayTimePhase.Day, DayTimePhase.Dusk }, new[] { "bait_loach" }, "淡水流域顶级掠食巨兽，中钩瞬爆极速冲刺！")
    };

    // Pure gameplay co-op neighbor bonuses (100% consistent with Room VisitorSocial.cs personas!)
    public static readonly CoopFishingPerk[] CoopPartners =
    {
        new("cat",      "阿橘",   "visitors/visitor_cat.png",      "流浪小橘猫 · 闻鱼咬钩+18%",     0.18, 0.04, 0.03, 0.00, "喵呜！浮漂晃动了，准备提竿喵！"),
        new("pigeon",   "咕咕",   "visitors/visitor_pigeon.png",   "探险邮差鸽 · 高空侦察稀有+8%",   0.06, 0.03, 0.08, 0.04, "咕咕！顺路送信俯瞰到湖心下面有大货！"),
        new("snowman",  "绒绒",   "visitors/visitor_snowman.png",  "雪国小雪宝 · 冰泉亲和绿区+10%",  0.04, 0.10, 0.05, 0.05, "叮铃～雪宝最喜欢清凉湖水啦，细鳞鲑和虹鳟正在靠近！"),
        new("fox",      "阿九",   "visitors/visitor_fox.png",      "电玩小赤狐 · 疾手控线绿区+14%",  0.10, 0.14, 0.03, 0.00, "护目镜锁定目标！按住节奏控线，这条跑不掉！"),
        new("shiba",    "布丁柴", "visitors/visitor_shiba.png",    "爵士小柴犬 · 节拍助威重量+16%",  0.05, 0.06, 0.04, 0.16, "汪呜♪ 跟着爵士节拍把巨物拉上岸！"),
        new("hedgehog", "刺球球", "visitors/visitor_hedgehog.png", "花房小刺猬 · 鲜叶打窝稀有+6%",   0.08, 0.05, 0.06, 0.06, "沙沙～用花房嫩菜叶碎打窝，鱼群都聚过来啦！")
    };

    public static RiverFishDef Find(string? id) =>
        All.FirstOrDefault(f => string.Equals(f.Id, id, StringComparison.OrdinalIgnoreCase)) ?? All[2];

    public static CoopFishingPerk? FindCoop(string? visitorId) =>
        string.IsNullOrWhiteSpace(visitorId)
            ? null
            : CoopPartners.FirstOrDefault(c => string.Equals(c.VisitorId, visitorId, StringComparison.OrdinalIgnoreCase));

    public static string RarityLabel(FishRarity r) => r switch
    {
        FishRarity.Legendary => "传说河鱼王",
        FishRarity.Scarce    => "稀缺大鱼",
        FishRarity.Classic   => "经典河鲜",
        _                    => "常见河鱼"
    };

    public static string RarityColorHex(FishRarity r) => r switch
    {
        FishRarity.Legendary => "#D98A14",
        FishRarity.Scarce    => "#7C45B8",
        FishRarity.Classic   => "#2C73B8",
        _                    => "#4C7A42"
    };

    public static FishingLoadoutStats ComputeLoadoutStats(FarmState farm, DayTimePhase phase, WeatherKind weather, string? coopVisitorId)
    {
        farm.EnsureInitialized();
        var rod = VillageStoreCatalog.FindGear(farm.EquippedFishingRod) ?? VillageStoreCatalog.FishingGear[0];
        var line = VillageStoreCatalog.FindGear(farm.EquippedFishingLine);
        var aux = VillageStoreCatalog.FindGear(farm.EquippedFishingAux);
        var bait = VillageStoreCatalog.FindBait(farm.EquippedFishingBait);
        var coop = FindCoop(coopVisitorId);

        var bite = rod.BiteSpeedBonus + (line?.BiteSpeedBonus ?? 0) + (aux?.BiteSpeedBonus ?? 0) + (coop?.BiteSpeedBonus ?? 0);
        var greenBonus = rod.GreenBarBonus + (line?.GreenBarBonus ?? 0) + (aux?.GreenBarBonus ?? 0) + (coop?.GreenBarBonus ?? 0);
        var rare = rod.RareFishBonus + (line?.RareFishBonus ?? 0) + (aux?.RareFishBonus ?? 0) + bait.RareFishBonus + (coop?.RareBonus ?? 0);
        var big = bait.BigFishBonus + (coop?.BigWeightBonus ?? 0);

        var nightFloatActive = string.Equals(line?.Id, "line_glow", StringComparison.OrdinalIgnoreCase)
                               && phase is DayTimePhase.Dusk or DayTimePhase.Night;
        if (nightFloatActive)
        {
            bite += 0.14;
            rare += 0.14;
        }
        if (weather == WeatherKind.Rain)
        {
            bite += 0.08;
            rare += 0.06;
        }

        var greenRatio = Math.Clamp(0.22 + greenBonus * 0.42, 0.20, 0.46);
        var doubleChance = string.Equals(aux?.Id, "aux_net", StringComparison.OrdinalIgnoreCase) ? 0.12 : 0.0;

        var parts = new List<string>
        {
            $"咬钩 +{(int)Math.Round(bite * 100)}%",
            $"控鱼绿区 {(int)Math.Round(greenRatio * 100)}%",
            $"稀有加持 +{(int)Math.Round(rare * 100)}%"
        };
        if (nightFloatActive) parts.Add("夜光漂生效!");
        if (doubleChance > 0) parts.Add("抄网12%双鱼");

        return new FishingLoadoutStats(bite, greenRatio, rare, big, doubleChance, nightFloatActive, string.Join(" · ", parts));
    }

    /// <summary>
    /// Roll a pure freshwater river fish honoring strict rarity probabilities:
    /// Big/rare/legendary species have genuinely low catch rates, improved gradually by gear/bait/time/co-op.
    /// </summary>
    public static RiverFishDef RollRiverFishSpecies(FarmState farm, DayTimePhase phase, WeatherKind weather, string? coopVisitorId, Random? rng = null)
    {
        rng ??= Random.Shared;
        var stats = ComputeLoadoutStats(farm, phase, weather, coopVisitorId);
        var baitId = farm.EquippedFishingBait;

        // Strict rarity tier probabilities:
        // Base: Legendary 1.8%, Scarce 9.2%, Classic 27%, Common 62%
        // Max endgame loadout still keeps Legendary genuinely thrilling (~5.8%) & Scarce (~17%)!
        var pLeg = Math.Clamp(0.018 + stats.RareFishBonus * 0.055, 0.015, 0.065);
        var pScarce = Math.Clamp(0.092 + stats.RareFishBonus * 0.12, 0.08, 0.21);
        var pClassic = Math.Clamp(0.27 + stats.RareFishBonus * 0.08, 0.24, 0.36);

        var r = rng.NextDouble();
        FishRarity tier;
        if (r < pLeg) tier = FishRarity.Legendary;
        else if (r < pLeg + pScarce) tier = FishRarity.Scarce;
        else if (r < pLeg + pScarce + pClassic) tier = FishRarity.Classic;
        else tier = FishRarity.Common;

        var candidates = All.Where(f => f.Rarity == tier).ToList();
        var weights = new double[candidates.Count];
        var sum = 0.0;
        for (var i = 0; i < candidates.Count; i++)
        {
            var f = candidates[i];
            var w = 1.0;
            if (f.PreferredPhases is not null && f.PreferredPhases.Contains(phase)) w *= 1.65;
            if (f.PreferredBaitIds.Contains(baitId, StringComparer.OrdinalIgnoreCase)) w *= 1.85;
            weights[i] = w;
            sum += w;
        }

        var pick = rng.NextDouble() * sum;
        var acc = 0.0;
        for (var i = 0; i < candidates.Count; i++)
        {
            acc += weights[i];
            if (pick <= acc) return candidates[i];
        }
        return candidates[^1];
    }

    /// <summary>Finalize a caught river fish into unified storage, consuming 1 equipped bait & checking PB weight.</summary>
    public static FishingCatchResult CommitCatch(RiverFishDef def, PetStats stats, DayTimePhase phase, WeatherKind weather, string? coopVisitorId, Random? rng = null)
    {
        rng ??= Random.Shared;
        var farm = stats.Farm;
        farm.EnsureInitialized();
        var loadout = ComputeLoadoutStats(farm, phase, weather, coopVisitorId);

        // Consume 1 bait (if equipped bait runs dry, auto-switch back to free dough bait smoothly)
        var baitDef = VillageStoreCatalog.FindBait(farm.EquippedFishingBait);
        if (FarmState.GetCount(farm.BaitInventory, baitDef.Id) > 0)
        {
            FarmState.AddItem(farm.BaitInventory, baitDef.Id, -1);
            if (FarmState.GetCount(farm.BaitInventory, baitDef.Id) <= 0 && !string.Equals(baitDef.Id, "bait_dough", StringComparison.OrdinalIgnoreCase))
                farm.EquippedFishingBait = "bait_dough";
        }
        else
        {
            baitDef = VillageStoreCatalog.FindBait("bait_dough");
            farm.EquippedFishingBait = "bait_dough";
        }

        var isNewSpecies = !farm.FishMaxWeightRecords.ContainsKey(def.Id);
        var entry = CreateAndStoreEntry(def, farm, loadout.BigFishBonus, rng);

        CaughtFishEntry? bonusSecond = null;
        if (loadout.DoubleCatchChance > 0 && rng.NextDouble() < loadout.DoubleCatchChance)
        {
            var extraDef = RollRiverFishSpecies(farm, phase, weather, coopVisitorId, rng);
            bonusSecond = CreateAndStoreEntry(extraDef, farm, loadout.BigFishBonus * 0.6, rng);
        }

        stats.AddBond(def.Rarity switch
        {
            FishRarity.Legendary => 14,
            FishRarity.Scarce    => 7,
            FishRarity.Classic   => 4,
            _                    => 2
        });
        stats.Mood = Math.Min(100, stats.Mood + (def.Rarity >= FishRarity.Scarce ? 6 : 3));

        return new FishingCatchResult(def, entry, bonusSecond, isNewSpecies, baitDef.Name);
    }

    private static CaughtFishEntry CreateAndStoreEntry(RiverFishDef def, FarmState farm, double bigBonus, Random rng)
    {
        // Skewed natural distribution: most fish near average, rare trophy sizes boosted by BigFishBonus!
        var u = Math.Pow(rng.NextDouble(), Math.Max(0.75, 1.45 - bigBonus * 0.7));
        var weight = (int)Math.Round(def.MinWeightGrams + (def.MaxWeightGrams - def.MinWeightGrams) * u);
        var length = Math.Round(def.MinLengthCm + (def.MaxLengthCm - def.MinLengthCm) * Math.Clamp(u * 0.92 + rng.NextDouble() * 0.08, 0.0, 1.0), 1);

        var prevMax = farm.FishMaxWeightRecords.TryGetValue(def.Id, out var rec) ? rec : 0;
        var isRecord = weight > prevMax;
        if (isRecord) farm.FishMaxWeightRecords[def.Id] = weight;

        var entry = new CaughtFishEntry
        {
            FishId = def.Id,
            Name = def.Name,
            Rarity = RarityLabel(def.Rarity),
            WeightGrams = weight,
            LengthCm = length,
            BaseSellPrice = def.BaseSellPrice,
            IsRecord = isRecord
        };
        farm.FishInventory.Add(entry);
        return entry;
    }
}
