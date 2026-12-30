using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DeskPet;

internal enum RoomLayer { Wall, Rug, Floor, Surface }

internal sealed record RoomTierDef(
    int Tier, string Name, int Width, int Height, int FloorTopY, int MaxItems, int Price, string Description);

internal sealed record RoomThemeDef(
    string Id, string Name, int Price, string Description);

internal sealed record RoomItemDef(
    string Id,
    string Name,
    RoomLayer Layer,
    int Width,
    int Height,
    int Price,
    string AssetRelPath,
    string Category,
    string Description,
    bool CanFlip = true,
    bool Unique = false,
    bool HasSurface = false,
    int SurfaceOffsetY = 0,
    int SurfacePadLeft = 4,
    int SurfacePadRight = 4,
    int CozyPoints = 4);

internal sealed class PlacedRoomItem
{
    public string Uid { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string ItemId { get; set; } = string.Empty;
    public double X { get; set; }
    public double Y { get; set; }
    public bool Flipped { get; set; }
    public bool LightOn { get; set; } = true;
    public int ZOrderOffset { get; set; }
    public int Floor { get; set; } = 1;

    public PlacedRoomItem Clone() => new()
    {
        Uid = Uid,
        ItemId = ItemId,
        X = X,
        Y = Y,
        Flipped = Flipped,
        LightOn = LightOn,
        ZOrderOffset = ZOrderOffset,
        Floor = Math.Clamp(Floor, 1, RoomCatalog.MaxFloors)
    };
}

internal sealed class RoomPreset
{
    public int Slot { get; set; }
    public string Name { get; set; } = string.Empty;
    public string WallThemeId { get; set; } = "wood";
    public string FloorThemeId { get; set; } = "wood";
    public List<PlacedRoomItem> Items { get; set; } = new();
    public DateTime SavedAt { get; set; } = DateTime.MinValue;

    [JsonIgnore] public bool HasSavedData => SavedAt != DateTime.MinValue && Items.Count > 0;
}

internal sealed record RoomLayoutSnapshot(
    string ThemeId,
    string WallThemeId,
    string FloorThemeId,
    List<PlacedRoomItem> Items);

internal sealed record RoomCozySummary(
    int Score,
    int Level,
    string Title,
    double WorkCoinBonusRate,
    double SleepHealthPerMin,
    int DisplayedSouvenirs,
    double ExpeditionRareBoost,
    int ExpeditionBonusCoins);

internal static class RoomCatalog
{
    public const int MaxFloors = 3;
    public static readonly int[] FloorBuildPrices = { 0, 260, 420 };
    public static readonly string[] FloorLabels = { "1F", "2F", "3F" };
    public static readonly string[] FloorTitles = { "一楼客厅卧室", "二楼自由阁楼", "三楼星空顶层" };

    public static readonly RoomTierDef[] Tiers =
    {
        new(1, "标准小窝", 440, 276, 170, 24, 0,   "440×276 · 温馨起步，容纳床、工位与基础装饰"),
        new(2, "宽敞大单间", 560, 276, 170, 34, 180, "560×276 · 横向扩建 +120px，轻松划分睡眠与休闲区"),
        new(3, "豪华像素大平层", 680, 296, 190, 46, 320, "680×296 · 大空间平层，打造卧室+工位+街机电玩厅"),
        new(4, "全景像素大豪宅", 840, 310, 190, 64, 480, "840×310 · 满级全景宽幅豪宅，彻底释放左右视野与摆放上限")
    };

    public static readonly RoomThemeDef[] Themes =
    {
        new("wood",  "原木暖居",   0,   "默认主题 · 奶油条纹壁纸 + 温暖橡木地板"),
        new("cyber", "赛博电竞屋", 95,  "暗夜科技网格墙 + 青粉霓虹灯带 + 电竞地板"),
        new("cafe",  "复古咖啡阁楼", 115, "复古砖纹墙面 + 祖母绿护墙板 + 胡桃木地板")
    };

