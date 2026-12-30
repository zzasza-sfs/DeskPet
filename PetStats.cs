using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DeskPet;

internal enum PetCondition { Happy, Normal, Hungry, Starving, Sick }
internal enum QuestKind { Feed, Click, Walk, Stay, Focus }
internal enum ShopItemKind { Food, Medicine }
internal enum WorkFatigueStage { Normal, RestRecommended, HealthDrain }

internal sealed record QuestDef(QuestKind Kind, string Title, int Target, int Reward);
internal sealed record AccessoryDef(string Id, string Label, int UnlockLevel, int Price, string IconFile, string Description);
internal sealed record ShopItemDef(string Id, string Name, ShopItemKind Kind, int Price, double HungerGain, double HealthGain, double MoodGain, int BondGain, string EffectSummary, string IconFile);
internal sealed record SouvenirDef(string Id, string Name, string Place, string IconFile, string OfflineStory);
internal sealed record TravelPostcard(string SouvenirId, string SouvenirName, string Place, string Text, DateTime ReturnedAt, int CoinsFound);

internal static class ShopCatalog
{
    public const int ToyBallPrice = 60;
    public const int ToyLaserPrice = 45;
    public const int ToyPaperPlanePrice = 35;

    public static readonly ShopItemDef[] Items =
    {
        new("riceball", "香喷喷小饭团", ShopItemKind.Food, 15, 22, 0, 4, 2, "饱食 +22 · 心情 +4", "riceball.png"),
        new("cake", "奶油小蛋糕", ShopItemKind.Food, 30, 40, 0, 12, 4, "饱食 +40 · 心情 +12", "cake.png"),
        new("bento", "暖心豪华便当", ShopItemKind.Food, 55, 70, 6, 18, 6, "饱食 +70 · 心情 +18 · 健康 +6", "bento.png"),
        new("vitamin", "元气维C片", ShopItemKind.Medicine, 20, 0, 25, 3, 2, "健康 +25 · 心情 +3", "vitamin.png"),
        new("syrup", "暖胃草本糖浆", ShopItemKind.Medicine, 40, 10, 50, 4, 4, "健康 +50 · 饱食 +10", "syrup.png"),
        new("firstaid", "全能小药箱", ShopItemKind.Medicine, 70, 0, 85, 10, 6, "健康 +85 · 心情 +10", "firstaid.png")
    };

    public static ShopItemDef? Find(string? id)
    {
        foreach (var item in Items)
            if (string.Equals(item.Id, id, StringComparison.OrdinalIgnoreCase)) return item;
        return null;
    }
}

internal static class Accessories
{
    public static readonly AccessoryDef[] All =
    {
        new("none", "无头饰", 1, 0, "", "清爽原本模样"),
        new("headphones", "潮流头戴耳机", 1, 0, "wear_headphones.png", "初始自带 · 听歌蹦迪神器"),
        new("headband", "专注发带", 99, 45, "wear_headband.png", "衣橱商品 · 专注冲刺必备"),
        new("glasses", "学者眼镜", 99, 75, "wear_glasses.png", "衣橱商品 · 斯文认真气质"),
        new("cat_ears", "软萌像素猫耳", 99, 110, "wear_cat_ears.png", "衣橱商品 · 戴上软萌翻倍"),
        new("crown", "小金皇冠", 99, 160, "wear_crown.png", "衣橱商品 · 皇家小骄傲"),
        new("wizard_hat", "魔法尖尖巫师帽", 99, 200, "wear_wizard_hat.png", "衣橱商品 · 施展摸鱼魔法")
    };

    public static AccessoryDef Find(string? id)
    {
        foreach (var item in All)
            if (string.Equals(item.Id, id, StringComparison.OrdinalIgnoreCase)) return item;
        return All[0];
    }
}

internal static class SouvenirCatalog
{
    public static readonly SouvenirDef[] All =
    {
        new("shell", "彩虹像素贝壳", "海风海岸", "shell.png", "我在海风海岸追着寄居蟹跑了半小时，退潮时捡到一枚会发光的彩虹贝壳，贴在耳边居然能听见 8-bit 的海浪声！"),
        new("gameboy", "复古像素掌机", "电玩商店街", "gameboy.png", "路过电玩商店街的娃娃机，我靠圆滚滚的肚皮一顿操作，竟然一发入魂夹出了一台迷你像素掌机！"),
        new("crystal", "晨光魔法矿石", "星光矿洞", "crystal.png", "在星光矿洞里迷路时，一块亮晶晶的蓝色矿石滚到我脚边指路，顺手揣进兜里带回来送给你当镇纸～"),
        new("sakura", "樱花御守", "樱吹雪神社", "sakura.png", "樱吹雪神社的猫咪巫女看我特别有礼貌，送了我一个祈愿“不加班、无 Bug”的樱花御守！"),
        new("teapot", "暖云陶瓷茶壶", "云端茶屋", "teapot.png", "在云端茶屋蹭了两块红豆大福，临走时老板娘塞给我这把迷你暖云茶壶，说泡出来的茶自带云朵香气。"),
        new("starbottle", "星屑许愿瓶", "银河天文台", "starbottle.png", "爬上银河天文台的屋顶吹风，一不小心用玻璃瓶装满了掉下来的像素星屑，晚上关灯会一闪一闪的哦！"),
        new("mushroom", "荧光小蘑菇", "萤火森林", "mushroom.png", "萤火森林里的小松鼠以为我是大号布丁，差点咬我一口，最后互相交换零食，我拿到了这朵会发光的蓝蘑菇。"),
        new("ticket", "银河列车车票", "午夜车站", "ticket.png", "在午夜车站听见蒸汽鸣笛，车长送了我一张永不过期的金色纪念车票，下次我们一起坐去宇宙看星星吧！"),
        new("compass", "黄金航海罗盘", "雾港码头", "compass.png", "雾港码头的老海鸥说这个罗盘永远指向“有好吃的地方”，难怪一拿出来指针就直直指着你的电脑桌面！"),
        new("feather", "凤凰暖羽", "烈阳峡谷", "feather.png", "在烈阳峡谷晒得暖洋洋的，一阵热风吹落了这根金红色羽毛，握在手里像迷你暖手宝一样舒服。"),
        new("snowglobe", "冬日水晶球", "雪国小镇", "snowglobe.png", "雪国小镇正在下鹅毛像素雪，我堆了个跟自己一模一样的胖雪人，还在纪念品店淘到了这个迷你水晶球。"),
        new("vinyl", "复古黑胶唱片", "爵士旧书街", "vinyl.png", "逛爵士旧书街时被一家小店的旋律吸引，跟着扭了十分钟屁股，老板笑得合不拢嘴，送了我一张珍藏黑胶！")
    };

    public static SouvenirDef Find(string? id)
    {
        foreach (var item in All)
            if (string.Equals(item.Id, id, StringComparison.OrdinalIgnoreCase)) return item;
        return All[0];
    }

    public static SouvenirDef PickForReturn(IEnumerable<string> collectedIds, double rareBoost = 0.0)
    {
        var owned = new HashSet<string>(collectedIds, StringComparer.OrdinalIgnoreCase);
        var unowned = All.Where(s => !owned.Contains(s.Id)).ToList();
        var chance = Math.Clamp(0.75 + rareBoost, 0.0, 0.98);
        if (unowned.Count > 0 && Random.Shared.NextDouble() < chance)
            return unowned[Random.Shared.Next(unowned.Count)];
        return All[Random.Shared.Next(All.Length)];
    }
}


internal sealed record DeskThemeDef(string Id, string Name, int Price, string IconFile, string ChairFile, string Desk0File, string Desk1File, string Description);
internal sealed record ExpeditionPackDef(string Id, string Name, int Price, string Summary, double TimeMultiplier, double RareChanceBoost, int BonusCoins);
internal sealed record ExpeditionEncounterDef(
    string Id, string Title, string Prompt,
    string ChoiceALabel, string ChoiceAResult, int CoinsA, int MoodA, int HungerA, int BondA,
    string ChoiceBLabel, string ChoiceBResult, int CoinsB, int MoodB, int HungerB, int BondB);

internal static class DeskThemes
{
    public static readonly DeskThemeDef[] All =
    {
        new("wood", "原木暖居桌", 0, "desk_wood.png", "work_chair_back.png", "work_desk_0.png", "work_desk_1.png", "默认工位 · 经典原木书桌与热咖啡"),
        new("cyber", "赛博霓虹桌", 90, "desk_cyber.png", "work_chair_cyber.png", "work_desk_cyber_0.png", "work_desk_cyber_1.png", "霓虹 RGB 灯带 + 电竞椅 + 能量饮料"),
        new("cafe", "复古咖啡馆桌", 110, "desk_cafe.png", "work_chair_cafe.png", "work_desk_cafe_0.png", "work_desk_cafe_1.png", "胡桃木卡座 + 祖母绿绒椅 + 复古拿铁")
    };

    public static DeskThemeDef Find(string? id)
    {
        foreach (var t in All)
            if (string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase)) return t;
        return All[0];
    }
}

internal static class ExpeditionPacks
{
    public static readonly ExpeditionPackDef[] All =
    {
        new("none", "轻装出发", 0, "免费 · 标准探险", 1.0, 0.0, 0),
        new("bento", "便当行囊", 35, "35币 · 稀有图鉴率↑ +12币", 1.0, 0.22, 12),
        new("vitamin", "维C加速包", 20, "20币 · 探险耗时 -35%", 0.65, 0.05, 4)
    };

    public static ExpeditionPackDef Find(string? id)
    {
        foreach (var p in All)
            if (string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase)) return p;
        return All[0];
    }
}

