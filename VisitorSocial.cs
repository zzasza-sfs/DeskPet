namespace DeskPet;

internal sealed record VisitorDef(
    string Id,
    string Name,
    string Species,
    string SpriteRelPath,
    string[] FavoriteFurnitureIds,
    string FavoriteDishId,
    string GreetingLine,
    string CoopLine,
    string[] StoryLetters);

internal sealed class VisitorBondState
{
    public string VisitorId { get; set; } = string.Empty;
    public int Affinity { get; set; }
    public int VisitCount { get; set; }
    public DateTime LastVisitAt { get; set; } = DateTime.MinValue;
    public int HighestLetterLevelSent { get; set; }
}

internal sealed class MailboxLetter
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string SenderName { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public DateTime SentAt { get; set; } = DateTime.Now;
    public bool Read { get; set; }
    public int GiftCoins { get; set; }
    public bool GiftClaimed { get; set; }
}

internal static class VisitorCatalog
{
    public static readonly int[] LevelThresholds = { 0, 25, 65, 120, 200 };

    public static readonly VisitorDef[] All =
    {
        new("cat", "阿橘", "流浪小橘猫", "visitors/visitor_cat.png",
            new[] { "sofa", "beanbag", "rug", "fireplace" }, "star_pudding",
            "喵呜～路过闻到你家暖呼呼的，借沙发窝一会儿可以吗？",
            "和奶娃挤在沙发上并排晃尾巴晒太阳，好惬意喵！",
            new[]
            {
                "谢谢上次让我窝在你们家柔软的沙发上，顺手塞了一小袋亮晶晶的金币在门垫下！",
                "今天在窗台外看你们一起敲代码，觉得认真生活的人类好酷喵，明天还来蹭布丁吃！",
                "阿橘宣布你们的小窝正式成为本猫在整条像素街最爱的秘密基地！",
                "把珍藏的阳光小徽章留给你们，不管多晚回家都要记得好好吃饭和睡觉喵～"
            }),

        new("pigeon", "咕咕", "探险邮差鸽", "visitors/visitor_pigeon.png",
            new[] { "mailbox", "adventure_board", "wall_shelf" }, "sakura_latte",
            "咕咕！给你们送最新一期的像素街区邮报来啦，顺便讨口樱花拿铁！",
            "和奶娃一起在探险地图软木板前比划下次远征的新航线咕！",
            new[]
            {
                "今天飞过海风海岸，看见一只螃蟹举着贝壳问你们什么时候再去玩咕！",
                "你的樱花拿铁让我送信速度提升了 30%，附赠邮局特批的小额路费补贴！",
                "咕咕在云端茶屋替奶娃留了一张靠窗座位，下次探险记得顺路去喝茶～",
                "全像素大陆最靠谱的通信伙伴勋章正式颁发给你们俩咕咕！"
            }),

        new("snowman", "绒绒", "雪国小雪宝", "visitors/visitor_snowman.png",
            new[] { "weather_window", "fireplace", "retro_fan" }, "mint_ramen",
            "叮铃～听说你们小窝的气候调得超级舒服，我背着冰凉背包来串门啦！",
            "和奶娃趴在天气小窗边看飘雪，还悄悄交流了堆雪人的秘诀！",
            new[]
            {
                "在你们家开了复古小风扇完全不怕融化，太开心啦！送你几枚冰晶金币～",
                "雪国小镇的邻居听说你们的温馨小窝都羡慕得不得了呢！",
                "冬天冷的时候一定要点亮小壁炉，虽然我得离远两步，但看奶娃暖暖的我也很高兴！",
                "送上一份永不融化的雪国友谊契约，愿你四季都有好心情～"
            }),

        new("fox", "阿九", "电玩小赤狐", "visitors/visitor_fox.png",
            new[] { "arcade", "neon_sign", "cyber_poster" }, "midnight_espresso",
            "哟！听说这屋里藏着一台复古像素街机？来来来，跟奶娃切磋一局！",
            "和奶娃在街机前疯狂连按摇杆双打通关，火花四溅！",
            new[]
            {
                "奶娃的手速比我想象的还快！这点游戏厅奖金归你们啦～",
                "深夜浓缩配街机简直无敌！记得别打太晚，23点可是奶娃宵禁哦！",
                "我把电玩商店街的秘密连招表画成像素画塞进信箱了，查收一下！",
                "下次街机联赛我们组成「像素双人组」，冠军稳了！"
            }),

        new("shiba", "布丁柴", "爵士小柴犬", "visitors/visitor_shiba.png",
            new[] { "gramophone", "coffee_table", "bookshelf" }, "glow_soup",
            "汪呜♪ 顺着黑胶唱机的复古旋律找过来的，这屋子品味绝佳！",
            "和奶娃围着复古黑胶唱机摇头晃脑踩节拍，音符满屋飞！",
            new[]
            {
                "上次那首 8-bit 爵士乐太上头了，回去哼了一整晚汪！",
                "荧光蘑菇浓汤好鲜美！附上一笔爵士小酒馆的巡演分成～",
                "在矮书柜翻到一本稀世黑胶收藏目录，有空一起听新唱片呀！",
                "汪！你和奶娃永远是布丁柴头号音乐挚友！"
            }),

        new("hedgehog", "刺球球", "花房小刺猬", "visitors/visitor_hedgehog.png",
            new[] { "greenhouse_rack", "focus_plant", "potted_monstera", "sakura_bonsai" }, "rainbow_bento",
            "沙沙～闻到温室里新鲜泥土和樱花的香气，忍不住背着小花铲来串门！",
            "和奶娃一起给温室盆栽松土浇水，嫩芽都开心得闪闪发光！",
            new[]
            {
                "你们的像素温室照料得真好，悄悄埋了点营养土和小金币在花盆边～",
                "星樱豪华便当简直是花房界天花板，刺球球感动得圆成一团！",
                "听说雨天种荧光小蘑菇最容易出传说品质，这是我珍藏的园艺笔记哦！",
                "愿你们的小窝永远四季如春、繁花常开！"
            })
    };

    public static VisitorDef Find(string? id)
    {
        foreach (var v in All)
            if (string.Equals(v.Id, id, StringComparison.OrdinalIgnoreCase)) return v;
        return All[0];
    }

    public static int LevelFromAffinity(int affinity)
    {
        var lv = 1;
        for (var i = 0; i < LevelThresholds.Length; i++)
            if (affinity >= LevelThresholds[i]) lv = i + 1;
        return Math.Min(lv, LevelThresholds.Length);
    }

    public static VisitorDef PickVisitorForRoom(RoomLayout layout)
    {
        var placed = new HashSet<string>(layout.PlacedItems.Select(p => p.ItemId), StringComparer.OrdinalIgnoreCase);
        var weighted = new List<VisitorDef>();
        foreach (var v in All)
        {
            weighted.Add(v);
            var matches = v.FavoriteFurnitureIds.Count(f => placed.Contains(f));
            for (var i = 0; i < matches * 2; i++)
                weighted.Add(v);
        }
        return weighted[Random.Shared.Next(weighted.Count)];
    }
}