    public static readonly RoomItemDef[] Furniture =
    {
        // --- Core Functional Ecosystem Furniture (Free & Owned) ---
        new("room_door",       "原木入户门",     RoomLayer.Wall,   60, 108, 0,   "room/extra/furn_room_door.png",    "wall",      "通往户外菜园、清溪湖与村口杂货铺的木门，也是邻里敲门来访的入口", CanFlip: false, Unique: true, CozyPoints: 6),
        new("bed",             "温馨小木床",     RoomLayer.Floor, 174, 102, 0,   "props/sleep_bed_back.png",         "furniture", "点击钻被窝睡觉恢复健康", CanFlip: false, Unique: true, CozyPoints: 8),
        new("work_desk",       "打工电脑工位",   RoomLayer.Floor, 174, 144, 0,   "props/work_desk_0.png",            "furniture", "点击直接在房间内坐下打工赚金币 · 桌面可放摆件", CanFlip: false, Unique: true, HasSurface: true, SurfaceOffsetY: 70, SurfacePadLeft: 46, SurfacePadRight: 8, CozyPoints: 8),
        new("weather_window",  "昼夜天气小窗",   RoomLayer.Wall,   74,  56, 0,   "props/window/win_day_clear_0.png", "wall",      "实时同步昼夜与实况天气，拖到哪光晕就跟到哪", CanFlip: false, Unique: true, CozyPoints: 8),
        new("adventure_board", "探险地图软木板", RoomLayer.Wall,   54,  42, 0,   "room/furn_adventure_board.png",    "wall",      "点击直接打开探险面板，房间与冒险无缝互联", CanFlip: false, Unique: true, CozyPoints: 7),
        new("focus_lamp",      "复古绿聚光台灯", RoomLayer.Floor,  56,  98, 0,   "props/focus_lamp.png",             "furniture", "番茄钟暖光聚光灯，点击可手动开关灯光", CanFlip: true,  Unique: true, CozyPoints: 6),
        new("focus_plant",     "番茄钟小盆栽",   RoomLayer.Floor,  34,  42, 0,   "props/plant_2.png",                "furniture", "同步番茄钟成长阶段，成熟后点击采摘果实", CanFlip: false, Unique: true, CozyPoints: 6),

        // --- Free Starter Decor ---
        new("painting",        "星空小挂画",     RoomLayer.Wall,   36,  34, 0,   "room/furn_painting.png",           "wall",      "初始赠送 · 治愈像素风景挂画", CozyPoints: 4),
        new("clock",           "圆木像素挂钟",   RoomLayer.Wall,   30,  30, 0,   "room/furn_clock.png",              "wall",      "初始赠送 · 点击报时并提醒距 23 点入睡倒计时", CanFlip: false, Unique: true, CozyPoints: 4),
        new("fairy_lights",    "暖光彩灯串",     RoomLayer.Wall,  164,  22, 0,   "room/furn_fairy_lights.png",       "wall",      "初始赠送 · 挂在墙顶的氛围串灯，点击可开关", CozyPoints: 5),
        new("wall_shelf",      "壁挂原木书架",   RoomLayer.Wall,   64,  26, 0,   "room/furn_wall_shelf.png",         "wall",      "初始赠送 · 台面可吸附摆放 2 件探险纪念品", HasSurface: true, SurfaceOffsetY: 9, SurfacePadLeft: 4, SurfacePadRight: 4, CozyPoints: 5),
        new("nightstand",      "床头小木柜",     RoomLayer.Floor,  64,  66, 0,   "room/furn_nightstand.png",         "furniture", "初始赠送 · 加大宽敞实木柜，顶面可并排摆放 2 件纪念品", HasSurface: true, SurfaceOffsetY: 7, SurfacePadLeft: 5, SurfacePadRight: 5, CozyPoints: 6),
        new("rug",             "编织流苏地毯",   RoomLayer.Rug,   164,  34, 0,   "room/furn_rug.png",                "wall",      "初始赠送 · 暖色编织地毯，垫在家具下方", CozyPoints: 5),

        // --- Coin-Unlockable Rich Room Furniture ---
        new("hanging_plant",   "垂蔓吊兰绿植",   RoomLayer.Wall,   32,  44, 35,  "room/furn_hanging_plant.png",      "wall",      "墙面垂挂小绿植，给小窝添一抹生机", CozyPoints: 5),
        new("rug_round",       "奶油像素圆地毯", RoomLayer.Rug,   116,  32, 45,  "room/furn_rug_round.png",          "wall",      "软糯奶油圆地毯，适合搭配沙发或豆袋", CozyPoints: 5),
        new("beanbag",         "蜜桃懒人豆袋",   RoomLayer.Floor,  62,  44, 50,  "room/furn_beanbag.png",            "furniture", "点击奶娃开心弹跳，摸鱼放空神器", CozyPoints: 6),
        new("neon_sign",       "像素霓虹招牌",   RoomLayer.Wall,   56,  28, 55,  "room/furn_neon_sign.png",          "wall",      "赛博氛围霓虹灯牌，点击可开关微光", CanFlip: false, CozyPoints: 6),
        new("potted_monstera", "龟背竹大绿植",   RoomLayer.Floor,  44,  72, 55,  "room/furn_potted_monstera.png",    "furniture", "高挑热带龟背竹盆栽，大幅提升小窝格调", CozyPoints: 6),
        new("bookshelf",       "像素满载矮书柜", RoomLayer.Floor,  58,  78, 60,  "room/furn_bookshelf.png",          "furniture", "塞满彩色像素书 · 柜顶台面可摆放纪念品", HasSurface: true, SurfaceOffsetY: 5, SurfacePadLeft: 4, SurfacePadRight: 4, CozyPoints: 7),
        new("coffee_table",    "原木休闲小茶几", RoomLayer.Floor,  88,  40, 65,  "room/furn_coffee_table.png",       "furniture", "宽敞茶几台面 · 可同时吸附展示多件纪念品", HasSurface: true, SurfaceOffsetY: 5, SurfacePadLeft: 6, SurfacePadRight: 6, CozyPoints: 7),
        new("gramophone",      "复古黑胶唱机",   RoomLayer.Floor,  48,  66, 95,  "room/furn_gramophone.png",         "furniture", "点击飘出复古音符与心情加成，音乐党必备", CozyPoints: 9),
        new("sofa",            "双人暖绒小沙发", RoomLayer.Floor, 118,  64, 120, "room/furn_sofa.png",               "furniture", "带小黄抱枕的豪华双人沙发，客厅区核心", CozyPoints: 10),
        new("arcade",          "复古像素街机",   RoomLayer.Floor,  54,  96, 140, "room/furn_arcade.png",             "furniture", "点击游玩一局迷你街机", CanFlip: false, CozyPoints: 12),

        // --- v0.30.0 Microclimate Appliances & Pixel Greenhouse ---
        new("retro_fan",       "复古薄荷小风扇", RoomLayer.Floor,  36,  48, 55,  "room/extra/furn_fan_on_0.png",     "furniture", "微气候家电 · 点击开关，降温 -5°C 并加速薄荷生长", CanFlip: true, CozyPoints: 7),
        new("greenhouse_rack", "像素温室花架",   RoomLayer.Floor,  66,  74, 75,  "room/extra/furn_greenhouse_rack.png", "furniture", "园艺工坊 · 点击打开 3 槽位多品种像素温室与图鉴", CanFlip: false, Unique: true, CozyPoints: 9),
        new("fireplace",       "像素暖心小壁炉", RoomLayer.Floor,  62,  64, 85,  "room/extra/furn_fireplace_on.png", "furniture", "微气候家电 · 点亮升温 +10°C，雪天睡眠回血暴涨，顶面可摆纪念品", CanFlip: false, Unique: true, HasSurface: true, SurfaceOffsetY: 16, SurfacePadLeft: 6, SurfacePadRight: 6, CozyPoints: 10),

        // --- v0.50.0 Pixel Kitchen & Career Studio Furniture ---
        new("kitchen_counter", "像素小厨房料理台", RoomLayer.Floor, 72, 56, 80, "room/extra/furn_kitchen_counter.png", "furniture", "厨房研发 · 点击打开 3 格料理研发台、美食 Buff 与每日高薪悬赏", CanFlip: false, Unique: true, HasSurface: true, SurfaceOffsetY: 22, SurfacePadLeft: 8, SurfacePadRight: 8, CozyPoints: 10),
        new("easel",           "像素插画师画架",   RoomLayer.Floor, 44, 66, 70, "room/extra/furn_easel.png",           "furniture", "职业联动 · 配合「像素插画师」打工周期产出灵感小画奖金", CanFlip: true,  Unique: true, CozyPoints: 8),

        // --- v0.60.0 Neighborhood Social Mailbox ---
        new("mailbox",         "像素邻里红信箱",   RoomLayer.Floor, 36, 54, 0,  "room/extra/furn_mailbox.png",         "furniture", "初始赠送 · 收发 6 位小动物访客的连环剧情来信与礼物金币", CanFlip: true, Unique: true, CozyPoints: 6),

        // --- v0.40.0 Expedition-Exclusive Hidden Furniture (Unlocked via Region Drops, Price = -1) ---
        new("sakura_bonsai",   "樱吹雪像素盆景", RoomLayer.Floor,  44,  48, -1,  "room/extra/furn_sakura_bonsai.png",  "furniture", "探险限定（治愈和风乡）· 激活「和风治愈雅居」套装羁绊", CanFlip: true,  Unique: true, CozyPoints: 12),
        new("star_projector",  "银河星空投影仪", RoomLayer.Floor,  36,  40, -1,  "room/extra/furn_star_projector.png", "furniture", "探险限定（星光秘境）· 激活「银河观星秘室」套装羁绊", CanFlip: false, Unique: true, CozyPoints: 12),
        new("cyber_poster",    "霓虹电玩限定海报", RoomLayer.Wall, 40,  48, -1,  "room/extra/furn_cyber_poster.png",   "wall",      "探险限定（霓虹电玩都市）· 激活「霓虹电玩角」套装羁绊", CanFlip: false, Unique: true, CozyPoints: 11),
        new("lucky_cat",       "像素金福招财猫", RoomLayer.Surface, 32, 36, -1,  "room/extra/furn_lucky_cat.png",      "furniture", "探险限定（海风/都市）· 可摆桌柜台面，激活「海风招财集市」套装", CanFlip: true, Unique: true, CozyPoints: 11),
        new("ship_bottle",     "雾港瓶中帆船",   RoomLayer.Surface, 44, 32, -1,  "room/extra/furn_ship_bottle.png",    "furniture", "探险限定（海风群岛）· 激活「海风招财集市」套装羁绊", CanFlip: true,  Unique: true, CozyPoints: 11),
        new("lantern_scroll",  "和风红日挂轴",   RoomLayer.Wall,   32,  48, -1,  "room/extra/furn_lantern_scroll.png", "wall",      "探险限定（治愈和风乡）· 激活「和风治愈雅居」套装羁绊", CanFlip: false, Unique: true, CozyPoints: 11),

        // --- v0.70.0 Pixel Gacha Machine & 6 Collectible Blindbox Miniatures (Price = -2) ---
        new("gacha_machine",      "像素扭蛋盲盒机", RoomLayer.Floor,   48, 72, 90,  "room/extra/furn_gacha_machine.png", "furniture", "消耗 20 张街机奖券抽取 6 款限定桌面像素盲盒摆件", CanFlip: false, Unique: true, CozyPoints: 10),
        new("gacha_duck",         "像素小黄鸭",     RoomLayer.Surface, 24, 24, -2,  "room/extra/gacha_duck.png",         "furniture", "扭蛋盲盒（普通）· 可吸附摆在任意桌柜台面", CanFlip: true,  Unique: true, CozyPoints: 8),
        new("gacha_robot",        "复古铁皮机器人", RoomLayer.Surface, 24, 24, -2,  "room/extra/gacha_robot.png",        "furniture", "扭蛋盲盒（普通）· 可吸附摆在任意桌柜台面", CanFlip: true,  Unique: true, CozyPoints: 8),
        new("gacha_cactus",       "墨镜酷仙人掌",   RoomLayer.Surface, 24, 24, -2,  "room/extra/gacha_cactus.png",       "furniture", "扭蛋盲盒（稀有）· 可吸附摆在任意桌柜台面", CanFlip: true,  Unique: true, CozyPoints: 9),
        new("gacha_dino",         "像素小霸王龙",   RoomLayer.Surface, 24, 24, -2,  "room/extra/gacha_dino.png",         "furniture", "扭蛋盲盒（稀有）· 可吸附摆在任意桌柜台面", CanFlip: true,  Unique: true, CozyPoints: 9),
        new("gacha_ufo",          "微型外星飞碟",   RoomLayer.Surface, 24, 24, -2,  "room/extra/gacha_ufo.png",          "furniture", "扭蛋盲盒（超稀有）· 可吸附摆在任意桌柜台面", CanFlip: true,  Unique: true, CozyPoints: 10),
        new("gacha_crystal_ball", "星占魔导水晶球", RoomLayer.Surface, 24, 24, -2,  "room/extra/gacha_crystal_ball.png", "furniture", "扭蛋盲盒（传说）· 可吸附摆在任意桌柜台面", CanFlip: false, Unique: true, CozyPoints: 12),

        // --- v0.90.0 DIY Custom Pixel Art Frame, Achievement Trophy Cabinet & New Year Lantern ---
        new("diy_frame",          "DIY 像素画框",   RoomLayer.Wall,    44, 36, 0,   "room/extra/furn_diy_frame.png",     "wall",      "免费创作挂框 · 点击或进成就馆可导入任意图片像素化展示", CanFlip: false, Unique: true, CozyPoints: 8),
        new("trophy_shelf",       "成就荣耀陈列柜", RoomLayer.Floor,   44, 56, 65,  "room/extra/furn_trophy_shelf.png",  "furniture", "点击打开 24 项成就陈列馆、节日礼盒与小窝分享码", CanFlip: false, Unique: true, CozyPoints: 10),
        new("newyear_lantern",    "2027 元旦福灯",  RoomLayer.Wall,    32, 48, 38,  "room/extra/furn_newyear_lantern.png","wall",     "元旦限定喜庆福灯，可于节日礼盒中解锁", CanFlip: false, Unique: true, CozyPoints: 10),
        new("stairs",             "上行原木楼梯",   RoomLayer.Floor,  116, 140, 0,  "room/extra/furn_stairs.png",        "furniture", "贴墙原木楼梯，点击通往上一层", CanFlip: false, Unique: false, CozyPoints: 8),
        new("stairs_down",        "下行楼梯井",     RoomLayer.Floor,  108,  72, 0,  "room/extra/furn_stairs_down.png",   "furniture", "嵌入式护栏楼梯井，点击返回下一层", CanFlip: false, Unique: false, CozyPoints: 8),

        // --- v0.95.0 + v0.97.5 Unified 2x Retro Pixel Interior Kitchen Furniture (4 pieces matching room pixel grid!) ---
        new("kitchen_prep_island", "实木备菜切菜岛台", RoomLayer.Floor, 92, 68, 85,  "kitchen_v2/furn_prep_island.png", "furniture", "备菜砧板岛台，点击在小窝切配鲜蔬", CanFlip: true,  Unique: true, CozyPoints: 7),
        new("kitchen_wok_stove",   "中式双灶爆炒灶台", RoomLayer.Floor, 96, 78, 0,   "kitchen_v2/furn_wok_stove.png",   "furniture", "中式双灶灶台，摆进小窝点击即可下厨烹饪", CanFlip: true,  Unique: true, CozyPoints: 10),
        new("kitchen_fridge",      "像素双门保鲜冰箱", RoomLayer.Floor, 60, 98, 110, "kitchen_v2/furn_fridge.png",      "furniture", "复古双门保鲜冰箱，点击查看鲜蔬与活鱼", CanFlip: true,  Unique: true, CozyPoints: 9),
        new("kitchen_fish_grill",  "炭火鲜鱼烤炉台",   RoomLayer.Floor, 94, 72, 145, "kitchen_v2/furn_fish_grill.png",  "furniture", "红砖炭火烤鱼与砂锅台，点击烹制鲜鱼炙烤与浓汤", CanFlip: true,  Unique: true, CozyPoints: 12)
    };