internal static class ExpeditionEncounters
{
    public static readonly ExpeditionEncounterDef[] All =
    {
        new("stray_cat", "奇遇 · 迷路的像素猫",
            "回程路上遇到一只缩在路灯下的小橘猫，它正盯着你兜里的干粮喵喵叫～",
            "分它半个饭团", "小猫开心地蹭了蹭你，叼来一枚闪亮硬币当谢礼！（+14 币 · +10 心情 · +4 亲密）", 14, 10, -4, 4,
            "带它找到猫窝", "猫窝里的老猫送了你一把暖烘烘的小鱼干！（+6 币 · +14 饱食 · +3 亲密）", 6, 6, 14, 3),
        new("vending_machine", "奇遇 · 神秘像素贩卖机",
            "巷口立着一台霓虹闪烁的旧贩卖机，上面只有两个发亮的神秘按钮！",
            "按蓝色气泡键", "咕咚掉出一瓶元气气泡水，喝完整个人神清气爽！（+8 币 · +15 心情 · +8 饱食）", 8, 15, 8, 3,
            "按金色幸运键", "叮铃当啷退币口吐出一小把纪念金币！（+22 币 · +5 心情 · +2 亲密）", 22, 5, 0, 2),
        new("fortune_stall", "奇遇 · 街角像素占卜屋",
            "戴尖顶帽的小猫头鹰招手说可以免费帮你算一卦今日运势～",
            "求财运签", "签文写着「代码顺滑，腰包鼓鼓」，顺手捡到路边幸运币！（+18 币 · +8 心情 · +3 亲密）", 18, 8, 0, 3,
            "求摸鱼顺心签", "猫头鹰塞给你一块安神小饼干，心情瞬间拉满！（+6 币 · +18 心情 · +10 饱食）", 6, 18, 10, 4),
        new("music_fountain", "奇遇 · 8-bit 音乐喷泉",
            "广场中央的像素喷泉正奏起轻快的芯片音乐，围观群众都在打拍子！",
            "上台扭两下", "大家被你圆滚滚的舞姿逗乐了，掌声和打赏刷屏！（+16 币 · +14 心情 · +4 亲密）", 16, 14, -3, 4,
            "静静听完一曲", "治愈的旋律让你恢复了满满活力！（+8 币 · +16 心情 · +5 饱食）", 8, 16, 5, 3),
        new("hot_spring", "奇遇 · 云端迷你温泉",
            "山腰发现一处冒着热气的像素小温泉，旁边还摆着热腾腾的温泉蛋！",
            "泡个暖呼呼汤", "泡得毛茸茸热乎乎的，疲惫一扫而空！（+8 币 · +18 心情 · +4 亲密）", 8, 18, 0, 4,
            "炫两颗温泉蛋", "蛋黄流心香迷糊啦，肚子吃得圆滚滚！（+6 币 · +10 心情 · +20 饱食）", 6, 10, 20, 3),
        new("pixel_chest", "奇遇 · 发光的小木箱",
            "草丛里藏着一个贴着「奶娃亲启」的小木箱，看起来很有故事～",
            "立刻打开看看", "里面装着一袋亮晶晶的像素金币和贴纸！（+20 币 · +10 心情 · +3 亲密）", 20, 10, 0, 3,
            "留张感谢纸条", "纸条飞出一缕暖光，你和主人的羁绊变得更深了！（+10 币 · +12 心情 · +7 亲密）", 10, 12, 0, 7)
    };

    public static ExpeditionEncounterDef Find(string? id)
    {
        foreach (var e in All)
            if (string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase)) return e;
        return All[0];
    }

    public static ExpeditionEncounterDef PickRandom() => All[Random.Shared.Next(All.Length)];
}

internal static class Quests
{
    public static readonly QuestDef[] Pool =
    {
        new(QuestKind.Feed, "投喂 2 个文件", 2, 20),
        new(QuestKind.Click, "戳我 10 次", 10, 18),
        new(QuestKind.Walk, "陪我走 2 段路", 2, 22),
        new(QuestKind.Stay, "待在我旁边 5 分钟", 5, 15),
        new(QuestKind.Focus, "完成 1 次番茄钟专注", 1, 28)
    };
}

internal sealed class PetStats
{
    private static string Folder => App.DataFolder;

    private static string FilePath => Path.Combine(Folder, "stats.json");
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private const double HoursCap = 24.0;

    public const int CoinsPerHour = 120;
    public const int WageIntervalSec = 3600 / CoinsPerHour;
    public const int WorkRestWarnSeconds = 4 * 3600;
    public const int WorkHealthDrainSeconds = 6 * 3600;
    public const double WorkOvertimeHealthLossPerMinute = 0.5;

    public double Hunger { get; set; } = 88;
    public double Mood { get; set; } = 80;
    public double Health { get; set; } = 100;
    public DateTime LastUpdate { get; set; } = DateTime.Now;

    public int Interactions { get; set; }
    public DateTime LastInteraction { get; set; } = DateTime.Now;

    public long FilesCleaned { get; set; }
    public long BytesCleaned { get; set; }

    public int BondPoints { get; set; }

    public string QuestDate { get; set; } = string.Empty;
    public int QuestIndex { get; set; } = -1;
    public int QuestProgress { get; set; }
    public bool QuestDone { get; set; }

    public int PomodorosCompleted { get; set; }
    public int FocusMinutesTotal { get; set; }
    public int StreakDays { get; set; }
    public string LastCheckInDate { get; set; } = string.Empty;
    public string ActiveAccessory { get; set; } = "none";

    public int Coins { get; set; } = 30;
    public int TotalCoinsEarned { get; set; }
    public int WorkMinutesTotal { get; set; }
    public int ItemsBought { get; set; }

    public List<string> OwnedAccessories { get; set; } = new();
    public bool ToyBallUnlocked { get; set; }
    public bool ToyLaserUnlocked { get; set; }
    public bool ToyPaperPlaneUnlocked { get; set; }

    public bool ExpeditionActive { get; set; }
    public DateTime? ExpeditionEndTime { get; set; }
    public int ExpeditionDurationMinutes { get; set; }
    public string ExpeditionDestination { get; set; } = string.Empty;
    public int ExpeditionsCompleted { get; set; }
    public List<string> CollectedSouvenirs { get; set; } = new();
    public List<TravelPostcard> Postcards { get; set; } = new();
    public List<PetReminder> Reminders { get; set; } = new();

    // v0.20.0: 工位主题 & 纪念品桌面摆件
    public List<string> OwnedDeskThemes { get; set; } = new();
    public string ActiveDeskTheme { get; set; } = "wood";
    public string DeskOrnamentLeft { get; set; } = string.Empty;
    public string DeskOrnamentRight { get; set; } = string.Empty;

    // v0.20.0: 探险行囊 & 奇遇事件
    public string ExpeditionPackId { get; set; } = "none";
    public string PendingEncounterId { get; set; } = string.Empty;

    // v0.20.0: 番茄钟像素小盆栽 (0=发芽, 1=嫩叶, 2=小花, 3=果实可采摘)
    public int FocusPlantStage { get; set; }
    public int FocusPlantHarvests { get; set; }

