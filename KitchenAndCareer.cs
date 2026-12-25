namespace DeskPet;

internal enum CareerKind { Coder, Illustrator, Barista }

internal sealed record DishRecipeDef(
    string Id,
    string Name,
    string[] Ingredients,
    string IconRelPath,
    double HungerGain,
    double MoodGain,
    double HealthGain,
    int BuffMinutes,
    string BuffTag,
    string BuffSummary,
    double WorkCoinBoost,
    double ExpeditionRareBoost,
    double GreenhouseBoost,
    bool OvertimeShield,
    bool TypingCoinDouble);

internal sealed record CareerDef(
    CareerKind Kind,
    string Name,
    string TitlePrefix,
    string PerkSummary,
    string LinkedFurnitureId);

internal sealed class DailyOrderState
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty; // "dish", "work_coins", "harvest"
    public string TargetId { get; set; } = string.Empty;
    public int TargetCount { get; set; } = 1;
    public int Progress { get; set; }
    public int CoinReward { get; set; } = 45;
    public int CareerExpReward { get; set; } = 30;
    public bool Claimed { get; set; }
}

internal static class KitchenCatalog
{
    public static readonly DishRecipeDef[] Recipes =
    {
        new("star_pudding", "星屑焦糖布丁", new[] { "tomato", "succulent" }, "kitchen/dish_star_pudding.png",
            36, 30, 8, 60, "秘宝直觉", "60分钟内探险秘宝与隐藏家具掉率 +20%",
            0.0, 0.20, 0.0, false, false),

        new("sakura_latte", "樱花云朵拿铁", new[] { "coffee", "sakura" }, "kitchen/dish_sakura_latte.png",
            28, 34, 8, 60, "干劲满满", "60分钟内打工金币效率 +25%",
            0.25, 0.0, 0.0, false, false),

        new("mint_ramen", "元气薄荷拉面", new[] { "tomato", "mint" }, "kitchen/dish_mint_ramen.png",
            52, 22, 26, 60, "护肝元气", "60分钟内免疫超时打工扣健康并回复活力",
            0.08, 0.0, 0.0, true, false),

        new("glow_soup", "荧光蘑菇浓汤", new[] { "mushroom", "coffee" }, "kitchen/dish_glow_soup.png",
            38, 26, 16, 60, "绿手指", "60分钟内温室作物生长速度 +45%",
            0.0, 0.0, 0.45, false, false),

        new("midnight_espresso", "深夜双倍浓缩", new[] { "coffee", "coffee" }, "kitchen/dish_midnight_espresso.png",
            22, 24, 6, 45, "键指如飞", "45分钟内键盘打字脉冲金币收益翻倍",
            0.12, 0.0, 0.0, false, true),

        new("rainbow_bento", "星樱豪华便当", new[] { "sakura", "mushroom", "mint" }, "kitchen/dish_rainbow_bento.png",
            68, 45, 25, 60, "全能巅峰", "60分钟内打工/探险/温室全收益 +18%",
            0.18, 0.18, 0.18, true, false)
    };

    public static readonly DishRecipeDef ExperimentalStew = new(
        "mystery_stew", "暖心创意特调炖菜", Array.Empty<string>(), "kitchen/dish_glow_soup.png",
        30, 18, 10, 30, "创意美味", "30分钟内打工金币 +6%",
        0.06, 0.0, 0.0, false, false);

    public static DishRecipeDef Find(string? id)
    {
        if (string.Equals(id, ExperimentalStew.Id, StringComparison.OrdinalIgnoreCase))
            return ExperimentalStew;
        foreach (var r in Recipes)
            if (string.Equals(r.Id, id, StringComparison.OrdinalIgnoreCase)) return r;
        return Recipes[0];
    }

    public static DishRecipeDef? MatchIngredients(IReadOnlyList<string> selectedCrops)
    {
        if (selectedCrops.Count < 2) return null;
        var normInput = selectedCrops.Select(x => x.ToLowerInvariant()).OrderBy(x => x, StringComparer.Ordinal).ToList();

        foreach (var rec in Recipes)
        {
            var target = rec.Ingredients.Select(x => x.ToLowerInvariant()).OrderBy(x => x, StringComparer.Ordinal).ToList();
            if (target.Count == normInput.Count && target.SequenceEqual(normInput))
                return rec;
        }
        return null;
    }

    public static DishRecipeDef GetDailyFavoriteDish(DateTime now)
    {
        var idx = Math.Abs(now.Year * 372 + now.Month * 31 + now.Day) % Recipes.Length;
        return Recipes[idx];
    }
}

internal static class CareerCatalog
{
    public static readonly int[] LevelExpThresholds = { 0, 60, 160, 320, 560 };

    public static readonly CareerDef[] All =
    {
        new(CareerKind.Coder, "全栈代码猫", "全栈",
            "联动键盘打字脉冲：打字金币阈值更低，随职业等级打工金币 +5%~+25%", "work_desk"),
        new(CareerKind.Illustrator, "像素插画师", "画师",
            "搭配像素画架/专注工作：周期产出灵感像素小画奖励额外金币与心情", "easel"),
        new(CareerKind.Barista, "复古咖啡师", "咖啡师",
            "搭配咖啡工位/小厨房：打工周期额外赠送咖啡豆或薄荷入原料背包 + 客单小费", "kitchen_counter")
    };

    public static CareerDef Find(CareerKind kind)
    {
        foreach (var c in All)
            if (c.Kind == kind) return c;
        return All[0];
    }

    public static int LevelFromExp(int exp)
    {
        var lv = 1;
        for (var i = 0; i < LevelExpThresholds.Length; i++)
            if (exp >= LevelExpThresholds[i]) lv = i + 1;
        return Math.Min(lv, LevelExpThresholds.Length);
    }

    public static double WorkBonusForLevel(int level) => Math.Clamp((level - 1) * 0.05 + 0.05, 0.05, 0.25);
}