    public static RoomTierDef GetTier(int tier) =>
        Tiers[Math.Clamp(tier - 1, 0, Tiers.Length - 1)];

    public static RoomThemeDef GetTheme(string? id)
    {
        foreach (var t in Themes)
            if (string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase)) return t;
        return Themes[0];
    }

    public static bool IsSouvenirItemId(string? itemId, out string souvenirId)
    {
        if (!string.IsNullOrEmpty(itemId) && itemId.StartsWith("souv_", StringComparison.OrdinalIgnoreCase))
        {
            souvenirId = itemId[5..];
            return true;
        }
        souvenirId = string.Empty;
        return false;
    }

    public static RoomItemDef? FindItem(string? itemId)
    {
        if (string.IsNullOrWhiteSpace(itemId)) return null;
        foreach (var f in Furniture)
            if (string.Equals(f.Id, itemId, StringComparison.OrdinalIgnoreCase)) return f;

        if (IsSouvenirItemId(itemId, out var souvId))
        {
            var souv = SouvenirCatalog.All.FirstOrDefault(s => string.Equals(s.Id, souvId, StringComparison.OrdinalIgnoreCase));
            if (souv is not null)
            {
                return new RoomItemDef(
                    $"souv_{souv.Id}",
                    souv.Name,
                    RoomLayer.Surface,
                    22, 22, 0,
                    $"souvenirs/{souv.IconFile}",
                    "souvenir",
                    $"探险纪念品（{souv.Place}）· 摆出后提升下次探险稀有掉率",
                    CanFlip: true,
                    Unique: true,
                    CozyPoints: 5);
            }
        }
        return null;
    }
}

