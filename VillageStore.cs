namespace DeskPet;

internal enum FishingGearSlot { Rod, Line, Aux }

internal sealed record FishingGearDef(
    string Id,
    string Name,
    FishingGearSlot Slot,
    int Price,
    string IconRelPath,
    double BiteSpeedBonus,
    double GreenBarBonus,
    double RareFishBonus,
    string Description);

internal sealed record BaitDef(
    string Id,
    string Name,
    int PackPrice,
    int PackQty,
    string IconRelPath,
    double BigFishBonus,
    double RareFishBonus,
    string TargetHint,
    string Description);

internal static class VillageStoreCatalog
{
    public static readonly FishingGearDef[] FishingGear =
    {
        new("rod_bamboo", "原木竹钓竿",     FishingGearSlot.Rod,  0,   "store/gear_rod_bamboo.png", 0.00, 0.00, 0.00, "入门手竿 · 轻便顺手，适合钓常见小河鱼"),
        new("rod_carbon", "碳素轻硬竿",     FishingGearSlot.Rod,  140, "store/gear_rod_carbon.png", 0.15, 0.16, 0.08, "中阶碳素竿 · 控鱼绿区 +16% · 中大型河鲜更有把握"),
        new("rod_master", "宗师碳纤巨物竿", FishingGearSlot.Rod,  360, "store/gear_rod_master.png", 0.28, 0.28, 0.20, "顶级巨物竿 · 稀有与传说河鱼王掉率显著提升！"),

        new("line_cork",  "灵敏枣核浮漂",   FishingGearSlot.Line, 75,  "store/gear_line_cork.png",  0.14, 0.06, 0.04, "咬钩信号灵敏 · 上钩速度 +14%"),
        new("line_glow",  "夜光星火浮漂",   FishingGearSlot.Line, 120, "store/gear_line_glow.png",  0.12, 0.10, 0.14, "晨昏与夜钓神器 · 大幅提高黄昏/夜晚河鱼概率"),
        new("line_pe",    "强力编织 PE 线", FishingGearSlot.Line, 190, "store/gear_line_pe.png",    0.08, 0.24, 0.10, "超强拉力线组 · 控鱼绿区 +24%，搏巨物不易跑鱼"),

        new("aux_creel",  "编织竹鱼护",     FishingGearSlot.Aux,  90,  "store/gear_aux_creel.png",  0.05, 0.05, 0.06, "透气竹篓 · 鲜活保鲜，河鱼卖价额外 +10%"),
        new("aux_net",    "大号防跑抄网",   FishingGearSlot.Aux,  165, "store/gear_aux_net.png",    0.06, 0.18, 0.12, "大物抄网 · 控鱼容错大幅提升，12% 概率一竿双鱼")
    };

    public static readonly BaitDef[] Baits =
    {
        new("bait_dough",   "通用面团饵",     0,  20, "store/bait_dough.png",   0.00, 0.00, "鲫鱼/白条/草鱼", "免费基础素饵 · 老林叔友情供应，钓常见河鱼"),
        new("bait_redworm", "鲜活红虫饵",     16, 10, "store/bait_redworm.png", 0.12, 0.08, "黄辣丁/鳊鱼/鲶鱼", "腥香诱鱼 · 中级经典河鲜咬钩率明显提升"),
        new("bait_corn",    "甜玉米重窝料",   28, 10, "store/bait_corn.png",    0.26, 0.14, "大草鱼/大鲤鱼/青鱼王", "香甜颗粒重窝 · 大体型河鱼与青鱼王最爱"),
        new("bait_loach",   "鲜活小泥鳅饵",   45, 8,  "store/bait_loach.png",   0.35, 0.26, "黑鱼/鳜鱼/大口鲶/鳡鱼王", "掠食猛鱼专用活饵 · 冲击稀缺河鲜与巨型鱼王必备！")
    };