    // v0.30.0: 多槽位像素温室园艺、原料背包与植物图鉴（100% 兼容旧版 FocusPlantStage）
    public List<GreenhouseSlot> GreenhouseSlots { get; set; } = new();
    public Dictionary<string, int> CropInventory { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> DiscoveredCrops { get; set; } = new();
    public int TotalCropsHarvested { get; set; }

    // v0.40.0: 探险 2.0（4大区域探索度、装备工具、策略、实时旅途电报、探险限定隐藏家具掉落）
    public Dictionary<string, int> RegionProgress { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> OwnedExpeditionGear { get; set; } = new();
    public string ActiveExpeditionGear { get; set; } = "none";
    public string ActiveExpeditionRegion { get; set; } = "coast";
    public ExpeditionTier ActiveExpeditionTier { get; set; } = ExpeditionTier.Normal;
    public ExpeditionStrategy ActiveExpeditionStrategy { get; set; } = ExpeditionStrategy.Steady;
    public string PendingTelegramId { get; set; } = string.Empty;
    public bool TelegramTriggeredThisRun { get; set; }
    public int TelegramBonusCoins { get; set; }
    public double TelegramRareBoost { get; set; }
    public List<string> UnlockedHiddenFurniture { get; set; } = new();
    [JsonIgnore] public string LastExpeditionHiddenDropId { get; set; } = string.Empty;
    [JsonIgnore] public string LastExpeditionCropDropId { get; set; } = string.Empty;

    // v0.50.0: 像素小厨房（食谱图鉴、成品料理袋、美食策略 Buff）× 打工职业技能树 × 每日高薪悬赏订单
    public List<string> DiscoveredRecipes { get; set; } = new();
    public Dictionary<string, int> DishInventory { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public string ActiveFoodBuffId { get; set; } = string.Empty;
    public DateTime? ActiveFoodBuffUntil { get; set; }
    public int TotalDishesCooked { get; set; }

    public CareerKind ActiveCareer { get; set; } = CareerKind.Coder;
    public Dictionary<string, int> CareerExp { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public string DailyOrdersDate { get; set; } = string.Empty;
    public List<DailyOrderState> DailyOrders { get; set; } = new();
    public int DailyOrdersCompletedTotal { get; set; }

    // v0.60.0: 像素邻里社交网（6位常驻访客羁绊 + 门口像素信箱来信）
    public List<VisitorBondState> VisitorBonds { get; set; } = new();
    public List<MailboxLetter> MailboxLetters { get; set; } = new();
    public int TotalVisitorVisits { get; set; }

    // v0.70.0: 桌面玩具盒 2.0 + 三卡带街机奖券与像素扭蛋机盲盒 + 举牌桌面便签
    public int ArcadeTickets { get; set; }
    public Dictionary<string, int> ArcadeHighScores { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> UnlockedGachaPrizes { get; set; } = new();
    public string DesktopStickyNote { get; set; } = string.Empty;

    // v0.80.0: 长期结构化记忆、多性格模板与日常习惯循环提醒统计
    public string UserNickname { get; set; } = string.Empty;
    public PetPersonaPreset ActivePersona { get; set; } = PetPersonaPreset.Energetic;
    public List<string> MemoryFacts { get; set; } = new();
    public int HabitRemindersCompleted { get; set; }

    // v0.90.0: 成就陈列馆已领取记录 + 节日礼盒已领取记录
    public List<string> ClaimedAchievements { get; set; } = new();
    public List<string> ClaimedFestivalGifts { get; set; } = new();

    // v1.0.0: 公测新手引导 & 老玩家「内测先驱」徽章
    public bool OnboardingCompleted { get; set; }
    public int OnboardingStep { get; set; }
    public bool PioneerBadgeUnlocked { get; set; }
    public bool PioneerWelcomeShown { get; set; }

    // v0.92.0: QQ 农场式 6x4 大菜园 + 统一联动仓库（种子/蔬菜/渔具/饵料/活鱼/宝物）
    public FarmState Farm { get; set; } = new();

    // v0.20.0: 弹力球顶球连击 & 每日陪伴手账 & 习惯称号统计
    public int BestBallCombo { get; set; }
    public long TotalKeystrokes { get; set; }
    public int CodingMinutesTotal { get; set; }
    public int ReadingMinutesTotal { get; set; }
    public int MusicMinutesTotal { get; set; }

    public string JournalDate { get; set; } = string.Empty;
    public int TodayKeystrokes { get; set; }
    public int TodayFocusMinutes { get; set; }
    public int TodayWorkCoins { get; set; }
    public int TodayFeeds { get; set; }
    public int TodayExpeditions { get; set; }
    public int TodayBallBestCombo { get; set; }
    public int TodayStayMinutes { get; set; }
    public int TypingMilestoneBucket { get; set; }
    public int TodaySleepMinutes { get; set; }
    public int TotalSleepMinutes { get; set; }

    private static readonly int[] BondThresholds = { 0, 50, 150, 300, 550, 850, 1200 };
    private static readonly string[] BondTitles = { "初识", "眼熟", "熟人", "朋友", "好友", "挚友", "家人" };

    [JsonIgnore]
    public int BondLevel
    {
        get
        {
            var level = 1;
            for (var i = 0; i < BondThresholds.Length; i++)
                if (BondPoints >= BondThresholds[i]) level = i + 1;
            return Math.Min(level, BondThresholds.Length);
        }
    }

    [JsonIgnore] public string BondTitle => BondTitles[BondLevel - 1];
    [JsonIgnore] public int BondLevelFloor => BondThresholds[BondLevel - 1];
    [JsonIgnore] public int BondLevelCeiling => BondLevel < BondThresholds.Length ? BondThresholds[BondLevel] : BondThresholds[BondLevel - 1];
    [JsonIgnore] public bool BondMaxed => BondLevel >= BondThresholds.Length;
    [JsonIgnore] public double FeedMultiplier => 1.0 + 0.10 * (BondLevel - 1);
    [JsonIgnore] public int WageIntervalSeconds => WageIntervalSec;
    [JsonIgnore] public double Sadness => Math.Clamp((1.0 - Mood / 100.0) * 0.55 + (1.0 - Hunger / 100.0) * 0.45, 0.0, 1.0);

    /// <summary>
    /// 健康偏低、心情低落、或健康与饱食同时偏低时进入伤心/不舒服状态（Sad）。
    /// </summary>
    [JsonIgnore]
    public bool IsSadStatus =>
        Mood < 30 || Health < 55 || (Health < 70 && Hunger < 35);

    /// <summary>
    /// 处于 Sad（低健康/低饱食/低落）或严重饥饿状态时，即使检测到音乐也不触发听歌蹦迪。
    /// </summary>
    [JsonIgnore]
    public bool SuppressesMusicDance =>
        IsSadStatus || Hunger < 15 || Condition is PetCondition.Sick or PetCondition.Starving;

    [JsonIgnore]
    public PetCondition Condition
    {
        get
        {
            if (Health < 55) return PetCondition.Sick;
            if (Hunger < 12) return PetCondition.Starving;
            if (Hunger < 35 || Mood < 35) return PetCondition.Hungry;
            if (Mood >= 72 && Hunger >= 55) return PetCondition.Happy;
            return PetCondition.Normal;
        }
    }

    [JsonIgnore]
    public string ConditionLabel => Condition switch
    {
        PetCondition.Happy => "开心",
        PetCondition.Normal => "还行",
        PetCondition.Hungry => "饿了",
        PetCondition.Starving => "饿坏了",
        PetCondition.Sick => "不太舒服",
        _ => "还行"
    };

    public static WorkFatigueStage GetWorkFatigueStage(int elapsedSeconds)
    {
        if (elapsedSeconds > WorkHealthDrainSeconds) return WorkFatigueStage.HealthDrain;
        if (elapsedSeconds >= WorkRestWarnSeconds) return WorkFatigueStage.RestRecommended;
        return WorkFatigueStage.Normal;
    }

    public WorkFatigueStage ApplyWorkMinute(int elapsedSeconds)
    {
        WorkMinutesTotal++;
        Hunger = Math.Max(0, Hunger - 0.35);

        var stage = GetWorkFatigueStage(elapsedSeconds);
        var activeBuff = GetActiveFoodBuff(DateTime.Now);
        if (stage == WorkFatigueStage.HealthDrain && activeBuff?.OvertimeShield != true)
        {
            Health = Math.Max(0, Health - WorkOvertimeHealthLossPerMinute);
            Mood = Math.Max(0, Mood - 0.3);
        }

        AddCareerExp(ActiveCareer, 2);
        return stage;
    }

    /// <summary>
    /// 退出软件或电脑休眠重新恢复时，冻结离线期间的状态衰减，完整维持退出前的饱食/心情/健康状态条，
    /// 并同步刷新更新时间与互动时间锚点，避免重开后立刻触发久未互动扣血/降心情惩罚。
    /// （菜园作物与探险倒计时使用各自独立时间戳，仍按现实时间正常推进。）
    /// </summary>
    public void PauseOfflineDecayOnResume(DateTime now)
    {
        LastUpdate = now;
        if (LastInteraction < now)
            LastInteraction = now;
    }

    public double ApplyDecay(DateTime now)
    {
        var hours = (now - LastUpdate).TotalHours;
        if (hours <= 0) return 0;

        var settled = Math.Min(hours, HoursCap);
        Hunger = Math.Max(0, Hunger - 4.0 * settled);

        var idleHours = (now - LastInteraction).TotalHours;
        var moodRate = Hunger < 40 ? 4.5 : 1.2;
        var healthRate = Hunger < 15 ? -2.5 : 0.35;

        if (idleHours > 0.5) moodRate += 2.0;
        if (idleHours > 1.0) { moodRate += 1.5; healthRate -= 1.5; }

        Mood = Math.Max(0, Mood - Math.Min(moodRate * settled, 35.0));
        Health = Math.Clamp(Health + healthRate * settled, 18, 100);
        LastUpdate = now;
        return settled;
    }

    public void RegisterInteraction(bool countsAsClick)
    {
        if (countsAsClick) Interactions++;
        LastInteraction = DateTime.Now;
    }

    public void RegisterCleanup(int files, long bytes) { FilesCleaned += files; BytesCleaned += bytes; }

    public void EarnCoins(int amount)
    {
        if (amount <= 0) return;
        Coins += amount;
        TotalCoinsEarned += amount;
    }

    public bool AddBond(int points)
    {
        if (points <= 0) return false;
        var before = BondLevel;
        BondPoints += points;
        return BondLevel > before;
    }

    public bool BuyAndUseItem(ShopItemDef item, out string message)
    {
        if (Coins < item.Price)
        {
            message = $"金币不够啦（需要 {item.Price} 币，当前 {Coins} 币），先让我去打工赚工资吧～";
            return false;
        }
        if (item.Kind == ShopItemKind.Food && Hunger >= 99.0 && Mood >= 99.0)
        {
            message = "我现在吃得圆滚滚、心情也满分啦，先帮你省下金币吧～";
            return false;
        }
        if (item.Kind == ShopItemKind.Medicine && Health >= 99.0)
        {
            message = "我现在健康值满满的，不用吃药哦～";
            return false;
        }

        Coins -= item.Price;
        ItemsBought++;
        if (item.HungerGain > 0) Hunger = Math.Min(100, Hunger + item.HungerGain);
        if (item.HealthGain > 0) Health = Math.Min(100, Health + item.HealthGain);
        if (item.MoodGain > 0) Mood = Math.Min(100, Mood + item.MoodGain);
        if (item.BondGain > 0) AddBond(item.BondGain);
        LastInteraction = DateTime.Now;

        message = item.Kind == ShopItemKind.Food
            ? $"享用「{item.Name}」成功！（{item.EffectSummary}）"
            : $"服下「{item.Name}」，舒服多啦！（{item.EffectSummary}）";
        return true;
    }

    public bool IsAccessoryUnlocked(string id)
    {
        if (string.Equals(id, "none", StringComparison.OrdinalIgnoreCase)) return true;
        var def = Accessories.Find(id);
        if (BondLevel >= def.UnlockLevel) return true;
        return OwnedAccessories.Any(x => string.Equals(x, def.Id, StringComparison.OrdinalIgnoreCase));
    }

    public bool BuyOrEquipAccessory(string id, out string message, out bool purchased)
    {
        purchased = false;
        var def = Accessories.Find(id);

        if (IsAccessoryUnlocked(def.Id))
        {
            ActiveAccessory = string.Equals(ActiveAccessory, def.Id, StringComparison.OrdinalIgnoreCase) ? "none" : def.Id;
            message = ActiveAccessory == "none" ? $"已摘下「{def.Label}」" : $"已换上像素头饰「{def.Label}」啦！";
            return true;
        }

        if (Coins < def.Price)
        {
            message = $"金币不够啦（需要 {def.Price} 币，当前 {Coins} 币），去打工攒点工资吧～";
            return false;
        }

        Coins -= def.Price;
        ItemsBought++;
        OwnedAccessories.Add(def.Id);
        ActiveAccessory = def.Id;
        AddBond(5);
        purchased = true;
        message = $"购买并戴上「{def.Label}」成功！好看吗？";
        return true;
    }

    public bool BuyToyBall(out string message)
    {
        if (ToyBallUnlocked) { message = "已经拥有像素弹力球啦！"; return true; }
        if (Coins < ShopCatalog.ToyBallPrice) { message = $"金币不够啦（需要 {ShopCatalog.ToyBallPrice} 币，当前 {Coins} 币）"; return false; }

        Coins -= ShopCatalog.ToyBallPrice;
        ToyBallUnlocked = true;
        ItemsBought++;
        AddBond(6);
        message = "解锁「像素彩虹弹力球」成功！快去玩具盒扔出来跟我玩吧～";
        return true;
    }

    public bool BuyToyLaser(out string message)
    {
        if (ToyLaserUnlocked) { message = "已经拥有逗猫激光笔啦！"; return true; }
        if (Coins < ShopCatalog.ToyLaserPrice) { message = $"金币不够啦（需要 {ShopCatalog.ToyLaserPrice} 币，当前 {Coins} 币）"; return false; }

        Coins -= ShopCatalog.ToyLaserPrice;
        ToyLaserUnlocked = true;
        ItemsBought++;
        AddBond(5);
        message = "解锁「逗猫激光笔」成功！快在玩具盒开启追红点模式吧～";
        return true;
    }

    public bool BuyToyPaperPlane(out string message)
    {
        if (ToyPaperPlaneUnlocked) { message = "已经拥有像素纸飞机啦！"; return true; }
        if (Coins < ShopCatalog.ToyPaperPlanePrice) { message = $"金币不够啦（需要 {ShopCatalog.ToyPaperPlanePrice} 币，当前 {Coins} 币）"; return false; }

        Coins -= ShopCatalog.ToyPaperPlanePrice;
        ToyPaperPlaneUnlocked = true;
        ItemsBought++;
        AddBond(5);
        message = "解锁「像素纸飞机」成功！快去玩具盒放飞一架吧～";
        return true;
    }

    public bool StartExpedition(int minutes, DateTime now, out string message, string packId = "none", double roomRareBoost = 0.0)
    {
        if (ExpeditionActive) { message = "我已经在外面探险啦，等我回来吧～"; return false; }
        if (Hunger < 15) { message = "肚子太饿走不动远门啦（需要饱食 ≥ 15），先给我吃点东西吧～"; return false; }

        var pack = ExpeditionPacks.Find(packId);
        if (pack.Price > 0 && Coins < pack.Price)
        {
            message = $"行囊补给「{pack.Name}」需要 {pack.Price} 币（当前 {Coins} 币），可以先选「轻装出发」哦～";
            return false;
        }

        if (pack.Price > 0) Coins -= pack.Price;

        var mins = Math.Max(1, (int)Math.Round(Math.Clamp(minutes, 1, 180) * pack.TimeMultiplier));
        var targetSouv = SouvenirCatalog.PickForReturn(CollectedSouvenirs, pack.RareChanceBoost + roomRareBoost);

        Hunger = Math.Max(0, Hunger - 10);
        ExpeditionActive = true;
        ExpeditionPackId = pack.Id;
        ExpeditionDurationMinutes = mins;
        ExpeditionEndTime = now.AddMinutes(mins);
        ExpeditionDestination = targetSouv.Place;
        LastInteraction = now;

        var packTag = pack.Id == "none" ? "" : $"（携带「{pack.Name}」）";
        message = $"带上小干粮{packTag}出发去「{targetSouv.Place}」探险啦（预计 {mins} 分钟后回来）！";
        return true;
    }

    public int GetRegionProgress(string regionId)
    {
        RegionProgress ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        return RegionProgress.TryGetValue(regionId, out var p) ? Math.Clamp(p, 0, 100) : 0;
    }

    public bool IsExpeditionGearUnlocked(string gearId)
    {
        var def = ExpeditionV2Catalog.FindGear(gearId);
        return def.Price <= 0 || OwnedExpeditionGear.Any(x => string.Equals(x, def.Id, StringComparison.OrdinalIgnoreCase));
    }

    public bool TryBuyOrEquipExpeditionGear(string gearId, out string message, out bool purchased)
    {
        purchased = false;
        var def = ExpeditionV2Catalog.FindGear(gearId);
        if (IsExpeditionGearUnlocked(def.Id))
        {
            ActiveExpeditionGear = def.Id;
            message = def.Id == "none" ? "已切换为轻装探险" : $"已装备探险工具「{def.Name}」！";
            return true;
        }
        if (Coins < def.Price)
        {
            message = $"购买「{def.Name}」需要 {def.Price} 币（当前 {Coins} 币）";
            return false;
        }
        Coins -= def.Price;
        ItemsBought++;
        OwnedExpeditionGear.Add(def.Id);
        ActiveExpeditionGear = def.Id;
        AddBond(5);
        purchased = true;
        message = $"购买并装备「{def.Name}」成功！（{def.Summary}）";
        return true;
    }

    public bool TryTriggerMidwayTelegram(out ExpeditionTelegramDef? telegram)
    {
        telegram = null;
        if (!ExpeditionActive || TelegramTriggeredThisRun || !string.IsNullOrEmpty(PendingTelegramId))
            return false;
        var idx = Random.Shared.Next(ExpeditionV2Catalog.Telegrams.Length);
        var picked = ExpeditionV2Catalog.Telegrams[idx];
        PendingTelegramId = picked.Id;
        TelegramTriggeredThisRun = true;
        telegram = picked;
        return true;
    }

    public bool ResolveExpeditionTelegram(int choiceIndex, out string resultText)
    {
        if (string.IsNullOrWhiteSpace(PendingTelegramId))
        {
            resultText = "当前没有待回复的旅途电报～";
            return false;
        }
        var tg = ExpeditionV2Catalog.FindTelegram(PendingTelegramId);
        PendingTelegramId = string.Empty;
        var isA = choiceIndex == 0;
        var coins = isA ? tg.CoinsA : tg.CoinsB;
        var rare = isA ? tg.RareBoostA : tg.RareBoostB;
        var crop = isA ? tg.CropRewardA : tg.CropRewardB;

        TelegramBonusCoins += coins;
        TelegramRareBoost += rare;
        if (!string.IsNullOrEmpty(crop))
        {
            EnsureGreenhouseSlots();
            CropInventory[crop] = CropInventory.TryGetValue(crop, out var cur) ? cur + 1 : 1;
        }
        AddBond(2);
        resultText = isA ? tg.ChoiceAResult : tg.ChoiceBResult;
        return true;
    }

    public (SouvenirDef Souvenir, bool IsNew, int CoinsFound, int BondGain, ExpeditionEncounterDef Encounter) CompleteExpedition(
        DateTime now,
        string? customStory = null,
        int roomBonusCoins = 0,
        double roomRareBoost = 0.0,
        double profileCoinBonus = 0.0,
        double profileRareBonus = 0.0)
    {
        EnsureDailyJournal(now);
        EnsureGreenhouseSlots();
        RegionProgress ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        UnlockedHiddenFurniture ??= new List<string>();
        LastExpeditionHiddenDropId = string.Empty;
        LastExpeditionCropDropId = string.Empty;

        // Auto-resolve unread telegram by strategy before settling
        if (!string.IsNullOrWhiteSpace(PendingTelegramId))
            ResolveExpeditionTelegram(ActiveExpeditionStrategy == ExpeditionStrategy.Steady ? 1 : 0, out _);

        var region = ExpeditionV2Catalog.FindRegion(ActiveExpeditionRegion);
        var pack = ExpeditionPacks.Find(ExpeditionPackId);
        var totalRare = pack.RareChanceBoost + roomRareBoost + profileRareBonus + TelegramRareBoost;

        // Pick regional souvenir if matched, else fallback cleanly
        var regionalCandidates = SouvenirCatalog.All.Where(s => region.SouvenirIds.Contains(s.Id, StringComparer.OrdinalIgnoreCase)).ToList();
        var souvenir = SouvenirCatalog.All.FirstOrDefault(s => s.Place == ExpeditionDestination);
        if (souvenir is null)
        {
            var unownedRegional = regionalCandidates.Where(s => !CollectedSouvenirs.Contains(s.Id, StringComparer.OrdinalIgnoreCase)).ToList();
            if (unownedRegional.Count > 0 && Random.Shared.NextDouble() < Math.Clamp(0.75 + totalRare, 0.0, 0.98))
                souvenir = unownedRegional[Random.Shared.Next(unownedRegional.Count)];
            else
                souvenir = SouvenirCatalog.PickForReturn(CollectedSouvenirs, totalRare);
        }

        var isNew = !CollectedSouvenirs.Any(x => string.Equals(x, souvenir.Id, StringComparison.OrdinalIgnoreCase));
        if (isNew) CollectedSouvenirs.Add(souvenir.Id);

        var tierMult = ActiveExpeditionTier switch
        {
            ExpeditionTier.Secret => 1.55,
            ExpeditionTier.Deep => 1.25,
            _ => 1.0
        };
        var baseCoins = Math.Clamp(12 + ExpeditionDurationMinutes / 2, 15, 50) + pack.BonusCoins + Math.Max(0, roomBonusCoins) + TelegramBonusCoins;
        var coinsFound = (int)Math.Round((baseCoins + Random.Shared.Next(5, 18)) * (1.0 + Math.Max(0, profileCoinBonus)) * tierMult);
        var bondGain = Math.Clamp(8 + ExpeditionDurationMinutes / 5, 10, 28);

        // Increase regional exploration progress (Normal +25%, Deep +35%, Secret +20%)
        var progGain = ActiveExpeditionTier switch
        {
            ExpeditionTier.Deep => 35,
            ExpeditionTier.Secret => 20,
            _ => 25
        };
        RegionProgress[region.Id] = Math.Min(100, GetRegionProgress(region.Id) + progGain);

        // Hidden exclusive furniture drop roll (guaranteed on Secret tier if unowned remains!)
        var unownedHidden = region.HiddenFurnitureIds
            .Where(fid => !UnlockedHiddenFurniture.Contains(fid, StringComparer.OrdinalIgnoreCase))
            .ToList();
        var hiddenChance = ActiveExpeditionTier == ExpeditionTier.Secret ? 1.0
            : (ActiveExpeditionTier == ExpeditionTier.Deep ? 0.55 + totalRare * 0.5 : 0.25 + totalRare * 0.4);
        if (unownedHidden.Count > 0 && Random.Shared.NextDouble() < Math.Clamp(hiddenChance, 0.0, 1.0))
        {
            var droppedId = unownedHidden[Random.Shared.Next(unownedHidden.Count)];
            UnlockedHiddenFurniture.Add(droppedId);
            LastExpeditionHiddenDropId = droppedId;
        }

        // Regional bonus crop ingredient drop for kitchen/greenhouse loop
        if (region.DropCropIds.Length > 0)
        {
            var cId = region.DropCropIds[Random.Shared.Next(region.DropCropIds.Length)];
            CropInventory[cId] = CropInventory.TryGetValue(cId, out var cCur) ? cCur + 1 : 1;
            LastExpeditionCropDropId = cId;
        }

        EarnCoins(coinsFound);
        AddBond(bondGain);
        Mood = Math.Min(100, Mood + 12);
        ExpeditionsCompleted++;
        TodayExpeditions++;

        var encounter = ExpeditionEncounters.PickRandom();
        PendingEncounterId = encounter.Id;

        var story = string.IsNullOrWhiteSpace(customStory) ? souvenir.OfflineStory : customStory.Trim();
        Postcards.Insert(0, new TravelPostcard(souvenir.Id, souvenir.Name, souvenir.Place, story, now, coinsFound));
        if (Postcards.Count > 24) Postcards.RemoveRange(24, Postcards.Count - 24);

        ExpeditionActive = false;
        ExpeditionEndTime = null;
        ExpeditionDurationMinutes = 0;
        ExpeditionDestination = string.Empty;
        ExpeditionPackId = "none";
        PendingTelegramId = string.Empty;
        TelegramTriggeredThisRun = false;
        TelegramBonusCoins = 0;
        TelegramRareBoost = 0;
        LastInteraction = now;

        return (souvenir, isNew, coinsFound, bondGain, encounter);
    }

    public void CancelExpedition()
    {
        ExpeditionActive = false;
        ExpeditionEndTime = null;
        ExpeditionDurationMinutes = 0;
        ExpeditionDestination = string.Empty;
    }

    public bool RecordCheckIn(DateTime now)
    {
        var today = now.Date;
        var todayStr = today.ToString("yyyy-MM-dd");
        if (LastCheckInDate == todayStr) return false;

        if (DateTime.TryParse(LastCheckInDate, out var lastDate) && (today - lastDate.Date).Days == 1)
            StreakDays = Math.Max(1, StreakDays + 1);
        else
            StreakDays = 1;

        LastCheckInDate = todayStr;
        AddBond(5);
        EarnCoins(10);
        return true;
    }

    public (bool LeveledUp, bool QuestCompleted, int BondReward, int CoinReward) RecordPomodoro(int minutes)
    {
        var mins = Math.Clamp(minutes, 1, 1440);
        EnsureDailyJournal(DateTime.Now);
        PomodorosCompleted++;
        FocusMinutesTotal += mins;
        TodayFocusMinutes += mins;
        if (FocusPlantStage < 3) FocusPlantStage++;
        Mood = Math.Min(100, Mood + 10);
        Health = Math.Min(100, Health + 4);
        LastInteraction = DateTime.Now;

        var bondReward = Math.Clamp(8 + mins / 4, 10, 60);
        var coinReward = Math.Clamp(6 + mins / 3, 8, 120);

        var leveledUp = AddBond(bondReward);
        EarnCoins(coinReward);
        var questDone = AdvanceQuest(QuestKind.Focus);
        return (leveledUp, questDone, bondReward, coinReward);
    }

    public AccessoryDef? GetNewlyUnlockedAccessory(int previousLevel)
    {
        foreach (var item in Accessories.All)
            if (item.UnlockLevel > previousLevel && item.UnlockLevel <= BondLevel) return item;
        return null;
    }

    public AccessoryDef CycleAccessory()
    {
        var unlocked = Accessories.All.Where(a => IsAccessoryUnlocked(a.Id)).ToList();
        if (unlocked.Count == 0) { ActiveAccessory = "none"; return Accessories.All[0]; }
        var idx = unlocked.FindIndex(a => string.Equals(a.Id, ActiveAccessory, StringComparison.OrdinalIgnoreCase));
        var next = unlocked[(idx + 1) % unlocked.Count];
        ActiveAccessory = next.Id;
        return next;
    }

    public void EnsureDailyQuest(DateTime now)
    {
        var today = now.ToString("yyyy-MM-dd");
        if (QuestDate == today && QuestIndex >= 0 && QuestIndex < Quests.Pool.Length) return;

        QuestDate = today;
        QuestProgress = 0;
        QuestDone = false;
        QuestIndex = new Random(int.Parse(now.ToString("yyyyMMdd"))).Next(Quests.Pool.Length);
    }

    [JsonIgnore]
    public QuestDef CurrentQuest => QuestIndex >= 0 && QuestIndex < Quests.Pool.Length ? Quests.Pool[QuestIndex] : Quests.Pool[0];

    public bool AdvanceQuest(QuestKind kind, int amount = 1)
    {
        if (QuestDone || amount <= 0) return false;
        if (QuestIndex < 0 || QuestIndex >= Quests.Pool.Length) return false;

        var def = Quests.Pool[QuestIndex];
        if (def.Kind != kind) return false;

        QuestProgress = Math.Min(def.Target, QuestProgress + amount);
        if (QuestProgress < def.Target) return false;

        QuestDone = true;
        AddBond(def.Reward);
        EarnCoins(15);
        Mood = Math.Min(100, Mood + 6);
        return true;
    }

    public int ApplyReunionBonus()
    {
        var awayHours = (DateTime.Now - LastUpdate).TotalHours;
        if (awayHours < 6) return 0;
        var bonus = awayHours >= 24 ? 15 : 10;
        Mood = Math.Min(100, Mood + bonus);
        return bonus;
    }

    [JsonIgnore] public double IdleHours => (DateTime.Now - LastInteraction).TotalHours;

    public int Feed(int fileCount, double flavorMultiplier = 1.0)
    {
        EnsureDailyJournal(DateTime.Now);
        TodayFeeds += Math.Max(1, fileCount);
        var mult = Math.Clamp(flavorMultiplier, 0.8, 1.5);
        var gain = (6.0 + Math.Log2(1 + fileCount) * 4.0) * FeedMultiplier * mult;
        Hunger = Math.Min(100, Hunger + gain);
        Mood = Math.Min(100, Mood + gain * 0.6);
        return (int)Math.Round(gain);
    }


    // ==================== v0.20.0 新增生态与养成方法 ====================

    public void EnsureDailyJournal(DateTime now)
    {
        var today = now.ToString("yyyy-MM-dd");
        if (JournalDate == today) return;
        JournalDate = today;
        TodayKeystrokes = 0;
        TodayFocusMinutes = 0;
        TodayWorkCoins = 0;
        TodayFeeds = 0;
        TodayExpeditions = 0;
        TodayBallBestCombo = 0;
        TodayStayMinutes = 0;
        TypingMilestoneBucket = 0;
        TodaySleepMinutes = 0;
    }

    public int RecordTypingPulses(int pulses, DateTime now)
    {
        if (pulses <= 0) return 0;
        EnsureDailyJournal(now);
        TodayKeystrokes += pulses;
        TotalKeystrokes += pulses;
        var nextBucket = TodayKeystrokes / (ActiveCareer == CareerKind.Coder ? Math.Max(90, 150 - GetCareerLevel(CareerKind.Coder) * 12) : 150);
        var bonus = Math.Max(0, nextBucket - TypingMilestoneBucket);
        if (bonus > 0)
        {
            TypingMilestoneBucket = nextBucket;
            var foodBuff = GetActiveFoodBuff(now);
            if (foodBuff?.TypingCoinDouble == true) bonus *= 2;
            EarnCoins(bonus);
            TodayWorkCoins += bonus;
            RecordOrderProgress("work_coins", bonus);
        }
        return bonus;
    }


    public double ApplySleepMinute(double healthPerMinute = 1.5)
    {
        EnsureDailyJournal(DateTime.Now);
        TodaySleepMinutes++;
        TotalSleepMinutes++;
        var before = Health;
        Health = Math.Min(100, Health + Math.Clamp(healthPerMinute, 1.0, 4.0));
        Mood = Math.Min(100, Mood + 0.5);
        Hunger = Math.Max(0, Hunger - 0.1);
        LastUpdate = DateTime.Now;
        return Math.Max(0, Health - before);
    }

    public void RecordWorkCoinEarned(int amount, DateTime now)
    {
        if (amount <= 0) return;
        EnsureDailyJournal(now);
        EarnCoins(amount);
        TodayWorkCoins += amount;
        RecordOrderProgress("work_coins", amount);
    }

    public (bool IsNewRecord, int BonusCoins) RecordBallCombo(int combo, DateTime now)
    {
        EnsureDailyJournal(now);
        if (combo > TodayBallBestCombo) TodayBallBestCombo = combo;
        var isNew = combo > BestBallCombo;
        if (isNew) BestBallCombo = combo;

        var bonus = 0;
        if (combo >= 3 && (combo == 3 || combo == 5 || combo % 5 == 0))
            bonus = Math.Clamp(combo / 2, 2, 12);
        else if (isNew && combo >= 4)
            bonus = 3;

        if (bonus > 0) EarnCoins(bonus);
        return (isNew, bonus);
    }

    public bool IsDeskThemeUnlocked(string? id)
    {
        var def = DeskThemes.Find(id);
        if (def.Price <= 0) return true;
        return OwnedDeskThemes.Any(x => string.Equals(x, def.Id, StringComparison.OrdinalIgnoreCase));
    }

    public bool BuyOrEquipDeskTheme(string id, out string message, out bool purchased)
    {
        purchased = false;
        var def = DeskThemes.Find(id);
        if (IsDeskThemeUnlocked(def.Id))
        {
            ActiveDeskTheme = def.Id;
            message = $"工位已切换为「{def.Name}」啦！";
            return true;
        }
        if (Coins < def.Price)
        {
            message = $"金币不够啦（需要 {def.Price} 币，当前 {Coins} 币），先去打工攒工资吧～";
            return false;
        }
        Coins -= def.Price;
        ItemsBought++;
        OwnedDeskThemes.Add(def.Id);
        ActiveDeskTheme = def.Id;
        AddBond(6);
        purchased = true;
        message = $"解锁并换上「{def.Name}」成功！打工更有仪式感啦～";
        return true;
    }

    public bool ToggleDeskOrnament(string souvenirId, out string message)
    {
        if (!CollectedSouvenirs.Any(x => string.Equals(x, souvenirId, StringComparison.OrdinalIgnoreCase)))
        {
            message = "这件纪念品还没收集到哦，先去像素门外探险吧～";
            return false;
        }

        var souv = SouvenirCatalog.Find(souvenirId);
        if (string.Equals(DeskOrnamentLeft, souv.Id, StringComparison.OrdinalIgnoreCase))
        {
            DeskOrnamentLeft = string.Empty;
            message = $"已把「{souv.Name}」从工位左槽位收起";
            return true;
        }
        if (string.Equals(DeskOrnamentRight, souv.Id, StringComparison.OrdinalIgnoreCase))
        {
            DeskOrnamentRight = string.Empty;
            message = $"已把「{souv.Name}」从工位右槽位收起";
            return true;
        }

        if (string.IsNullOrEmpty(DeskOrnamentLeft))
        {
            DeskOrnamentLeft = souv.Id;
            message = $"已把「{souv.Name}」摆上工位左侧！打工时就能看到啦～";
            return true;
        }
        if (string.IsNullOrEmpty(DeskOrnamentRight))
        {
            DeskOrnamentRight = souv.Id;
            message = $"已把「{souv.Name}」摆上工位右侧！工位越来越温馨啦～";
            return true;
        }

        DeskOrnamentRight = DeskOrnamentLeft;
        DeskOrnamentLeft = souv.Id;
        message = $"已把「{souv.Name}」摆上工位左侧（原摆件已顺移至右侧）！";
        return true;
    }

    public bool IsSouvenirOnDesk(string souvenirId) =>
        string.Equals(DeskOrnamentLeft, souvenirId, StringComparison.OrdinalIgnoreCase)
        || string.Equals(DeskOrnamentRight, souvenirId, StringComparison.OrdinalIgnoreCase);

    public bool ResolveEncounterChoice(int choiceIndex, out string resultText)
    {
        if (string.IsNullOrWhiteSpace(PendingEncounterId))
        {
            resultText = "当前没有待处理的奇遇事件哦～";
            return false;
        }
        var enc = ExpeditionEncounters.Find(PendingEncounterId);
        PendingEncounterId = string.Empty;

        var isA = choiceIndex == 0;
        var coins = isA ? enc.CoinsA : enc.CoinsB;
        var mood = isA ? enc.MoodA : enc.MoodB;
        var hunger = isA ? enc.HungerA : enc.HungerB;
        var bond = isA ? enc.BondA : enc.BondB;

        if (coins > 0) EarnCoins(coins);
        Mood = Math.Clamp(Mood + mood, 0, 100);
        Hunger = Math.Clamp(Hunger + hunger, 0, 100);
        if (bond > 0) AddBond(bond);
        LastInteraction = DateTime.Now;

        resultText = isA ? enc.ChoiceAResult : enc.ChoiceBResult;
        return true;
    }

    public bool HarvestFocusPlant(out string message)
    {
        if (FocusPlantStage < 3)
        {
            var left = 3 - FocusPlantStage;
            message = $"像素小盆栽还在成长中（当前 {FocusPlantStage}/3 阶，再完成 {left} 轮番茄钟就能结出神秘果实啦）～";
            return false;
        }
        FocusPlantStage = 0;
        FocusPlantHarvests++;
        EnsureGreenhouseSlots();
        GreenhouseSlots[0].GrowthPoints = 0;
        GreenhouseSlots[0].WaterCount = 0;
        if (!DiscoveredCrops.Contains("tomato", StringComparer.OrdinalIgnoreCase))
            DiscoveredCrops.Add("tomato");
        TotalCropsHarvested++;
        Hunger = Math.Min(100, Hunger + 35);
        Mood = Math.Min(100, Mood + 25);
        Health = Math.Min(100, Health + 10);
        EarnCoins(20);
        AddBond(6);
        LastInteraction = DateTime.Now;
        message = $"采摘并享用了第 {FocusPlantHarvests} 颗「神秘像素果实」！（饱食+35 · 心情+25 · +20币 · 已种下新幼苗）";
        return true;
    }

    public void EnsureGreenhouseSlots()
    {
        GreenhouseSlots ??= new List<GreenhouseSlot>();
        CropInventory ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        DiscoveredCrops ??= new List<string>();

        for (var i = 0; i < GreenhouseCatalog.SlotUnlockPrices.Length; i++)
        {
            var slot = GreenhouseSlots.FirstOrDefault(s => s.SlotIndex == i);
            if (slot is null)
            {
                slot = new GreenhouseSlot
                {
                    SlotIndex = i,
                    Unlocked = i == 0,
                    CropId = i == 0 ? "tomato" : (i == 1 ? "coffee" : "sakura"),
                    GrowthPoints = i == 0 ? Math.Clamp(FocusPlantStage, 0, 3) : 0
                };
                GreenhouseSlots.Add(slot);
            }
            if (i == 0) slot.Unlocked = true;
            slot.CropId = GreenhouseCatalog.Find(slot.CropId).Id;
        }
        GreenhouseSlots.Sort((a, b) => a.SlotIndex.CompareTo(b.SlotIndex));
        SyncPrimaryPlantStageFromSlot0();
    }

    public void SyncPrimaryPlantStageFromSlot0()
    {
        if (GreenhouseSlots.Count > 0)
            FocusPlantStage = Math.Clamp(GreenhouseSlots[0].VisualStage, 0, 3);
    }

    public bool TryUnlockGreenhouseSlot(int slotIndex, out string message)
    {
        EnsureGreenhouseSlots();
        if (slotIndex < 0 || slotIndex >= GreenhouseSlots.Count)
        {
            message = "无效的温室槽位";
            return false;
        }
        var slot = GreenhouseSlots[slotIndex];
        if (slot.Unlocked)
        {
            message = $"温室花盆 #{slotIndex + 1} 已经解锁啦！";
            return true;
        }
        var price = GreenhouseCatalog.SlotUnlockPrices[slotIndex];
        if (Coins < price)
        {
            message = $"解锁温室花盆 #{slotIndex + 1} 需要 {price} 币（当前 {Coins} 币）";
            return false;
        }
        Coins -= price;
        ItemsBought++;
        slot.Unlocked = true;
        AddBond(6);
        message = $"成功解锁温室花盆 #{slotIndex + 1}！可以同时培育多株像素作物啦～";
        return true;
    }

    public bool TryPlantCrop(int slotIndex, string cropId, out string message)
    {
        EnsureGreenhouseSlots();
        if (slotIndex < 0 || slotIndex >= GreenhouseSlots.Count)
        {
            message = "无效的温室槽位";
            return false;
        }
        var slot = GreenhouseSlots[slotIndex];
        if (!slot.Unlocked)
        {
            message = $"温室花盆 #{slotIndex + 1} 尚未解锁";
            return false;
        }
        var def = GreenhouseCatalog.Find(cropId);
        if (def.SeedPrice > 0 && Coins < def.SeedPrice)
        {
            message = $"购买「{def.Name}」种子需要 {def.SeedPrice} 币（当前 {Coins} 币）";
            return false;
        }
        if (def.SeedPrice > 0) Coins -= def.SeedPrice;
        slot.CropId = def.Id;
        slot.GrowthPoints = 0;
        slot.WaterCount = 0;
        if (slotIndex == 0) SyncPrimaryPlantStageFromSlot0();
        message = $"已在花盆 #{slotIndex + 1} 播下「{def.Name}」种子！（偏好：{def.PreferenceHint}）";
        return true;
    }

    public int AdvanceGreenhouseGrowth(double basePoints, RoomClimateSnapshot climate, WeatherKind weather)
    {
        EnsureGreenhouseSlots();
        var matured = 0;
        foreach (var slot in GreenhouseSlots)
        {
            if (!slot.Unlocked || slot.IsMature) continue;
            var def = GreenhouseCatalog.Find(slot.CropId);
            var (mult, _, _) = RoomClimateEngine.EvaluateCropPreference(def, climate, weather);
            slot.GrowthPoints = Math.Min(def.GrowthRequired, slot.GrowthPoints + basePoints * mult);
            if (slot.IsMature) matured++;
        }
        SyncPrimaryPlantStageFromSlot0();
        return matured;
    }

    public bool TryWaterGreenhouseSlot(int slotIndex, RoomClimateSnapshot climate, WeatherKind weather, out string message)
    {
        EnsureGreenhouseSlots();
        if (slotIndex < 0 || slotIndex >= GreenhouseSlots.Count || !GreenhouseSlots[slotIndex].Unlocked)
        {
            message = "请先解锁该温室花盆～";
            return false;
        }
        var slot = GreenhouseSlots[slotIndex];
        var def = GreenhouseCatalog.Find(slot.CropId);
        if (slot.IsMature)
        {
            message = $"「{def.Name}」已经成熟啦，快点击采摘吧！";
            return false;
        }
        var now = DateTime.Now;
        if (!App.IsAutomatedTest && (now - slot.LastWateredAt).TotalMinutes < 3.0)
        {
            message = $"花盆 #{slotIndex + 1} 土壤还湿润着呢，过几分钟再来浇水吧～";
            return false;
        }

        var (mult, _, note) = RoomClimateEngine.EvaluateCropPreference(def, climate, weather);
        slot.LastWateredAt = now;
        slot.WaterCount++;
        slot.GrowthPoints = Math.Min(def.GrowthRequired, slot.GrowthPoints + 0.85 * mult);
        SyncPrimaryPlantStageFromSlot0();
        AddBond(1);
        var pct = (int)Math.Round(slot.ProgressRatio * 100);
        message = slot.IsMature
            ? $"浇水成功！「{def.Name}」完全成熟啦（{note}），快来采摘吧！"
            : $"给「{def.Name}」浇水成功（进度 {pct}% · {note}）～";
        return true;
    }

    public bool TryHarvestGreenhouseSlot(
        int slotIndex,
        bool storeInInventory,
        RoomClimateSnapshot climate,
        WeatherKind weather,
        out CropHarvestResult? result,
        out string message)
    {
        EnsureGreenhouseSlots();
        result = null;
        if (slotIndex < 0 || slotIndex >= GreenhouseSlots.Count || !GreenhouseSlots[slotIndex].Unlocked)
        {
            message = "无效的温室花盆";
            return false;
        }
        var slot = GreenhouseSlots[slotIndex];
        var def = GreenhouseCatalog.Find(slot.CropId);
        if (!slot.IsMature)
        {
            var pct = (int)Math.Round(slot.ProgressRatio * 100);
            message = $"「{def.Name}」还在成长中（{pct}%），专注番茄钟或浇水可以加速成长哦～";
            return false;
        }

        var (_, qualBonus, _) = RoomClimateEngine.EvaluateCropPreference(def, climate, weather);
        var roll = Random.Shared.NextDouble();
        var quality = roll < 0.08 + qualBonus * 0.45 ? CropQuality.Legendary
            : roll < 0.30 + qualBonus ? CropQuality.Shiny
            : CropQuality.Normal;

        var qMult = GreenhouseCatalog.QualityMultiplier(quality);
        var qLabel = GreenhouseCatalog.QualityLabel(quality);
        var isNew = !DiscoveredCrops.Any(x => string.Equals(x, def.Id, StringComparison.OrdinalIgnoreCase));
        if (isNew) DiscoveredCrops.Add(def.Id);

        slot.GrowthPoints = 0;
        slot.WaterCount = 0;
        TotalCropsHarvested++;
        RecordOrderProgress("harvest", 1);
        if (slotIndex == 0) FocusPlantHarvests++;
        SyncPrimaryPlantStageFromSlot0();

        var coins = (int)Math.Round(def.BaseCoinValue * qMult);
        if (storeInInventory)
        {
            var key = def.Id;
            CropInventory[key] = CropInventory.TryGetValue(key, out var cur) ? cur + 1 : 1;
            var bonusCoins = Math.Max(4, coins / 4);
            EarnCoins(bonusCoins);
            AddBond(quality == CropQuality.Legendary ? 8 : 4);
            LastInteraction = DateTime.Now;
            var sum = $"收获 [{qLabel}]「{def.Name}」已存入原料背包（库存 {CropInventory[key]} · +{bonusCoins}币）";
            result = new CropHarvestResult(def, quality, isNew, true, bonusCoins, sum);
            message = sum;
            return true;
        }
        else
        {
            Hunger = Math.Min(100, Hunger + def.EatHungerGain * qMult);
            Mood = Math.Min(100, Mood + def.EatMoodGain * qMult);
            Health = Math.Min(100, Health + def.EatHealthGain * qMult);
            EarnCoins(coins);
            AddBond(quality == CropQuality.Legendary ? 10 : (quality == CropQuality.Shiny ? 7 : 5));
            LastInteraction = DateTime.Now;
            var sum = $"品尝了 [{qLabel}]「{def.Name}」！饱食+{def.EatHungerGain * qMult:F0} · 心情+{def.EatMoodGain * qMult:F0} · +{coins}币";
            result = new CropHarvestResult(def, quality, isNew, false, coins, sum);
            message = sum;
            return true;
        }
    }

    public int GetCropCount(string cropId) =>
        CropInventory is not null && CropInventory.TryGetValue(cropId, out var n) ? n : 0;

    public bool ConsumeCrop(string cropId, int count = 1)
    {
        if (CropInventory is null || !CropInventory.TryGetValue(cropId, out var cur) || cur < count) return false;
        if (cur == count) CropInventory.Remove(cropId);
        else CropInventory[cropId] = cur - count;
        return true;
    }

    // ==================== v0.50.0 像素小厨房、职业技能树与悬赏委托 ====================

    public int GetDishCount(string dishId) =>
        DishInventory is not null && DishInventory.TryGetValue(dishId, out var n) ? n : 0;

    public DishRecipeDef? GetActiveFoodBuff(DateTime now)
    {
        if (string.IsNullOrWhiteSpace(ActiveFoodBuffId) || !ActiveFoodBuffUntil.HasValue || now >= ActiveFoodBuffUntil.Value)
            return null;
        return KitchenCatalog.Find(ActiveFoodBuffId);
    }

    public int GetCareerExp(CareerKind kind)
    {
        CareerExp ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        return CareerExp.TryGetValue(kind.ToString(), out var e) ? Math.Max(0, e) : 0;
    }

    public int GetCareerLevel(CareerKind kind) => CareerCatalog.LevelFromExp(GetCareerExp(kind));

    public bool AddCareerExp(CareerKind kind, int amount)
    {
        if (amount <= 0) return false;
        CareerExp ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var beforeLv = GetCareerLevel(kind);
        var key = kind.ToString();
        CareerExp[key] = GetCareerExp(kind) + amount;
        return GetCareerLevel(kind) > beforeLv;
    }

    public bool TryCookIngredients(IReadOnlyList<string> selectedCrops, out DishRecipeDef? cookedDish, out bool isNewRecipe, out string message)
    {
        EnsureGreenhouseSlots();
        DiscoveredRecipes ??= new List<string>();
        DishInventory ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        cookedDish = null;
        isNewRecipe = false;

        if (selectedCrops.Count < 2 || selectedCrops.Count > 3)
        {
            message = "请从原料背包投入 2～3 种作物原料再开火研发哦～";
            return false;
        }

        // Verify inventory has enough count for each selected crop (handles duplicates like coffee+coffee)
        var needed = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in selectedCrops)
            needed[c] = needed.TryGetValue(c, out var cur) ? cur + 1 : 1;

        foreach (var kv in needed)
        {
            if (GetCropCount(kv.Key) < kv.Value)
            {
                var cName = GreenhouseCatalog.Find(kv.Key).Name;
                message = $"原料不足：「{cName}」需要 {kv.Value} 份（当前 {GetCropCount(kv.Key)} 份）";
                return false;
            }
        }

        foreach (var kv in needed)
            ConsumeCrop(kv.Key, kv.Value);

        var matched = KitchenCatalog.MatchIngredients(selectedCrops);
        cookedDish = matched ?? KitchenCatalog.ExperimentalStew;
        if (matched is not null && !DiscoveredRecipes.Contains(matched.Id, StringComparer.OrdinalIgnoreCase))
        {
            DiscoveredRecipes.Add(matched.Id);
            isNewRecipe = true;
        }

        DishInventory[cookedDish.Id] = GetDishCount(cookedDish.Id) + 1;
        TotalDishesCooked++;
        AddBond(isNewRecipe ? 6 : 2);
        AddCareerExp(CareerKind.Barista, isNewRecipe ? 15 : 8);

        message = isNewRecipe
            ? $"研发大成功！解锁新食谱「{cookedDish.Name}」并出锅 1 份（{cookedDish.BuffSummary}）"
            : $"香气四溢！烹制出 1 份「{cookedDish.Name}」（库存 {DishInventory[cookedDish.Id]} 份）";
        return true;
    }

    public bool TryEatDish(string dishId, DateTime now, out bool wasFavorite, out string message)
    {
        wasFavorite = false;
        DishInventory ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        if (GetDishCount(dishId) <= 0)
        {
            message = "成品袋里还没有这道料理哦，先去料理台做一份吧～";
            return false;
        }

        var dish = KitchenCatalog.Find(dishId);
        if (DishInventory[dish.Id] <= 1) DishInventory.Remove(dish.Id);
        else DishInventory[dish.Id]--;

        var fav = KitchenCatalog.GetDailyFavoriteDish(now);
        wasFavorite = string.Equals(fav.Id, dish.Id, StringComparison.OrdinalIgnoreCase);
        var mult = wasFavorite ? 1.35 : 1.0;

        Hunger = Math.Min(100, Hunger + dish.HungerGain * mult);
        Mood = Math.Min(100, Mood + dish.MoodGain * mult);
        Health = Math.Min(100, Health + dish.HealthGain * mult);
        ActiveFoodBuffId = dish.Id;
        ActiveFoodBuffUntil = now.AddMinutes(dish.BuffMinutes);
        AddBond(wasFavorite ? 10 : 5);
        LastInteraction = now;

        message = wasFavorite
            ? $"哇是今天的本命最爱「{dish.Name}」！亲密翻倍 · 激活【{dish.BuffTag}】({dish.BuffSummary})"
            : $"大口吃掉了「{dish.Name}」！激活【{dish.BuffTag}】({dish.BuffSummary})";
        return true;
    }

    public void EnsureDailyOrders(DateTime now)
    {
        DailyOrders ??= new List<DailyOrderState>();
        var today = now.ToString("yyyy-MM-dd");
        if (DailyOrdersDate == today && DailyOrders.Count == 3) return;

        DailyOrdersDate = today;
        var seed = Math.Abs(now.Year * 401 + now.Month * 37 + now.Day);
        var dishRec = KitchenCatalog.Recipes[seed % KitchenCatalog.Recipes.Length];
        DailyOrders = new List<DailyOrderState>
        {
            new()
            {
                Id = "ord_dish",
                Title = $"交付 1 份「{dishRec.Name}」",
                Kind = "dish",
                TargetId = dishRec.Id,
                TargetCount = 1,
                CoinReward = 65,
                CareerExpReward = 35
            },
            new()
            {
                Id = "ord_work",
                Title = "今日打工赚取 12 枚金币",
                Kind = "work_coins",
                TargetId = "work",
                TargetCount = 12,
                CoinReward = 45,
                CareerExpReward = 30
            },
            new()
            {
                Id = "ord_harvest",
                Title = "在像素温室收获 1 次作物",
                Kind = "harvest",
                TargetId = "any",
                TargetCount = 1,
                CoinReward = 40,
                CareerExpReward = 25
            }
        };
    }

    public void RecordOrderProgress(string kind, int delta = 1)
    {
        EnsureDailyOrders(DateTime.Now);
        foreach (var o in DailyOrders)
        {
            if (o.Claimed || !string.Equals(o.Kind, kind, StringComparison.OrdinalIgnoreCase)) continue;
            o.Progress = Math.Min(o.TargetCount, o.Progress + Math.Max(1, delta));
        }
    }

    public bool TryClaimDailyOrder(string orderId, out string message)
    {
        EnsureDailyOrders(DateTime.Now);
        var order = DailyOrders.FirstOrDefault(o => string.Equals(o.Id, orderId, StringComparison.OrdinalIgnoreCase));
        if (order is null) { message = "未找到该悬赏委托"; return false; }
        if (order.Claimed) { message = "该悬赏委托已领取过啦～"; return false; }

        if (order.Kind == "dish")
        {
            if (GetDishCount(order.TargetId) < order.TargetCount)
            {
                var dName = KitchenCatalog.Find(order.TargetId).Name;
                message = $"还没有准备好「{dName}」哦，先去像素厨房烹制 1 份再来交单吧！";
                return false;
            }
            if (DishInventory[order.TargetId] <= order.TargetCount) DishInventory.Remove(order.TargetId);
            else DishInventory[order.TargetId] -= order.TargetCount;
            order.Progress = order.TargetCount;
        }
        else if (order.Progress < order.TargetCount)
        {
            message = $"委托进度未完成（{order.Progress}/{order.TargetCount}）";
            return false;
        }

        order.Claimed = true;
        DailyOrdersCompletedTotal++;
        EarnCoins(order.CoinReward);
        AddBond(6);
        var lvUp = AddCareerExp(ActiveCareer, order.CareerExpReward);
        var careerName = CareerCatalog.Find(ActiveCareer).Name;
        message = $"完成悬赏「{order.Title}」！获得 +{order.CoinReward} 币 · 「{careerName}」经验 +{order.CareerExpReward}" + (lvUp ? $"（职业晋升 Lv.{GetCareerLevel(ActiveCareer)}！）" : "");
        return true;
    }

    // ==================== v0.60.0 像素邻里社交网与信箱方法 ====================

    public VisitorBondState GetOrCreateVisitorBond(string visitorId)
    {
        VisitorBonds ??= new List<VisitorBondState>();
        var def = VisitorCatalog.Find(visitorId);
        var state = VisitorBonds.FirstOrDefault(v => string.Equals(v.VisitorId, def.Id, StringComparison.OrdinalIgnoreCase));
        if (state is null)
        {
            state = new VisitorBondState { VisitorId = def.Id };
            VisitorBonds.Add(state);
        }
        return state;
    }

    public int GetVisitorLevel(string visitorId) =>
        VisitorCatalog.LevelFromAffinity(GetOrCreateVisitorBond(visitorId).Affinity);

    public int GetUnreadMailboxCount() =>
        MailboxLetters is null ? 0 : MailboxLetters.Count(l => !l.Read || (l.GiftCoins > 0 && !l.GiftClaimed));

    public void RecordVisitorArrival(string visitorId)
    {
        var bond = GetOrCreateVisitorBond(visitorId);
        bond.VisitCount++;
        bond.LastVisitAt = DateTime.Now;
        TotalVisitorVisits++;
    }

    public (bool LeveledUp, MailboxLetter? NewLetter) AddVisitorAffinity(string visitorId, int delta)
    {
        if (delta <= 0) return (false, null);
        MailboxLetters ??= new List<MailboxLetter>();
        var def = VisitorCatalog.Find(visitorId);
        var bond = GetOrCreateVisitorBond(def.Id);
        var prevLv = VisitorCatalog.LevelFromAffinity(bond.Affinity);
        bond.Affinity += delta;
        var nextLv = VisitorCatalog.LevelFromAffinity(bond.Affinity);
        var leveled = nextLv > prevLv;

        MailboxLetter? sent = null;
        while (bond.HighestLetterLevelSent < nextLv - 1 && bond.HighestLetterLevelSent < def.StoryLetters.Length)
        {
            var idx = bond.HighestLetterLevelSent;
            bond.HighestLetterLevelSent++;
            var letter = new MailboxLetter
            {
                SenderName = $"{def.Name}（{def.Species}）",
                Title = $"来自 {def.Name} 的羁绊来信 · 第 {idx + 1} 篇",
                Body = def.StoryLetters[idx],
                SentAt = DateTime.Now,
                GiftCoins = 20 + idx * 10
            };
            MailboxLetters.Insert(0, letter);
            if (MailboxLetters.Count > 30) MailboxLetters.RemoveRange(30, MailboxLetters.Count - 30);
            sent = letter;
        }
        return (leveled, sent);
    }

    public bool TryServeDishToVisitor(string visitorId, string dishId, out string message)
    {
        if (GetDishCount(dishId) <= 0)
        {
            message = "成品料理袋里没有这道菜哦，先去小厨房做一份吧～";
            return false;
        }

        var vDef = VisitorCatalog.Find(visitorId);
        var dDef = KitchenCatalog.Find(dishId);
        if (DishInventory[dDef.Id] <= 1) DishInventory.Remove(dDef.Id);
        else DishInventory[dDef.Id]--;

        var isFav = string.Equals(vDef.FavoriteDishId, dDef.Id, StringComparison.OrdinalIgnoreCase);
        var gain = isFav ? 28 : 12;
        var (lvUp, letter) = AddVisitorAffinity(vDef.Id, gain);
        Mood = Math.Min(100, Mood + (isFav ? 8 : 4));
        AddBond(isFav ? 5 : 2);

        message = isFav
            ? $"哇！{vDef.Name} 最爱的「{dDef.Name}」！好感 +{gain}！" + (lvUp ? $"（羁绊升级 Lv.{GetVisitorLevel(vDef.Id)}！）" : "") + (letter is not null ? " 信箱收到新来信！" : "")
            : $"{vDef.Name} 开心地品尝了「{dDef.Name}」（好感 +{gain}）" + (lvUp ? $" · 升级 Lv.{GetVisitorLevel(vDef.Id)}！" : "");
        return true;
    }

    public bool TryClaimMailboxLetter(string letterId, out string message)
    {
        MailboxLetters ??= new List<MailboxLetter>();
        var letter = MailboxLetters.FirstOrDefault(l => string.Equals(l.Id, letterId, StringComparison.OrdinalIgnoreCase));
        if (letter is null) { message = "未找到该信件"; return false; }
        letter.Read = true;
        if (letter.GiftCoins > 0 && !letter.GiftClaimed)
        {
            letter.GiftClaimed = true;
            EarnCoins(letter.GiftCoins);
            AddBond(3);
            message = $"拆阅了「{letter.Title}」，领取邻里附赠 +{letter.GiftCoins} 币！";
            return true;
        }
        message = $"已阅读「{letter.Title}」";
        return true;
    }

    // ==================== v0.70.0 三卡带街机纪录与像素扭蛋机 ====================

    public bool RecordArcadeScore(string cartId, int score)
    {
        ArcadeHighScores ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var prev = ArcadeHighScores.TryGetValue(cartId, out var cur) ? cur : 0;
        if (score > prev)
        {
            ArcadeHighScores[cartId] = score;
            return true;
        }
        return false;
    }

    public bool TryPullGacha(out GachaPrizeDef? prize, out bool isNew, out string message)
    {
        prize = null;
        isNew = false;
        UnlockedGachaPrizes ??= new List<string>();

        if (ArcadeTickets < ArcadeAndGachaCatalog.GachaTicketCost)
        {
            message = $"街机奖券不够啦（需要 {ArcadeAndGachaCatalog.GachaTicketCost} 张，当前 {ArcadeTickets} 张），去玩复古街机攒奖券吧～";
            return false;
        }

        ArcadeTickets -= ArcadeAndGachaCatalog.GachaTicketCost;
        var unowned = ArcadeAndGachaCatalog.GachaPrizes
            .Where(p => !UnlockedGachaPrizes.Contains(p.ItemId, StringComparer.OrdinalIgnoreCase))
            .ToList();

        if (unowned.Count > 0 && Random.Shared.NextDouble() < 0.85)
        {
            prize = unowned[Random.Shared.Next(unowned.Count)];
            UnlockedGachaPrizes.Add(prize.ItemId);
            isNew = true;
            AddBond(6);
            message = $"咔嗒——扭出全新 [{prize.Rarity}] 像素盲盒「{prize.Name}」！已解锁，可在小窝仓库摆在桌上哦！";
            return true;
        }

        prize = ArcadeAndGachaCatalog.GachaPrizes[Random.Shared.Next(ArcadeAndGachaCatalog.GachaPrizes.Length)];
        if (!UnlockedGachaPrizes.Contains(prize.ItemId, StringComparer.OrdinalIgnoreCase))
        {
            UnlockedGachaPrizes.Add(prize.ItemId);
            isNew = true;
            AddBond(6);
            message = $"咔嗒——扭出全新 [{prize.Rarity}] 像素盲盒「{prize.Name}」！快去仓库摆进小窝吧！";
            return true;
        }

        EarnCoins(25);
        AddBond(4);
        message = $"扭出重复盲盒「{prize.Name}」，已自动折算为 +25 金币 · +4 亲密！";
        return true;
    }

    // ==================== v0.90.0 成就陈列馆与节日庆典礼盒 ====================

    public bool TryClaimAchievement(string achId, RoomLayout? room, out string message)
    {
        ClaimedAchievements ??= new List<string>();
        var def = AchievementCatalog.All.FirstOrDefault(a => string.Equals(a.Id, achId, StringComparison.OrdinalIgnoreCase));
        if (def is null) { message = "未找到该成就"; return false; }
        if (ClaimedAchievements.Contains(def.Id, StringComparer.OrdinalIgnoreCase)) { message = "该成就奖励已领取过啦"; return false; }
        if (!def.IsUnlocked(this, room)) { message = $"尚未达成成就「{def.Title}」"; return false; }

        ClaimedAchievements.Add(def.Id);
        EarnCoins(def.CoinReward);
        AddBond(def.BondReward);
        message = $"解锁成就「{def.Title}」！领取 +{def.CoinReward} 币 · +{def.BondReward} 亲密！";
        return true;
    }

    public int ClaimAllUnlockedAchievements(RoomLayout? room, out int totalCoins)
    {
        ClaimedAchievements ??= new List<string>();
        totalCoins = 0;
        var count = 0;
        foreach (var def in AchievementCatalog.All)
        {
            if (def.IsUnlocked(this, room) && !ClaimedAchievements.Contains(def.Id, StringComparer.OrdinalIgnoreCase))
            {
                ClaimedAchievements.Add(def.Id);
                EarnCoins(def.CoinReward);
                AddBond(def.BondReward);
                totalCoins += def.CoinReward;
                count++;
            }
        }
        return count;
    }

    public bool TryClaimFestivalGift(FestivalDef fest, RoomLayout? room, out string message)
    {
        ClaimedFestivalGifts ??= new List<string>();
        if (ClaimedFestivalGifts.Contains(fest.Id, StringComparer.OrdinalIgnoreCase))
        {
            message = $"「{fest.Name}」限定礼盒已经领取过啦！";
            return false;
        }
        ClaimedFestivalGifts.Add(fest.Id);
        EarnCoins(fest.GiftCoins);
        ArcadeTickets += fest.GiftTickets;
        AddBond(15);
        if (room is not null && !string.IsNullOrEmpty(fest.GiftFurnitureId)
            && !room.OwnedFurniture.Contains(fest.GiftFurnitureId, StringComparer.OrdinalIgnoreCase))
        {
            room.OwnedFurniture.Add(fest.GiftFurnitureId);
        }
        message = $"领取「{fest.Name}」限定礼盒成功！获得 +{fest.GiftCoins} 币 · +{fest.GiftTickets} 街机奖券 · 免费解锁节日挂饰！";
        return true;
    }

    public void RecordHabitMinute(string? foregroundProc, bool isMusicDancing)
    {
        EnsureDailyJournal(DateTime.Now);
        TodayStayMinutes++;
        if (isMusicDancing) MusicMinutesTotal++;
        if (string.IsNullOrWhiteSpace(foregroundProc)) return;

        var p = foregroundProc.ToLowerInvariant();
        if (p.Contains("code") || p.Contains("devenv") || p.Contains("rider") || p.Contains("idea") || p.Contains("pycharm") || p.Contains("cursor") || p.Contains("terminal") || p.Contains("wt"))
            CodingMinutesTotal++;
        else if (p.Contains("winword") || p.Contains("excel") || p.Contains("powerpnt") || p.Contains("notion") || p.Contains("obsidian") || p.Contains("wps") || p.Contains("acrobat") || p.Contains("chrome") || p.Contains("msedge"))
            ReadingMinutesTotal++;
    }

    public List<string> GetUnlockedHabitTitles()
    {
        var list = new List<string> { "元气陪伴官" };
        if (CodingMinutesTotal >= 10 || TotalKeystrokes >= 500) list.Add("全栈奶娃");
        if (PomodorosCompleted >= 2 || FocusPlantHarvests >= 1) list.Add("卷王小黄");
        if (MusicMinutesTotal >= 5) list.Add("桌面 DJ");
        if (BestBallCombo >= 5) list.Add("顶球大师");
        if (CollectedSouvenirs.Count >= 4 || ExpeditionsCompleted >= 3) list.Add("环球探险家");
        if (WorkMinutesTotal >= 30 || TotalCoinsEarned >= 200) list.Add("资深打工人");
        if (ReadingMinutesTotal >= 15) list.Add("摸鱼学霸");
        return list;
    }

    public string GetPrimaryHabitTitle()
    {
        if (BestBallCombo >= 8) return "顶球大师";
        if (CodingMinutesTotal >= 15 || TotalKeystrokes >= 1000) return "全栈奶娃";
        if (PomodorosCompleted >= 3 || FocusPlantHarvests >= 1) return "卷王小黄";
        if (CollectedSouvenirs.Count >= 6) return "环球探险家";
        if (MusicMinutesTotal >= 8) return "桌面 DJ";
        if (WorkMinutesTotal >= 40) return "资深打工人";
        var all = GetUnlockedHabitTitles();
        return all[^1];
    }

    public string BuildDailyJournalNote()
    {
        if (TodayKeystrokes >= 1000) return $"今天一起敲了 {TodayKeystrokes} 下键盘，手速拉满！记得多喝温水放松手腕哦～";
        if (TodayFocusMinutes >= 25) return $"今天陪你专注了 {TodayFocusMinutes} 分钟，脚边的小盆栽都长高啦，超厉害！";
        if (TodayExpeditions >= 1) return $"今天穿过像素门探险了 {TodayExpeditions} 次，带回来的纪念品可以摆到工位桌上哦～";
        if (TodayBallBestCombo >= 3) return $"今天顶球最高连击达到 {TodayBallBestCombo} 次！明天继续刷新纪录吧～";
        if (TodayWorkCoins >= 10) return $"今天认真打工赚到了 {TodayWorkCoins} 枚金币，离解锁新工位主题又近一步啦！";
        return $"已经连续陪伴你 {Math.Max(1, StreakDays)} 天啦，不管加班还是摸鱼，我都会乖乖待在桌角陪着你～";
    }

    public void Save()
    {
        try
        {
            SaveBackupManager.WriteAtomicWithRollingBackup(FilePath, JsonSerializer.Serialize(this, JsonOptions));
        }
        catch { }
    }

    public static PetStats Load()
    {
        try
        {
            var stats = SaveBackupManager.LoadJsonWithBackupFallback<PetStats>(FilePath, JsonOptions, out _);
            if (stats is null) return new PetStats();

            stats.Hunger = Math.Clamp(stats.Hunger, 0, 100);
            stats.Mood = Math.Clamp(stats.Mood, 0, 100);
            stats.Health = Math.Clamp(stats.Health, 0, 100);
            stats.Coins = Math.Max(0, stats.Coins);
            stats.OwnedAccessories ??= new List<string>();
            stats.CollectedSouvenirs ??= new List<string>();
            stats.Postcards ??= new List<TravelPostcard>();
            stats.Reminders ??= new List<PetReminder>();
            stats.OwnedDeskThemes ??= new List<string>();
            if (!stats.IsDeskThemeUnlocked(stats.ActiveDeskTheme)) stats.ActiveDeskTheme = "wood";
            stats.DeskOrnamentLeft ??= string.Empty;
            stats.DeskOrnamentRight ??= string.Empty;
            stats.ExpeditionPackId ??= "none";
            stats.PendingEncounterId ??= string.Empty;
            stats.FocusPlantStage = Math.Clamp(stats.FocusPlantStage, 0, 3);
            stats.EnsureGreenhouseSlots();
            stats.RegionProgress ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            stats.OwnedExpeditionGear ??= new List<string>();
            stats.UnlockedHiddenFurniture ??= new List<string>();
            stats.ActiveExpeditionGear ??= "none";
            stats.ActiveExpeditionRegion ??= "coast";
            stats.PendingTelegramId ??= string.Empty;
            stats.DiscoveredRecipes ??= new List<string>();
            stats.DishInventory ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            stats.CareerExp ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            stats.DailyOrders ??= new List<DailyOrderState>();
            stats.ActiveFoodBuffId ??= string.Empty;
            stats.VisitorBonds ??= new List<VisitorBondState>();
            stats.MailboxLetters ??= new List<MailboxLetter>();
            stats.ArcadeTickets = Math.Max(0, stats.ArcadeTickets);
            stats.ArcadeHighScores ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            stats.UnlockedGachaPrizes ??= new List<string>();
            stats.DesktopStickyNote ??= string.Empty;
            stats.UserNickname ??= string.Empty;
            stats.MemoryFacts ??= new List<string>();
            stats.ClaimedAchievements ??= new List<string>();
            stats.ClaimedFestivalGifts ??= new List<string>();
            stats.Farm ??= new FarmState();
            stats.Farm.EnsureInitialized();

            // Auto-detect existing beta saves -> skip v1.0 onboarding & award Pioneer Badge!
            if (!stats.OnboardingCompleted
                && (stats.Interactions > 0 || stats.FilesCleaned > 0 || stats.StreakDays > 1 || stats.TotalCoinsEarned > 0))
            {
                stats.OnboardingCompleted = true;
                stats.PioneerBadgeUnlocked = true;
            }

            if (!stats.IsAccessoryUnlocked(stats.ActiveAccessory)) stats.ActiveAccessory = "none";
            return stats;
        }
        catch { return new PetStats(); }
    }
}
