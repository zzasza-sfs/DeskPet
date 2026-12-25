namespace DeskPet;

internal enum ArcadeCartridge { StarCatchPro, PixelBreakout, BeatTap8Bit }

internal sealed record ArcadeCartridgeDef(
    ArcadeCartridge Kind,
    string Id,
    string Name,
    string ControlsHint);

internal sealed record GachaPrizeDef(
    string ItemId,
    string Name,
    string Rarity,
    string AssetRelPath,
    string Description);

internal static class ArcadeAndGachaCatalog
{
    public const int GachaTicketCost = 20;

    public static readonly ArcadeCartridgeDef[] Cartridges =
    {
        new(ArcadeCartridge.StarCatchPro,  "starcatch", "星辰接接乐 Pro", "鼠标或 ←/→ 接星星与金币，连击触发倍率加成！"),
        new(ArcadeCartridge.PixelBreakout, "breakout",  "像素弹球打砖块", "鼠标或 ←/→ 移动挡板反弹像素球击碎彩色砖块！"),
        new(ArcadeCartridge.BeatTap8Bit,   "beattap",   "8-bit 节拍敲敲乐", "音符落到金线时按 A / S / D（或 ←/↓/→）打节拍！")
    };

    public static readonly GachaPrizeDef[] GachaPrizes =
    {
        new("gacha_duck",         "像素小黄鸭",     "普通", "room/extra/gacha_duck.png",         "扭蛋盲盒 · 软萌澡盆小黄鸭摆件"),
        new("gacha_robot",        "复古铁皮机器人", "普通", "room/extra/gacha_robot.png",        "扭蛋盲盒 · 发条像素小铁皮"),
        new("gacha_cactus",       "墨镜酷仙人掌",   "稀有", "room/extra/gacha_cactus.png",       "扭蛋盲盒 · 戴着黑墨镜的迷你仙人掌"),
        new("gacha_dino",         "像素小霸王龙",   "稀有", "room/extra/gacha_dino.png",         "扭蛋盲盒 · 绿色像素迷你恐龙"),
        new("gacha_ufo",          "微型外星飞碟",   "超稀有", "room/extra/gacha_ufo.png",        "扭蛋盲盒 · 会发霓虹光的迷你 UFO"),
        new("gacha_crystal_ball", "星占魔导水晶球", "传说", "room/extra/gacha_crystal_ball.png", "扭蛋盲盒 · 散发紫色星光的占卜球")
    };

    public static ArcadeCartridgeDef FindCartridge(ArcadeCartridge kind)
    {
        foreach (var c in Cartridges)
            if (c.Kind == kind) return c;
        return Cartridges[0];
    }

    public static GachaPrizeDef? FindGacha(string? itemId)
    {
        foreach (var p in GachaPrizes)
            if (string.Equals(p.ItemId, itemId, StringComparison.OrdinalIgnoreCase)) return p;
        return null;
    }
}