    private static readonly HashSet<string> ProtectedFurnitureIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "bed", "work_desk", "weather_window", "stairs", "stairs_down", "adventure_board", "focus_plant", "focus_lamp", "mailbox"
    };

    public static FishingGearDef? FindGear(string? id) =>
        FishingGear.FirstOrDefault(g => string.Equals(g.Id, id, StringComparison.OrdinalIgnoreCase));

    public static BaitDef FindBait(string? id) =>
        Baits.FirstOrDefault(b => string.Equals(b.Id, id, StringComparison.OrdinalIgnoreCase)) ?? Baits[0];

    public static bool IsProtectedFurniture(string itemId) => ProtectedFurnitureIds.Contains(itemId);

    /// <summary>每日确定性刷新 2 种「今日高价收购（1.4×）」菜园鲜蔬！</summary>
    public static HashSet<string> GetDailyHotCropIds(DateTime date)
    {
        var seed = date.Year * 10000 + date.Month * 100 + date.Day;
        var a = Math.Abs(seed * 31 + 7) % FarmCatalog.Crops.Length;
        var b = (a + 3 + Math.Abs(seed * 17) % (FarmCatalog.Crops.Length - 3)) % FarmCatalog.Crops.Length;
        return new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            FarmCatalog.Crops[a].Id,
            FarmCatalog.Crops[b].Id
        };
    }

    public static int ComputeProduceUnitPrice(string storageKey, DateTime now, out bool isHot)
    {
        var parts = storageKey.Split(':');
        var def = FarmCatalog.FindCrop(parts[0]);
        var qMult = parts.Length > 1 ? (parts[1] == "gold" ? 1.7 : 1.3) : 1.0;
        isHot = GetDailyHotCropIds(now).Contains(def.Id);
        var hotMult = isHot ? 1.4 : 1.0;
        return Math.Max(2, (int)Math.Round(def.SellPriceNormal * qMult * hotMult));
    }

    public static int ComputeFishSellPrice(CaughtFishEntry fish, FarmState farm)
    {
        var creelMult = farm.OwnedFishingGear.Contains("aux_creel", StringComparer.OrdinalIgnoreCase) ? 1.10 : 1.0;
        var weightMult = 1.0 + Math.Clamp(fish.WeightGrams / 2500.0, 0.0, 2.0);
        return Math.Max(4, (int)Math.Round(fish.BaseSellPrice * weightMult * creelMult));
    }

    public static bool TryBuyFishingGear(string gearId, PetStats stats, out string message)
    {
        stats.Farm.EnsureInitialized();
        var def = FindGear(gearId);
        if (def is null) { message = "未找到该渔具"; return false; }
        if (stats.Farm.OwnedFishingGear.Contains(def.Id, StringComparer.OrdinalIgnoreCase))
        {
            message = $"你已经买过「{def.Name}」啦，在仓库和钓鱼装备栏随时可用！";
            return false;
        }
        if (stats.Coins < def.Price)
        {
            message = $"老林叔：小友，这把「{def.Name}」要 {def.Price} 币，你还差 {def.Price - stats.Coins} 币咧～";
            return false;
        }

        stats.Coins -= def.Price;
        stats.ItemsBought++;
        stats.Farm.OwnedFishingGear.Add(def.Id);
        // Auto-equip if better or empty slot
        if (def.Slot == FishingGearSlot.Rod) stats.Farm.EquippedFishingRod = def.Id;
        else if (def.Slot == FishingGearSlot.Line && string.IsNullOrEmpty(stats.Farm.EquippedFishingLine)) stats.Farm.EquippedFishingLine = def.Id;
        else if (def.Slot == FishingGearSlot.Aux && string.IsNullOrEmpty(stats.Farm.EquippedFishingAux)) stats.Farm.EquippedFishingAux = def.Id;

        message = $"老林叔：好眼光！「{def.Name}」已放进仓库，去湖边大显身手吧！";
        return true;
    }

    public static bool TryBuyBait(string baitId, PetStats stats, out string message)
    {
        stats.Farm.EnsureInitialized();
        var def = FindBait(baitId);
        if (def.PackPrice > 0 && stats.Coins < def.PackPrice)
        {
            message = $"老林叔：一包「{def.Name}」要 {def.PackPrice} 币，攒点钱再来拿吧～";
            return false;
        }
        if (def.PackPrice == 0 && FarmState.GetCount(stats.Farm.BaitInventory, def.Id) >= 60)
        {
            message = "老林叔：你的免费面团饵还够用呢，先去湖边甩两竿再来补吧！";
            return false;
        }

        stats.Coins -= def.PackPrice;
        FarmState.AddItem(stats.Farm.BaitInventory, def.Id, def.PackQty);
        message = def.PackPrice == 0
            ? $"老林叔：拿去用！免费补充了「{def.Name}」×{def.PackQty} 放进仓库啦！"
            : $"老林叔：收好这包「{def.Name}」×{def.PackQty}，保准湖里大鱼闻香而来！";
        return true;
    }

    public static bool TrySellProduce(string storageKey, int qty, PetStats stats, DateTime now, out int earned, out string message)
    {
        stats.Farm.EnsureInitialized();
        earned = 0;
        var owned = FarmState.GetCount(stats.Farm.ProduceInventory, storageKey);
        if (owned <= 0) { message = "仓库里已经没有这种蔬菜啦"; return false; }

        var sellQty = Math.Clamp(qty, 1, owned);
        var unit = ComputeProduceUnitPrice(storageKey, now, out var isHot);
        earned = unit * sellQty;
        FarmState.AddItem(stats.Farm.ProduceInventory, storageKey, -sellQty);
        stats.EarnCoins(earned);

        var def = FarmCatalog.FindCrop(storageKey.Split(':')[0]);
        var hotTag = isHot ? "（今日高价 1.4×!）" : "";
        message = $"老林叔：水灵灵的「{def.Name}」×{sellQty} 收下啦！结算 +{earned} 币{hotTag}！";
        return true;
    }

    public static int SellAllProduce(PetStats stats, DateTime now, out int totalSoldItems)
    {
        stats.Farm.EnsureInitialized();
        totalSoldItems = 0;
        var totalCoins = 0;
        foreach (var kv in stats.Farm.ProduceInventory.ToList())
        {
            if (kv.Value <= 0) continue;
            var unit = ComputeProduceUnitPrice(kv.Key, now, out _);
            totalCoins += unit * kv.Value;
            totalSoldItems += kv.Value;
            stats.Farm.ProduceInventory.Remove(kv.Key);
        }
        if (totalCoins > 0) stats.EarnCoins(totalCoins);
        return totalCoins;
    }

    public static int ComputeFishBatchSellPrice(string fishId, int qty, FarmState farm)
    {
        farm.EnsureInitialized();
        var picks = farm.FishInventory
            .Where(f => string.Equals(f.FishId, fishId, StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => f.IsRecord ? 1 : 0)
            .ThenBy(f => f.WeightGrams)
            .Take(Math.Max(1, qty))
            .ToList();
        return picks.Sum(f => ComputeFishSellPrice(f, farm));
    }

    public static bool TrySellFishBatch(string fishId, int qty, PetStats stats, out int earned, out string message)
    {
        stats.Farm.EnsureInitialized();
        earned = 0;
        var matches = stats.Farm.FishInventory
            .Where(f => string.Equals(f.FishId, fishId, StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => f.IsRecord ? 1 : 0)
            .ThenBy(f => f.WeightGrams)
            .ToList();
        if (matches.Count <= 0) { message = "鱼护里已经没有这种河鱼啦"; return false; }

        var sellQty = Math.Clamp(qty, 1, matches.Count);
        var toSell = matches.Take(sellQty).ToList();
        foreach (var fish in toSell)
        {
            earned += ComputeFishSellPrice(fish, stats.Farm);
            stats.Farm.FishInventory.Remove(fish);
        }
        stats.EarnCoins(earned);
        var fishName = toSell[0].Name;
        message = sellQty == 1
            ? $"老林叔：好鲜活的「{fishName}」（{toSell[0].WeightGrams / 500.0:F2}斤）！给小友结 +{earned} 币！"
            : $"老林叔：一共收下 {sellQty} 条鲜活「{fishName}」，给小友结算 +{earned} 币！";
        return true;
    }

    public static bool TrySellFish(string fishUid, PetStats stats, out int earned, out string message)
    {
        stats.Farm.EnsureInitialized();
        earned = 0;
        var fish = stats.Farm.FishInventory.FirstOrDefault(f => string.Equals(f.Uid, fishUid, StringComparison.OrdinalIgnoreCase));
        if (fish is null) { message = "鱼护里没找到这条河鱼"; return false; }

        earned = ComputeFishSellPrice(fish, stats.Farm);
        stats.Farm.FishInventory.Remove(fish);
        stats.EarnCoins(earned);
        message = $"老林叔：好鲜活的「{fish.Name}」（{fish.WeightGrams / 500.0:F2}斤）！给小友结 +{earned} 币！";
        return true;
    }

    public static bool TrySellTreasure(string treasureId, PetStats stats, out int earned, out string message) =>
        TrySellTreasure(treasureId, 1, stats, out earned, out message);

    public static bool TrySellTreasure(string treasureId, int qty, PetStats stats, out int earned, out string message)
    {
        stats.Farm.EnsureInitialized();
        earned = 0;
        var owned = FarmState.GetCount(stats.Farm.TreasureInventory, treasureId);
        if (owned <= 0)
        {
            message = "仓库里没有这件宝物啦";
            return false;
        }
        var sellQty = Math.Clamp(qty, 1, owned);
        FarmState.AddItem(stats.Farm.TreasureInventory, treasureId, -sellQty);
        earned = 35 * sellQty;
        stats.EarnCoins(earned);
        message = sellQty == 1
            ? $"老林叔：嘿，这件「{treasureId}」成色不错，老汉按 +{earned} 币收下啦！"
            : $"老林叔：嘿，收下 {sellQty} 件「{treasureId}」，给小友结算 +{earned} 币！";
        return true;
    }

    public static bool TryRecycleFurniture(string itemId, RoomLayout layout, PetStats stats, out int refund, out string message)
    {
        refund = 0;
        var def = RoomCatalog.FindItem(itemId);
        if (def is null || def.Price <= 0 || IsProtectedFurniture(def.Id))
        {
            message = "老林叔：这件是免费/核心或限定藏品，留着装点小窝更好，老汉不收哦～";
            return false;
        }
        if (!layout.OwnedFurniture.Contains(def.Id, StringComparer.OrdinalIgnoreCase))
        {
            message = "未拥有该件可回收家具";
            return false;
        }

        refund = Math.Max(5, (int)Math.Round(def.Price * 0.60));
        layout.OwnedFurniture.RemoveAll(x => string.Equals(x, def.Id, StringComparison.OrdinalIgnoreCase));
        layout.PlacedItems.RemoveAll(p => string.Equals(p.ItemId, def.Id, StringComparison.OrdinalIgnoreCase));
        stats.EarnCoins(refund);
        message = $"老林叔：帮小友把闲置的「{def.Name}」按六折回收啦，退回 +{refund} 币！";
        return true;
    }
}
