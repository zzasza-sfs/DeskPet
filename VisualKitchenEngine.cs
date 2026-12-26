namespace DeskPet;

internal enum VisualRecipeCategory { Veggie, RiverFish, KingFeast }
internal enum KitchenStationKind { WokStove, CharcoalGrill }

internal sealed record VisualRecipeDef(
    string Id,
    string Name,
    VisualRecipeCategory Category,
    KitchenStationKind Station,
    string IconRelPath,
    string[] RequiredCropIds,
    string[] AcceptedFishIds, // If non-empty, requires 1 caught freshwater fish whose FishId is in this list (or "*" for any river fish)
    int HungerGain,
    int MoodGain,
    int BaseSellPrice,
    string IngredientHint,
    string Description);

internal static class VisualRecipeCatalog
{
    public static readonly VisualRecipeDef[] All =
    {
        // --- 8 菜园鲜蔬料理 (Farm Veggie Dishes) ---
        new("stir_bokchoy", "蒜蓉清炒小白菜", VisualRecipeCategory.Veggie, KitchenStationKind.WokStove,
            "kitchen_v2/dish_stir_bokchoy.png", new[] { "bokchoy" }, Array.Empty<string>(),
            18, 8, 16, "脆嫩小白菜×1", "猛火爆炒碧绿脆嫩，清爽开胃的家常第一菜"),
        new("radish_soup", "清甜白萝卜炖汤", VisualRecipeCategory.Veggie, KitchenStationKind.WokStove,
            "kitchen_v2/dish_radish_soup.png", new[] { "radish" }, Array.Empty<string>(),
            20, 10, 22, "水灵白萝卜×1", "文火慢炖出清甜汤头，喝完暖呼呼超舒坦"),
        new("carrot_stew", "蜜汁胡萝卜焖块", VisualRecipeCategory.Veggie, KitchenStationKind.CharcoalGrill,
            "kitchen_v2/dish_carrot_stew.png", new[] { "carrot" }, Array.Empty<string>(),
            22, 11, 28, "甜脆胡萝卜×1", "砂锅细焖至软糯焦香，甜滋滋满口回甘"),
        new("potato_pepper", "地三鲜土豆青椒", VisualRecipeCategory.Veggie, KitchenStationKind.WokStove,
            "kitchen_v2/dish_potato_pepper.png", new[] { "potato", "pepper" }, Array.Empty<string>(),
            28, 14, 46, "黄金大土豆×1 + 灯笼青椒×1", "双灶爆炒裹满酱汁，下饭神器香气扑鼻"),
        new("tomato_egg_bowl", "鲜浓阳光番茄汤", VisualRecipeCategory.Veggie, KitchenStationKind.WokStove,
            "kitchen_v2/dish_tomato_egg_bowl.png", new[] { "tomato" }, Array.Empty<string>(),
            24, 14, 38, "阳光红番茄×1", "沙瓤红番茄熬出浓稠红汤，酸甜可口提精神"),
        new("cucumber_salad", "爽口蒜香拍黄瓜", VisualRecipeCategory.Veggie, KitchenStationKind.WokStove,
            "kitchen_v2/dish_cucumber_salad.png", new[] { "cucumber", "garlic" }, Array.Empty<string>(),
            20, 15, 42, "脆青小黄瓜×1 + 紫皮大蒜×1", "案板现拍脆响清凉，配蒜蓉香气瞬间上头"),
        new("corn_eggplant_pot", "金玉玉米茄子煲", VisualRecipeCategory.Veggie, KitchenStationKind.CharcoalGrill,
            "kitchen_v2/dish_corn_eggplant_pot.png", new[] { "corn", "eggplant" }, Array.Empty<string>(),
            32, 18, 68, "金甜大玉米×1 + 紫玉圆茄×1", "砂锅滋滋冒油的浓香双蔬煲，暖胃又满足"),
        new("pumpkin_melon_feast", "冰镇蜜瓜南瓜盘", VisualRecipeCategory.Veggie, KitchenStationKind.WokStove,
            "kitchen_v2/dish_pumpkin_melon_feast.png", new[] { "pumpkin" }, Array.Empty<string>(),
            36, 24, 92, "金黄大南瓜×1", "蜜蒸南瓜配田园甜露，一口吃进整个丰收季"),

        // --- 10 纯河鱼鲜美名菜 (Pure Freshwater River Fish Dishes — ZERO Sea Fish!) ---
        new("crispy_small_fish", "椒盐香酥小河鱼", VisualRecipeCategory.RiverFish, KitchenStationKind.WokStove,
            "kitchen_v2/dish_crispy_small_fish.png", Array.Empty<string>(),
            new[] { "pseudorasbora", "bleak", "loach", "chub", "opsariichthys" },
            22, 12, 24, "麦穗/白条/泥鳅/溪哥/马口任一×1", "金黄酥脆连骨带肉都喷香，越嚼越上瘾"),
        new("milk_crucian_soup", "奶白小河鲫豆腐汤", VisualRecipeCategory.RiverFish, KitchenStationKind.CharcoalGrill,
            "kitchen_v2/dish_milk_crucian_soup.png", Array.Empty<string>(), new[] { "crucian" },
            28, 15, 34, "小河鲫×1", "先煎后滚砂锅慢熬，鱼汤雪白鲜掉眉毛"),
        new("claypot_yellow_catfish", "砂锅黄辣丁鲜汤", VisualRecipeCategory.RiverFish, KitchenStationKind.CharcoalGrill,
            "kitchen_v2/dish_claypot_yellow_catfish.png", Array.Empty<string>(), new[] { "pelteobagrus" },
            30, 16, 40, "黄颡鱼(黄辣丁)×1", "嫩滑无细刺的野生黄辣丁，砂锅滚出金黄浓汤"),
        new("charcoal_grass_carp", "炭火香烤大草鱼", VisualRecipeCategory.RiverFish, KitchenStationKind.CharcoalGrill,
            "kitchen_v2/dish_charcoal_grass_carp.png", Array.Empty<string>(), new[] { "grass_carp" },
            36, 18, 56, "大草鱼×1", "炭火烤至外皮焦香酥脆、鱼肉蒜瓣鲜嫩多汁"),
        new("braised_red_carp", "糖醋红烧大鲤鱼", VisualRecipeCategory.RiverFish, KitchenStationKind.WokStove,
            "kitchen_v2/dish_braised_red_carp.png", Array.Empty<string>(), new[] { "red_carp" },
            36, 20, 62, "红鲤鱼×1", "浇上亮红糖醋琥珀汁，吉庆满满的硬核河鲜"),
        new("chopped_chili_bighead", "剁椒鲜蒸胖头鱼", VisualRecipeCategory.RiverFish, KitchenStationKind.WokStove,
            "kitchen_v2/dish_chopped_chili_bighead.png", Array.Empty<string>(), new[] { "bighead" },
            38, 22, 68, "花鲢(胖头鱼)×1", "热油激香满铺鲜红剁椒，鱼头肥嫩爽辣过瘾"),
        new("steamed_bream", "葱油清蒸武昌鳊鱼", VisualRecipeCategory.RiverFish, KitchenStationKind.WokStove,
            "kitchen_v2/dish_steamed_bream.png", Array.Empty<string>(), new[] { "bream" },
            34, 18, 54, "鳊鱼(武昌鱼)×1", "清蒸锁住原汁河鲜甜味，淋一勺滚烫葱丝热油"),
        new("sauerkraut_snakehead", "老坛酸菜鲜黑鱼片", VisualRecipeCategory.RiverFish, KitchenStationKind.WokStove,
            "kitchen_v2/dish_sauerkraut_snakehead.png", Array.Empty<string>(), new[] { "snakehead" },
            40, 22, 74, "黑鱼(乌鳢)×1", "刀工片出雪白弹牙黑鱼片，酸香滚汤超级开胃"),
        new("pan_perch_culter", "铁板香煎河鲈翘嘴", VisualRecipeCategory.RiverFish, KitchenStationKind.CharcoalGrill,
            "kitchen_v2/dish_pan_perch_culter.png", Array.Empty<string>(),
            new[] { "perch", "culter", "catfish", "silver_carp" },
            34, 19, 58, "河鲈/翘嘴/土鲶/白鲢任一×1", "炭火铁板滋啦作响，两面煎出诱人焦糖脆皮"),
        new("steamed_mandarin", "桃花流水清蒸鲜鳜鱼", VisualRecipeCategory.RiverFish, KitchenStationKind.WokStove,
            "kitchen_v2/dish_steamed_mandarin.png", Array.Empty<string>(),
            new[] { "mandarin", "lenok", "trout", "river_eel", "giant_catfish" },
            48, 30, 138, "鳜鱼/细鳞鲑/虹鳟/河鳗/大口鲶任一×1", "稀缺冷水名鱼清蒸入馔，鲜嫩细腻堪称河鲜极品！"),

        // --- 2 传世河鱼王盛宴 (Legendary River Fish King Feasts) ---
        new("king_black_carp_tail", "秘制红烧巨青鱼划水", VisualRecipeCategory.KingFeast, KitchenStationKind.WokStove,
            "kitchen_v2/dish_king_black_carp_tail.png", Array.Empty<string>(), new[] { "king_black_carp" },
            65, 42, 320, "深潭百斤大青鱼王×1", "传奇深潭巨青鱼尾慢焖收汁，油亮软糯惊艳全村！"),
        new("imperial_river_banquet", "满汉全席·黄金河鲜王宴", VisualRecipeCategory.KingFeast, KitchenStationKind.CharcoalGrill,
            "kitchen_v2/dish_imperial_river_banquet.png", Array.Empty<string>(), new[] { "king_gold_carp", "king_elu" },
            80, 50, 380, "黄金大鲤王或巨型鳡鱼王×1", "炭烤慢炖双绝合璧的顶级河鲜国宴，满屋金光香气四溢！")
    };