internal sealed class RoomLayout
{
    private static string Folder => App.DataFolder;

    private static string FilePath => Path.Combine(Folder, "room.json");
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public int Tier { get; set; } = 1;
    public int UnlockedFloors { get; set; } = 1;
    public int CurrentFloor { get; set; } = 1;
    public string ThemeId { get; set; } = "wood";
    public string? WallThemeId { get; set; }
    public string? FloorThemeId { get; set; }
    public Dictionary<int, string> FloorWallThemes { get; set; } = new();
    public Dictionary<int, string> FloorFloorThemes { get; set; } = new();
    public double? WindowLeft { get; set; }
    public double? WindowTop { get; set; }

    public List<string> OwnedThemes { get; set; } = new() { "wood" };
    public List<string> OwnedFurniture { get; set; } = new();
    public List<PlacedRoomItem> PlacedItems { get; set; } = new();
    public List<RoomPreset> Presets { get; set; } = new();

    public static readonly string[] DefaultPresetNames =
    {
        "温馨卧室方案",
        "电竞工作室方案",
        "复古休闲阁楼"
    };

    [JsonIgnore] public bool HasWindowPosition => WindowLeft.HasValue && WindowTop.HasValue;

    [JsonIgnore]
    public string EffectiveWallThemeId =>
        !string.IsNullOrWhiteSpace(WallThemeId) && IsThemeUnlocked(WallThemeId)
            ? RoomCatalog.GetTheme(WallThemeId).Id
            : (IsThemeUnlocked(ThemeId) ? RoomCatalog.GetTheme(ThemeId).Id : "wood");

    [JsonIgnore]
    public string EffectiveFloorThemeId =>
        !string.IsNullOrWhiteSpace(FloorThemeId) && IsThemeUnlocked(FloorThemeId)
            ? RoomCatalog.GetTheme(FloorThemeId).Id
            : (IsThemeUnlocked(ThemeId) ? RoomCatalog.GetTheme(ThemeId).Id : "wood");

    public string GetEffectiveWallTheme(int floor)
    {
        var f = Math.Clamp(floor, 1, RoomCatalog.MaxFloors);
        if (FloorWallThemes is not null && FloorWallThemes.TryGetValue(f, out var tid) && IsThemeUnlocked(tid))
            return RoomCatalog.GetTheme(tid).Id;
        return EffectiveWallThemeId;
    }

    public string GetEffectiveFloorTheme(int floor)
    {
        var f = Math.Clamp(floor, 1, RoomCatalog.MaxFloors);
        if (FloorFloorThemes is not null && FloorFloorThemes.TryGetValue(f, out var tid) && IsThemeUnlocked(tid))
            return RoomCatalog.GetTheme(tid).Id;
        return EffectiveFloorThemeId;
    }

    public int GetMaxTotalItems() =>
        RoomCatalog.GetTier(Tier).MaxItems + Math.Max(0, UnlockedFloors - 1) * 24;

    public List<PlacedRoomItem> GetItemsOnFloor(int floor)
    {
        var f = Math.Clamp(floor, 1, RoomCatalog.MaxFloors);
        return PlacedItems.Where(p => Math.Clamp(p.Floor, 1, RoomCatalog.MaxFloors) == f).ToList();
    }

    public bool TryBuildNextFloor(PetStats stats, out string message)
    {
        if (UnlockedFloors >= RoomCatalog.MaxFloors)
        {
            message = "小窝已经建成三层像素独栋小楼啦！";
            return false;
        }
        var nextFloor = UnlockedFloors + 1;
        var price = RoomCatalog.FloorBuildPrices[nextFloor - 1];
        if (stats.Coins < price)
        {
            message = $"扩建「{nextFloor}F {RoomCatalog.FloorTitles[nextFloor - 1]}」需要 {price} 币（当前 {stats.Coins} 币）";
            return false;
        }

        stats.Coins -= price;
        stats.ItemsBought++;
        stats.AddBond(12);
        UnlockedFloors = nextFloor;
        CurrentFloor = nextFloor;

        var tier = RoomCatalog.GetTier(Tier);
        // Architecturally logical 1F/2F/3F stairs:
        // - Lower floor (nextFloor - 1) gets UPSTAIRS staircase ("stairs") ascending to nextFloor;
        // - New top floor (nextFloor) gets FLOOR-EMBEDDED DOWNSTAIRS STAIRWELL ("stairs_down") going back down (NO weird upstairs door to nowhere!)
        var upX = Snap2(Math.Max(16, tier.Width - 126));
        var upY = Snap2(Math.Max(12, tier.FloorTopY - 112));
        var downRightX = Snap2(Math.Max(16, tier.Width - 122));
        var downY = Snap2(Math.Min(tier.Height - 82, tier.FloorTopY + 14));

        var lowerFloor = nextFloor - 1;
        // If lowerFloor is 2F (building 3F), slide 2F's downstairs hatch cleanly to left side so 2F has Left=Down(->1F) & Right=Up(->3F)!
        if (lowerFloor == 2)
        {
            var existingDown2 = GetItemsOnFloor(2).FirstOrDefault(p => string.Equals(p.ItemId, "stairs_down", StringComparison.OrdinalIgnoreCase));
            if (existingDown2 is not null && existingDown2.X > tier.Width * 0.5)
                existingDown2.X = 20;
        }
        if (!GetItemsOnFloor(lowerFloor).Any(p => string.Equals(p.ItemId, "stairs", StringComparison.OrdinalIgnoreCase)))
            PlacedItems.Add(new PlacedRoomItem { ItemId = "stairs", X = upX, Y = upY, Floor = lowerFloor, LightOn = true });
        if (!GetItemsOnFloor(nextFloor).Any(p => string.Equals(p.ItemId, "stairs_down", StringComparison.OrdinalIgnoreCase)))
            PlacedItems.Add(new PlacedRoomItem { ItemId = "stairs_down", X = downRightX, Y = downY, Floor = nextFloor, LightOn = true });

        message = $"楼层建设完成！成功扩建「{nextFloor}F {RoomCatalog.FloorTitles[nextFloor - 1]}」，总家具上限提升至 {GetMaxTotalItems()} 件～";
        return true;
    }

    public bool TryBuyOrSwitchThemeForFloor(int floor, string themeId, PetStats stats, out string message, out bool purchased)
    {
        var f = Math.Clamp(floor, 1, RoomCatalog.MaxFloors);
        if (f == 1)
        {
            var ok = TryBuyOrSwitchTheme(themeId, stats, out message, out purchased);
            if (ok)
            {
                FloorWallThemes ??= new Dictionary<int, string>();
                FloorFloorThemes ??= new Dictionary<int, string>();
                FloorWallThemes[1] = EffectiveWallThemeId;
                FloorFloorThemes[1] = EffectiveFloorThemeId;
            }
            return ok;
        }
        purchased = false;
        var def = RoomCatalog.GetTheme(themeId);
        if (!IsThemeUnlocked(def.Id))
        {
            if (stats.Coins < def.Price) { message = $"解锁「{def.Name}」需要 {def.Price} 币（当前 {stats.Coins} 币）"; return false; }
            stats.Coins -= def.Price; stats.ItemsBought++; stats.AddBond(8); OwnedThemes.Add(def.Id); purchased = true;
        }
        FloorWallThemes ??= new Dictionary<int, string>();
        FloorFloorThemes ??= new Dictionary<int, string>();
        FloorWallThemes[f] = def.Id;
        FloorFloorThemes[f] = def.Id;
        message = $"{f}F 已切换为「{def.Name}」主题！";
        return true;
    }

    public bool TryBuyOrSwitchWallThemeForFloor(int floor, string themeId, PetStats stats, out string message, out bool purchased)
    {
        var f = Math.Clamp(floor, 1, RoomCatalog.MaxFloors);
        if (f == 1)
        {
            var ok = TryBuyOrSwitchWallTheme(themeId, stats, out message, out purchased);
            if (ok) { FloorWallThemes ??= new Dictionary<int, string>(); FloorWallThemes[1] = EffectiveWallThemeId; }
            return ok;
        }
        purchased = false;
        var def = RoomCatalog.GetTheme(themeId);
        if (!IsThemeUnlocked(def.Id))
        {
            if (stats.Coins < def.Price) { message = $"解锁「{def.Name}」需要 {def.Price} 币（当前 {stats.Coins} 币）"; return false; }
            stats.Coins -= def.Price; stats.ItemsBought++; stats.AddBond(8); OwnedThemes.Add(def.Id); purchased = true;
        }
        FloorWallThemes ??= new Dictionary<int, string>();
        FloorWallThemes[f] = def.Id;
        message = $"{f}F 墙纸已切换为「{def.Name}」！";
        return true;
    }

    public bool TryBuyOrSwitchFloorThemeForFloor(int floor, string themeId, PetStats stats, out string message, out bool purchased)
    {
        var f = Math.Clamp(floor, 1, RoomCatalog.MaxFloors);
        if (f == 1)
        {
            var ok = TryBuyOrSwitchFloorTheme(themeId, stats, out message, out purchased);
            if (ok) { FloorFloorThemes ??= new Dictionary<int, string>(); FloorFloorThemes[1] = EffectiveFloorThemeId; }
            return ok;
        }
        purchased = false;
        var def = RoomCatalog.GetTheme(themeId);
        if (!IsThemeUnlocked(def.Id))
        {
            if (stats.Coins < def.Price) { message = $"解锁「{def.Name}」需要 {def.Price} 币（当前 {stats.Coins} 币）"; return false; }
            stats.Coins -= def.Price; stats.ItemsBought++; stats.AddBond(8); OwnedThemes.Add(def.Id); purchased = true;
        }
        FloorFloorThemes ??= new Dictionary<int, string>();
        FloorFloorThemes[f] = def.Id;
        message = $"{f}F 地板已切换为「{def.Name}」！";
        return true;
    }

    public bool IsThemeUnlocked(string? id)
    {
        var def = RoomCatalog.GetTheme(id);
        return def.Price <= 0 || OwnedThemes.Any(x => string.Equals(x, def.Id, StringComparison.OrdinalIgnoreCase));
    }

    public bool IsFurnitureUnlocked(string? itemId, PetStats stats)
    {
        if (RoomCatalog.IsSouvenirItemId(itemId, out var souvId))
            return stats.CollectedSouvenirs.Any(x => string.Equals(x, souvId, StringComparison.OrdinalIgnoreCase));

        var def = RoomCatalog.FindItem(itemId);
        if (def is null) return false;
        if (def.Price == -2)
            return stats.UnlockedGachaPrizes is not null
                   && stats.UnlockedGachaPrizes.Any(x => string.Equals(x, def.Id, StringComparison.OrdinalIgnoreCase));
        if (def.Price < 0)
            return stats.UnlockedHiddenFurniture is not null
                   && stats.UnlockedHiddenFurniture.Any(x => string.Equals(x, def.Id, StringComparison.OrdinalIgnoreCase));
        return def.Price == 0 || OwnedFurniture.Any(x => string.Equals(x, def.Id, StringComparison.OrdinalIgnoreCase));
    }

    public List<RoomSetBonusDef> GetActiveRoomSets()
    {
        var placedIds = new HashSet<string>(PlacedItems.Select(p => p.ItemId), StringComparer.OrdinalIgnoreCase);
        var active = new List<RoomSetBonusDef>();
        foreach (var set in ExpeditionV2Catalog.RoomSets)
        {
            if (set.RequiredItemIds.All(req => placedIds.Contains(req)))
                active.Add(set);
        }
        return active;
    }

    public bool IsItemPlaced(string itemId) =>
        PlacedItems.Any(p => string.Equals(p.ItemId, itemId, StringComparison.OrdinalIgnoreCase));

    public PlacedRoomItem? FindPlaced(string itemId) =>
        PlacedItems.FirstOrDefault(p => string.Equals(p.ItemId, itemId, StringComparison.OrdinalIgnoreCase));

    public PlacedRoomItem EnsureEssentialItem(string itemId)
    {
        if (string.Equals(itemId, "room_door", StringComparison.OrdinalIgnoreCase))
            return EnsureRoomDoorOnFirstFloor();

        var existing = FindPlaced(itemId);
        if (existing is not null) return existing;

        var tierDef = RoomCatalog.GetTier(Tier);
        var (x, y) = itemId switch
        {
            "bed" => (14.0, (double)(tierDef.Height - 124)),
            "work_desk" => (Math.Max(194.0, tierDef.Width - 188.0), (double)(tierDef.Height - 166)),
            "weather_window" => (72.0, 40.0),
            _ => (60.0, (double)(tierDef.FloorTopY + 10))
        };

        var placed = new PlacedRoomItem { ItemId = itemId, X = Snap2(x), Y = Snap2(y), LightOn = true };
        PlacedItems.Add(placed);
        return placed;
    }