    public static VisualRecipeDef Find(string? id) =>
        All.FirstOrDefault(r => string.Equals(r.Id, id, StringComparison.OrdinalIgnoreCase)) ?? All[0];

    /// <summary>Find matching produce storage key (prefers Normal first, then silver, then gold).</summary>
    public static string? FindAvailableCropKey(FarmState farm, string cropId)
    {
        if (FarmState.GetCount(farm.ProduceInventory, cropId) > 0) return cropId;
        var silver = $"{cropId}:silver";
        if (FarmState.GetCount(farm.ProduceInventory, silver) > 0) return silver;
        var gold = $"{cropId}:gold";
        if (FarmState.GetCount(farm.ProduceInventory, gold) > 0) return gold;
        return null;
    }

    public static CaughtFishEntry? FindAvailableFish(FarmState farm, string[] acceptedFishIds)
    {
        if (acceptedFishIds.Length == 0) return null;
        return farm.FishInventory.FirstOrDefault(f =>
            acceptedFishIds.Contains(f.FishId, StringComparer.OrdinalIgnoreCase));
    }

    public static bool CanCook(VisualRecipeDef recipe, FarmState farm)
    {
        farm.EnsureInitialized();
        // Check crops (handles duplicate crop ids cleanly if ever needed)
        var usedCropCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var cid in recipe.RequiredCropIds)
        {
            var key = FindAvailableCropKey(farm, cid);
            if (key is null) return false;
            usedCropCounts[key] = usedCropCounts.GetValueOrDefault(key) + 1;
            if (FarmState.GetCount(farm.ProduceInventory, key) < usedCropCounts[key]) return false;
        }
        if (recipe.AcceptedFishIds.Length > 0 && FindAvailableFish(farm, recipe.AcceptedFishIds) is null)
            return false;
        return true;
    }

    /// <summary>Consume unified-storage ingredients and cook a fresh Visual Kitchen dish (0=家常, 1=银星, 2=金星特级).</summary>
    public static bool TryCookVisualRecipe(
        VisualRecipeDef recipe,
        bool perfectGoldHeat,
        PetStats stats,
        out int starQuality,
        out string cookedKey,
        out string message)
    {
        starQuality = 0;
        cookedKey = string.Empty;
        var farm = stats.Farm;
        farm.EnsureInitialized();

        if (!CanCook(recipe, farm))
        {
            message = $"仓库食材不足！需要：{recipe.IngredientHint}（快去后院摘菜、湖畔钓鱼或去杂货铺逛逛～）";
            return false;
        }

        var goldBonusIngredient = false;
        foreach (var cid in recipe.RequiredCropIds)
        {
            var key = FindAvailableCropKey(farm, cid)!;
            if (key.EndsWith(":gold", StringComparison.OrdinalIgnoreCase)) goldBonusIngredient = true;
            FarmState.AddItem(farm.ProduceInventory, key, -1);
        }

        if (recipe.AcceptedFishIds.Length > 0)
        {
            var fish = FindAvailableFish(farm, recipe.AcceptedFishIds)!;
            if (fish.IsRecord || recipe.Category == VisualRecipeCategory.KingFeast) goldBonusIngredient = true;
            farm.FishInventory.Remove(fish);
        }

        starQuality = perfectGoldHeat ? 2 : (goldBonusIngredient ? 1 : 0);
        cookedKey = starQuality == 2 ? $"vk:{recipe.Id}:gold" : (starQuality == 1 ? $"vk:{recipe.Id}:silver" : $"vk:{recipe.Id}");
        stats.DishInventory ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        stats.DishInventory[cookedKey] = stats.DishInventory.GetValueOrDefault(cookedKey) + 1;

        var expGain = recipe.Category switch
        {
            VisualRecipeCategory.KingFeast => 42,
            VisualRecipeCategory.RiverFish => 20,
            _ => 14
        };
        if (perfectGoldHeat) expGain += 8;
        stats.AddCareerExp(CareerKind.Barista, expGain);
        stats.AddBond(perfectGoldHeat ? 6 : 3);
        stats.Mood = Math.Min(100, stats.Mood + 4);

        var qLabel = starQuality == 2 ? "★金星特级" : (starQuality == 1 ? "☆银星精选" : "家常美味");
        message = $"出锅啦！「{qLabel} · {recipe.Name}」已装盘收入成品菜篮！（厨艺 +{expGain} EXP）";
        return true;
    }

    public static bool TryParseVisualDishKey(string cookedKey, out VisualRecipeDef recipe, out int starQuality)
    {
        recipe = All[0];
        starQuality = 0;
        if (!cookedKey.StartsWith("vk:", StringComparison.OrdinalIgnoreCase)) return false;
        var parts = cookedKey.Split(':');
        if (parts.Length < 2) return false;
        var found = All.FirstOrDefault(r => string.Equals(r.Id, parts[1], StringComparison.OrdinalIgnoreCase));
        if (found is null) return false;
        recipe = found;
        if (parts.Length >= 3)
            starQuality = parts[2] == "gold" ? 2 : (parts[2] == "silver" ? 1 : 0);
        return true;
    }

    public static bool TryEatVisualDish(string cookedKey, PetStats stats, out string message)
    {
        if (!TryParseVisualDishKey(cookedKey, out var recipe, out var star)
            || stats.DishInventory is null
            || stats.DishInventory.GetValueOrDefault(cookedKey) <= 0)
        {
            message = "菜篮里没有这道菜啦";
            return false;
        }
        stats.DishInventory[cookedKey]--;
        if (stats.DishInventory[cookedKey] <= 0) stats.DishInventory.Remove(cookedKey);

        var mult = star == 2 ? 1.5 : (star == 1 ? 1.25 : 1.0);
        var hGain = (int)Math.Round(recipe.HungerGain * mult);
        var mGain = (int)Math.Round(recipe.MoodGain * mult);
        stats.Hunger = Math.Min(100, stats.Hunger + hGain);
        stats.Mood = Math.Min(100, stats.Mood + mGain);
        stats.Health = Math.Min(100, stats.Health + (star == 2 ? 10 : 5));
        stats.AddBond(star == 2 ? 6 : 3);

        var qTag = star == 2 ? "★金星特级" : (star == 1 ? "☆银星" : "");
        message = $"奶娃大口享用了「{qTag}{recipe.Name}」！饱食 +{hGain} · 心情 +{mGain} · 健康回升！";
        return true;
    }

    public static bool TrySellVisualDish(string cookedKey, PetStats stats, out int earned, out string message)
    {
        earned = 0;
        if (!TryParseVisualDishKey(cookedKey, out var recipe, out var star)
            || stats.DishInventory is null
            || stats.DishInventory.GetValueOrDefault(cookedKey) <= 0)
        {
            message = "菜篮里没有这道菜啦";
            return false;
        }
        stats.DishInventory[cookedKey]--;
        if (stats.DishInventory[cookedKey] <= 0) stats.DishInventory.Remove(cookedKey);

        var mult = star == 2 ? 1.6 : (star == 1 ? 1.25 : 1.0);
        earned = Math.Max(8, (int)Math.Round(recipe.BaseSellPrice * mult));
        stats.EarnCoins(earned);
        message = $"热腾腾的「{recipe.Name}」被街坊买走啦！收益 +{earned} 币！";
        return true;
    }
}