    /// <summary>Ensure 1F always has a pixel cottage front door positioned flush on the rear wall without blocking furniture.</summary>
    public PlacedRoomItem EnsureRoomDoorOnFirstFloor()
    {
        var tier = RoomCatalog.GetTier(Tier);
        var doorY = Snap2(Math.Max(12.0, tier.FloorTopY - 96.0));
        var existing = FindPlaced("room_door");
        if (existing is not null)
        {
            existing.Floor = 1;
            existing.Y = doorY;
            existing.X = Snap2(Math.Clamp(existing.X, 6.0, Math.Max(6.0, tier.Width - 66.0)));
            return existing;
        }

        // Choose the cleanest unobstructed wall slot on 1F (preferring center-left ~43% width)
        var floor1Items = PlacedItems.Where(p => p.Floor == 1).ToList();
        var preferredX = Snap2(Math.Clamp(tier.Width * 0.43, 12.0, Math.Max(12.0, tier.Width - 72.0)));
        var bestX = preferredX;
        var bestScore = double.MaxValue;
        for (var cx = 12.0; cx <= Math.Max(12.0, tier.Width - 72.0); cx += 12.0)
        {
            var overlap = 0.0;
            foreach (var p in floor1Items)
            {
                var def = RoomCatalog.FindItem(p.ItemId);
                if (def is null || def.Layer == RoomLayer.Rug) continue;
                var ix0 = Math.Max(cx - 4, p.X);
                var ix1 = Math.Min(cx + 64, p.X + def.Width);
                if (ix1 > ix0)
                {
                    // Penalize tall/wall items colliding with door silhouette more than low rugs/foreground items
                    var iy0 = Math.Max(doorY, p.Y);
                    var iy1 = Math.Min(doorY + 102, p.Y + def.Height);
                    if (iy1 > iy0) overlap += (ix1 - ix0) * (iy1 - iy0);
                }
            }
            var distPenalty = Math.Abs(cx - preferredX) * 0.35;
            var score = overlap + distPenalty;
            if (score < bestScore)
            {
                bestScore = score;
                bestX = Snap2(cx);
            }
        }

        var door = new PlacedRoomItem { ItemId = "room_door", X = bestX, Y = doorY, Floor = 1, LightOn = true };
        PlacedItems.Add(door);
        return door;
    }

    public bool TryExpandRoom(PetStats stats, out string message)
    {
        if (Tier >= RoomCatalog.Tiers.Length)
        {
            message = $"小窝已经扩建到最高级「{RoomCatalog.GetTier(RoomCatalog.Tiers.Length).Name}」啦！";
            return false;
        }
        var next = RoomCatalog.GetTier(Tier + 1);
        if (stats.Coins < next.Price)
        {
            message = $"扩建「{next.Name}」需要 {next.Price} 币（当前 {stats.Coins} 币），去打工或探险攒点金币吧～";
            return false;
        }

        var oldTier = RoomCatalog.GetTier(Tier);
        stats.Coins -= next.Price;
        stats.ItemsBought++;
        stats.AddBond(10);
        Tier = next.Tier;

        // Smoothly shift floor items downward when Tier 3 adds vertical loft floor depth (+20px)
        var dy = next.Height - oldTier.Height;
        if (dy > 0)
        {
            foreach (var p in PlacedItems)
            {
                var def = RoomCatalog.FindItem(p.ItemId);
                if (def is not null && def.Layer != RoomLayer.Wall)
                    p.Y = Snap2(p.Y + dy);
            }
        }

        message = $"扩建成功！小窝升级为「{next.Name}」（{next.Width}×{next.Height}，可摆 {next.MaxItems} 件家具）～";
        return true;
    }

    public bool TryBuyOrSwitchTheme(string themeId, PetStats stats, out string message, out bool purchased)
    {
        purchased = false;
        var def = RoomCatalog.GetTheme(themeId);
        if (IsThemeUnlocked(def.Id))
        {
            ThemeId = def.Id;
            WallThemeId = def.Id;
            FloorThemeId = def.Id;
            message = $"小窝已切换为「{def.Name}」主题啦！";
            return true;
        }
        if (stats.Coins < def.Price)
        {
            message = $"解锁「{def.Name}」需要 {def.Price} 币（当前 {stats.Coins} 币）";
            return false;
        }
        stats.Coins -= def.Price;
        stats.ItemsBought++;
        stats.AddBond(8);
        OwnedThemes.Add(def.Id);
        ThemeId = def.Id;
        WallThemeId = def.Id;
        FloorThemeId = def.Id;
        purchased = true;
        message = $"解锁并换上「{def.Name}」房间主题成功！";
        return true;
    }

    public bool TryBuyOrSwitchWallTheme(string themeId, PetStats stats, out string message, out bool purchased)
    {
        purchased = false;
        var def = RoomCatalog.GetTheme(themeId);
        if (!IsThemeUnlocked(def.Id))
        {
            if (stats.Coins < def.Price)
            {
                message = $"解锁「{def.Name}」风格需要 {def.Price} 币（当前 {stats.Coins} 币）";
                return false;
            }
            stats.Coins -= def.Price;
            stats.ItemsBought++;
            stats.AddBond(8);
            OwnedThemes.Add(def.Id);
            purchased = true;
        }

        WallThemeId = def.Id;
        if (string.IsNullOrWhiteSpace(FloorThemeId)) FloorThemeId = ThemeId;
        ThemeId = def.Id;
        message = purchased
            ? $"已解锁「{def.Name}」并换上该款墙纸！"
            : $"墙纸已切换为「{def.Name}」（当前地板：{RoomCatalog.GetTheme(EffectiveFloorThemeId).Name}）";
        return true;
    }

    public bool TryBuyOrSwitchFloorTheme(string themeId, PetStats stats, out string message, out bool purchased)
    {
        purchased = false;
        var def = RoomCatalog.GetTheme(themeId);
        if (!IsThemeUnlocked(def.Id))
        {
            if (stats.Coins < def.Price)
            {
                message = $"解锁「{def.Name}」风格需要 {def.Price} 币（当前 {stats.Coins} 币）";
                return false;
            }
            stats.Coins -= def.Price;
            stats.ItemsBought++;
            stats.AddBond(8);
            OwnedThemes.Add(def.Id);
            purchased = true;
        }

        FloorThemeId = def.Id;
        if (string.IsNullOrWhiteSpace(WallThemeId)) WallThemeId = ThemeId;
        message = purchased
            ? $"已解锁「{def.Name}」并铺上该款地板！"
            : $"地板已切换为「{def.Name}」（当前墙纸：{RoomCatalog.GetTheme(EffectiveWallThemeId).Name}）";
        return true;
    }

    public bool AdjustItemZOrder(string uid, int delta)
    {
        var item = PlacedItems.FirstOrDefault(p => string.Equals(p.Uid, uid, StringComparison.OrdinalIgnoreCase));
        if (item is null) return false;
        var next = Math.Clamp(item.ZOrderOffset + delta, -12, 12);
        if (next == item.ZOrderOffset) return false;
        item.ZOrderOffset = next;
        return true;
    }

    public RoomLayoutSnapshot CaptureSnapshot() => new(
        ThemeId,
        EffectiveWallThemeId,
        EffectiveFloorThemeId,
        PlacedItems.Select(p => p.Clone()).ToList());

    public void RestoreSnapshot(RoomLayoutSnapshot snapshot)
    {
        ThemeId = IsThemeUnlocked(snapshot.ThemeId) ? snapshot.ThemeId : "wood";
        WallThemeId = IsThemeUnlocked(snapshot.WallThemeId) ? snapshot.WallThemeId : ThemeId;
        FloorThemeId = IsThemeUnlocked(snapshot.FloorThemeId) ? snapshot.FloorThemeId : ThemeId;
        PlacedItems = snapshot.Items.Select(p => p.Clone()).ToList();
        ClampAllToTier();
    }

    public RoomPreset GetOrCreatePresetSlot(int slot)
    {
        var idx = Math.Clamp(slot, 0, DefaultPresetNames.Length - 1);
        var existing = Presets.FirstOrDefault(p => p.Slot == idx);
        if (existing is not null)
        {
            if (string.IsNullOrWhiteSpace(existing.Name)) existing.Name = DefaultPresetNames[idx];
            existing.Items ??= new List<PlacedRoomItem>();
            return existing;
        }

        var created = new RoomPreset
        {
            Slot = idx,
            Name = DefaultPresetNames[idx]
        };
        Presets.Add(created);
        return created;
    }

    public RoomPreset SavePreset(int slot, string? customName = null)
    {
        var preset = GetOrCreatePresetSlot(slot);
        if (!string.IsNullOrWhiteSpace(customName))
            preset.Name = customName.Trim();
        preset.WallThemeId = EffectiveWallThemeId;
        preset.FloorThemeId = EffectiveFloorThemeId;
        preset.Items = PlacedItems.Select(p => p.Clone()).ToList();
        preset.SavedAt = DateTime.Now;
        return preset;
    }

    public bool TryApplyPreset(int slot, PetStats stats, out string message, bool keepBed = false, bool keepDesk = false)
    {
        var preset = GetOrCreatePresetSlot(slot);
        if (!preset.HasSavedData)
        {
            message = $"「{preset.Name}」还是空槽位哦，先点「保存当前」把喜欢的布局存进来吧～";
            return false;
        }

        var tier = RoomCatalog.GetTier(Tier);
        WallThemeId = IsThemeUnlocked(preset.WallThemeId) ? preset.WallThemeId : EffectiveWallThemeId;
        FloorThemeId = IsThemeUnlocked(preset.FloorThemeId) ? preset.FloorThemeId : EffectiveFloorThemeId;
        ThemeId = WallThemeId;

        var filtered = new List<PlacedRoomItem>();
        foreach (var src in preset.Items)
        {
            if (filtered.Count >= tier.MaxItems) break;
            if (!IsFurnitureUnlocked(src.ItemId, stats)) continue;
            var def = RoomCatalog.FindItem(src.ItemId);
            if (def is null) continue;
            if (def.Unique && filtered.Any(x => string.Equals(x.ItemId, def.Id, StringComparison.OrdinalIgnoreCase)))
                continue;
            filtered.Add(src.Clone());
        }

        PlacedItems = filtered;
        EnsureRoomDoorOnFirstFloor();
        if (keepBed) EnsureEssentialItem("bed");
        if (keepDesk) EnsureEssentialItem("work_desk");
        ClampAllToTier();

        message = $"已一键切换至「{preset.Name}」（{PlacedItems.Count} 件物品）～";
        return true;
    }

    public bool TryBuyFurniture(string itemId, PetStats stats, out string message)
    {
        var def = RoomCatalog.FindItem(itemId);
        if (def is null) { message = "未找到该家具"; return false; }
        if (def.Price == -2)
        {
            if (IsFurnitureUnlocked(def.Id, stats)) { message = $"已通过像素扭蛋机获得「{def.Name}」"; return true; }
            message = $"「{def.Name}」为像素扭蛋机限定盲盒，玩复古街机攒奖券后点击扭蛋机即可抽取！";
            return false;
        }
        if (def.Price < 0)
        {
            if (IsFurnitureUnlocked(def.Id, stats)) { message = $"已通过探险获得「{def.Name}」"; return true; }
            message = $"「{def.Name}」为探险限定隐藏家具，派遣奶娃外出探险即可概率掉落哦！";
            return false;
        }
        if (IsFurnitureUnlocked(def.Id, stats)) { message = $"已拥有「{def.Name}」"; return true; }
        if (stats.Coins < def.Price)
        {
            message = $"购买「{def.Name}」需要 {def.Price} 币（当前 {stats.Coins} 币）";
            return false;
        }

        stats.Coins -= def.Price;
        stats.ItemsBought++;
        stats.AddBond(4);
        OwnedFurniture.Add(def.Id);
        message = $"购买家具「{def.Name}」成功！可以随时摆进小窝啦～";
        return true;
    }

    public RoomCozySummary ComputeCozy(PetStats stats)
    {
        var score = (Tier - 1) * 18 + Math.Max(0, UnlockedFloors - 1) * 15;
        var wallTheme = EffectiveWallThemeId;
        var floorTheme = EffectiveFloorThemeId;
        if (!string.Equals(wallTheme, "wood", StringComparison.OrdinalIgnoreCase)
            || !string.Equals(floorTheme, "wood", StringComparison.OrdinalIgnoreCase))
            score += 10;
        if (!string.Equals(wallTheme, floorTheme, StringComparison.OrdinalIgnoreCase))
            score += 2;

        var uniqueIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var displayedSouvenirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var p in PlacedItems)
        {
            var def = RoomCatalog.FindItem(p.ItemId);
            if (def is null) continue;
            if (uniqueIds.Add(def.Id)) score += def.CozyPoints;
            else score += Math.Max(1, def.CozyPoints / 3);

            if (RoomCatalog.IsSouvenirItemId(def.Id, out var souvId)
                && stats.CollectedSouvenirs.Any(s => string.Equals(s, souvId, StringComparison.OrdinalIgnoreCase)))
                displayedSouvenirs.Add(souvId);
        }

        var (level, title, workBonus, sleepHeal) = score switch
        {
            >= 95 => (4, "梦幻满屋", 0.25, 2.5),
            >= 62 => (3, "精致雅居", 0.18, 2.1),
            >= 36 => (2, "暖心小屋", 0.10, 1.8),
            _     => (1, "温馨起步", 0.00, 1.5)
        };

        var souvCount = displayedSouvenirs.Count;
        var activeSets = GetActiveRoomSets();
        var setWork = activeSets.Sum(s => s.WorkCoinBonus);
        var setRare = activeSets.Sum(s => s.ExpeditionRareBonus);
        var setSleep = activeSets.Sum(s => s.SleepHealthBonus);

        var rareBoost = Math.Min(0.45, souvCount * 0.03 + setRare);
        var expCoins = Math.Min(24, souvCount * 2) + activeSets.Count * 6;

        return new RoomCozySummary(score + activeSets.Count * 8, level, title, workBonus + setWork, sleepHeal + setSleep, souvCount, rareBoost, expCoins);
    }

    public void ClampAllToTier()
    {
        var tier = RoomCatalog.GetTier(Tier);
        foreach (var p in PlacedItems)
        {
            var def = RoomCatalog.FindItem(p.ItemId);
            if (def is null) continue;
            var (cx, cy) = ClampItemPosition(def, p.X, p.Y, tier);
            p.X = cx;
            p.Y = cy;
        }
    }

    public static double Snap2(double v) => Math.Round(v / 2.0) * 2.0;

    public static (double X, double Y) ClampItemPosition(RoomItemDef def, double x, double y, RoomTierDef tier)
    {
        var minX = 6.0;
        var maxX = Math.Max(minX, tier.Width - def.Width - 6.0);
        if (string.Equals(def.Id, "room_door", StringComparison.OrdinalIgnoreCase))
            return (Snap2(Math.Clamp(x, minX, maxX)), Snap2(Math.Max(12.0, tier.FloorTopY - 96.0)));

        double minY, maxY;

        switch (def.Layer)
        {
            case RoomLayer.Wall:
                minY = 10.0;
                maxY = Math.Max(minY, tier.FloorTopY - def.Height - 4.0);
                break;
            case RoomLayer.Rug:
                minY = tier.FloorTopY + 4.0;
                maxY = Math.Max(minY, tier.Height - def.Height - 8.0);
                break;
            case RoomLayer.Surface:
                minY = 14.0;
                maxY = Math.Max(minY, tier.Height - def.Height - 10.0);
                break;
            default: // Floor
                // Item bottom sits on the floor depth zone [FloorTopY + 8 .. Height - 10]
                var floorTopCap = string.Equals(def.Id, "stairs", StringComparison.OrdinalIgnoreCase) ? 8.0 : 16.0;
                minY = Math.Max(floorTopCap, tier.FloorTopY + 8.0 - def.Height);
                maxY = Math.Max(minY, tier.Height - def.Height - 10.0);
                break;
        }

        return (Snap2(Math.Clamp(x, minX, maxX)), Snap2(Math.Clamp(y, minY, maxY)));
    }

    public void ResetToDefaultLayout()
    {
        var tier = RoomCatalog.GetTier(Tier);
        var dy = tier.Height - 276;
        var doorY = Snap2(Math.Max(12.0, tier.FloorTopY - 96.0));
        PlacedItems = new List<PlacedRoomItem>
        {
            new() { ItemId = "room_door",       X = 190, Y = doorY, Floor = 1 },
            new() { ItemId = "fairy_lights",    X = 138, Y = 10 },
            new() { ItemId = "painting",        X = 18,  Y = 44 },
            new() { ItemId = "weather_window",  X = 72,  Y = 36 },
            new() { ItemId = "wall_shelf",      X = 188, Y = 36 },
            new() { ItemId = "adventure_board", X = 264, Y = 40 },
            new() { ItemId = "clock",           X = 338, Y = 44 },
            new() { ItemId = "rug",             X = 138, Y = 224 + dy },
            new() { ItemId = "bed",             X = 10,  Y = 154 + dy },
            new() { ItemId = "nightstand",      X = 16,  Y = 196 + dy },
            new() { ItemId = "work_desk",       X = Math.Max(260, tier.Width - 180), Y = 112 + dy },
            new() { ItemId = "focus_plant",     X = 252, Y = 216 + dy },
            new() { ItemId = "focus_lamp",      X = 134, Y = 156 + dy },
        };
        ClampAllToTier();
    }

    public static RoomLayout CreateDefault()
    {
        var layout = new RoomLayout();
        layout.ResetToDefaultLayout();
        return layout;
    }

    public void Save()
    {
        try
        {
            SaveBackupManager.WriteAtomicWithRollingBackup(FilePath, JsonSerializer.Serialize(this, JsonOptions));
        }
        catch
        {
        }
    }

    public static RoomLayout Load()
    {
        try
        {
            var layout = SaveBackupManager.LoadJsonWithBackupFallback<RoomLayout>(FilePath, JsonOptions, out _);
            if (layout is null) return CreateDefault();
            layout.Tier = Math.Clamp(layout.Tier, 1, RoomCatalog.Tiers.Length);
            layout.UnlockedFloors = Math.Clamp(layout.UnlockedFloors <= 0 ? 1 : layout.UnlockedFloors, 1, RoomCatalog.MaxFloors);
            layout.CurrentFloor = Math.Clamp(layout.CurrentFloor <= 0 ? 1 : layout.CurrentFloor, 1, layout.UnlockedFloors);
            layout.OwnedThemes ??= new List<string> { "wood" };
            layout.OwnedFurniture ??= new List<string>();
            layout.PlacedItems ??= new List<PlacedRoomItem>();
            layout.Presets ??= new List<RoomPreset>();
            layout.FloorWallThemes ??= new Dictionary<int, string>();
            layout.FloorFloorThemes ??= new Dictionary<int, string>();
            if (layout.PlacedItems.Count == 0) layout.ResetToDefaultLayout();
            if (!layout.IsThemeUnlocked(layout.ThemeId)) layout.ThemeId = "wood";
            if (string.IsNullOrWhiteSpace(layout.WallThemeId) || !layout.IsThemeUnlocked(layout.WallThemeId))
                layout.WallThemeId = layout.ThemeId;
            if (string.IsNullOrWhiteSpace(layout.FloorThemeId) || !layout.IsThemeUnlocked(layout.FloorThemeId))
                layout.FloorThemeId = layout.ThemeId;
            foreach (var item in layout.PlacedItems)
            {
                item.ZOrderOffset = Math.Clamp(item.ZOrderOffset, -12, 12);
                item.Floor = Math.Clamp(item.Floor <= 0 ? 1 : item.Floor, 1, layout.UnlockedFloors);
            }
            // Migrate legacy saves: top floor should have floor-embedded downstairs stairwell ("stairs_down"), NOT an upward staircase to nowhere!
            if (layout.UnlockedFloors >= 2)
            {
                var tierNow = RoomCatalog.GetTier(layout.Tier);
                foreach (var item in layout.PlacedItems)
                {
                    if (item.Floor == layout.UnlockedFloors && string.Equals(item.ItemId, "stairs", StringComparison.OrdinalIgnoreCase))
                    {
                        item.ItemId = "stairs_down";
                        item.Y = Snap2(Math.Min(tierNow.Height - 82, tierNow.FloorTopY + 14));
                    }
                }
            }
            // Ensure 1F always has a pixel cottage front door for existing & new saves alike
            layout.EnsureRoomDoorOnFirstFloor();
            layout.ClampAllToTier();
            return layout;
        }
        catch
        {
            return CreateDefault();
        }
    }
}
