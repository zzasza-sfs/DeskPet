using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DeskPet;

internal sealed record AchievementDef(
    string Id,
    string Title,
    string Category,
    string Description,
    int CoinReward,
    int BondReward,
    Func<PetStats, RoomLayout?, bool> IsUnlocked);

internal static class AchievementCatalog
{
    public static readonly AchievementDef[] All =
    {
        new("ach_first_hello",   "初见桌角",     "陪伴", "与奶娃互动达到 5 次",                      15,  4, (s, _) => s.Interactions >= 5),
        new("ach_click_50",      "戳戳达人",     "陪伴", "累计互动达到 50 次",                       35,  8, (s, _) => s.Interactions >= 50),
        new("ach_streak_3",      "三日相伴",     "陪伴", "连续签到陪伴达到 3 天",                    40, 10, (s, _) => s.StreakDays >= 3),
        new("ach_streak_7",      "一周挚友",     "陪伴", "连续签到陪伴达到 7 天",                    80, 16, (s, _) => s.StreakDays >= 7),
        new("ach_bond_3",        "默契熟人",     "陪伴", "亲密度达到 Lv.3",                          30,  6, (s, _) => s.BondLevel >= 3),
        new("ach_bond_6",        "桌面家人",     "陪伴", "亲密度达到 Lv.6",                         100, 20, (s, _) => s.BondLevel >= 6),

        new("ach_feed_5",        "桌面清道夫",   "成长", "投喂清理文件达到 5 个",                    25,  6, (s, _) => s.FilesCleaned >= 5),
        new("ach_focus_1",       "专注起步",     "成长", "完成 1 次番茄钟专注",                      25,  6, (s, _) => s.PomodorosCompleted >= 1),
        new("ach_focus_5",       "卷王学霸",     "成长", "累计完成 5 次番茄钟专注",                  60, 12, (s, _) => s.PomodorosCompleted >= 5),
        new("ach_work_100",      "第一桶金",     "成长", "累计赚取金币达到 100 币",                  30,  6, (s, _) => s.TotalCoinsEarned >= 100),
        new("ach_work_500",      "桌面富翁",     "成长", "累计赚取金币达到 500 币",                  75, 14, (s, _) => s.TotalCoinsEarned >= 500),
        new("ach_career_2",      "职场晋升",     "成长", "任意打工职业达到 Lv.2",                    45, 10, (s, _) => s.GetCareerLevel(CareerKind.Coder) >= 2 || s.GetCareerLevel(CareerKind.Illustrator) >= 2 || s.GetCareerLevel(CareerKind.Barista) >= 2),

        new("ach_crop_1",        "像素园丁",     "生活", "在温室收获第 1 份像素作物",                25,  6, (s, _) => s.TotalCropsHarvested >= 1),
        new("ach_crop_all",      "植物学家",     "生活", "解锁全部 6 种温室作物图鉴",                90, 18, (s, _) => s.DiscoveredCrops.Count >= 6),
        new("ach_cook_1",        "初试厨艺",     "生活", "在像素厨房研发第 1 道料理",                30,  6, (s, _) => s.TotalDishesCooked >= 1),
        new("ach_cook_4",        "米其林奶娃",   "生活", "解锁 4 道以上料理食谱",                    70, 14, (s, _) => s.DiscoveredRecipes.Count >= 4),
        new("ach_order_3",       "金牌接单王",   "生活", "累计完成 3 个每日高薪悬赏",                55, 12, (s, _) => s.DailyOrdersCompletedTotal >= 3),
        new("ach_visitor_1",     "热情东道主",   "社交", "接待第 1 位小动物访客串门",                25,  6, (s, _) => s.TotalVisitorVisits >= 1),

        new("ach_exp_1",         "任意门旅人",   "探险", "完成第 1 次像素门探险",                    25,  6, (s, _) => s.ExpeditionsCompleted >= 1),
        new("ach_souv_6",        "半环世界",     "探险", "收集 6 件以上探险纪念品",                  70, 14, (s, _) => s.CollectedSouvenirs.Count >= 6),
        new("ach_arcade_100",    "街机高手",     "娱乐", "任意街机卡带单局得分达到 100 分",          40,  8, (s, _) => s.ArcadeHighScores.Values.Any(v => v >= 100)),
        new("ach_gacha_3",       "盲盒收藏家",   "娱乐", "从像素扭蛋机集齐 3 款盲盒摆件",            65, 12, (s, _) => s.UnlockedGachaPrizes.Count >= 3),
        new("ach_room_cozy3",    "温馨设计师",   "小窝", "将像素小窝温馨度提升至 Lv.3 以上",         50, 12, (s, r) => r is not null && r.ComputeCozy(s).Level >= 3),
        new("ach_memory_1",      "灵魂知己",     "羁绊", "让奶娃记住至少 1 条专属长期记忆",          30,  8, (s, _) => s.MemoryFacts.Count >= 1 || !string.IsNullOrWhiteSpace(s.UserNickname))
    };

    public static int CountUnlocked(PetStats stats, RoomLayout? room) =>
        All.Count(a => a.IsUnlocked(stats, room));

    public static int CountClaimable(PetStats stats, RoomLayout? room)
    {
        stats.ClaimedAchievements ??= new List<string>();
        return All.Count(a => a.IsUnlocked(stats, room)
                              && !stats.ClaimedAchievements.Contains(a.Id, StringComparer.OrdinalIgnoreCase));
    }
}

internal sealed record FestivalDef(
    string Id,
    string Name,
    string BannerText,
    bool HasFireworks,
    int GiftCoins,
    int GiftTickets,
    string GiftFurnitureId);

internal static class FestivalEngine
{
    public static readonly FestivalDef NewYearPublicBeta = new(
        "newyear_2027",
        "2027 元旦公测庆典",
        "跨年倒计时与 1.1 公测狂欢！小窝窗外绽放像素烟花，快来领取限定元旦礼盒！",
        HasFireworks: true,
        GiftCoins: 188,
        GiftTickets: 30,
        GiftFurnitureId: "newyear_lantern");

    public static readonly FestivalDef SpringFestival = new(
        "spring_festival",
        "新春喜乐佳节",
        "爆竹声声辞旧岁，和小桌宠一起贴窗花、吃热乎料理过新年！",
        HasFireworks: true,
        GiftCoins: 166,
        GiftTickets: 20,
        GiftFurnitureId: "newyear_lantern");

    public static FestivalDef? GetActiveFestival(DateTime now, bool forceNewYearPreview = false)
    {
        if (forceNewYearPreview) return NewYearPublicBeta;
        // Dec 25 through Jan 10: New Year Public Beta Celebration window!
        if ((now.Month == 12 && now.Day >= 25) || (now.Month == 1 && now.Day <= 10))
            return NewYearPublicBeta;
        if ((now.Month == 1 && now.Day >= 22) || (now.Month == 2 && now.Day <= 18))
            return SpringFestival;
        return null;
    }
}

internal static class RoomShareCodec
{
    private const string Prefix = "DESKPET-ROOM:";

    private sealed class SharePayload
    {
        public int T { get; set; } = 1;
        public string W { get; set; } = "wood";
        public string F { get; set; } = "wood";
        public List<ShareItem> I { get; set; } = new();
    }

    private sealed class ShareItem
    {
        public string Id { get; set; } = string.Empty;
        public double X { get; set; }
        public double Y { get; set; }
        public bool Fl { get; set; }
        public int Z { get; set; }
    }

    public static string Encode(RoomLayout layout)
    {
        var payload = new SharePayload
        {
            T = layout.Tier,
            W = layout.EffectiveWallThemeId,
            F = layout.EffectiveFloorThemeId,
            I = layout.PlacedItems.Select(p => new ShareItem
            {
                Id = p.ItemId, X = p.X, Y = p.Y, Fl = p.Flipped, Z = p.ZOrderOffset
            }).ToList()
        };
        var json = JsonSerializer.Serialize(payload);
        var b64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
        return Prefix + b64;
    }

    public static bool TryDecodeAndApply(string? rawCode, RoomLayout layout, PetStats stats, out string message)
    {
        message = "无效的小窝分享码（需以 DESKPET-ROOM: 开头）";
        if (string.IsNullOrWhiteSpace(rawCode)) return false;
        var trimmed = rawCode.Trim();
        if (!trimmed.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)) return false;

        try
        {
            var json = Encoding.UTF8.GetString(Convert.FromBase64String(trimmed[Prefix.Length..].Trim()));
            var payload = JsonSerializer.Deserialize<SharePayload>(json);
            if (payload is null || payload.I is null) return false;

            if (layout.IsThemeUnlocked(payload.W)) layout.WallThemeId = payload.W;
            if (layout.IsThemeUnlocked(payload.F)) layout.FloorThemeId = payload.F;
            layout.ThemeId = layout.EffectiveWallThemeId;

            var tier = RoomCatalog.GetTier(layout.Tier);
            var applied = new List<PlacedRoomItem>();
            var skipped = 0;

            foreach (var si in payload.I)
            {
                if (applied.Count >= tier.MaxItems) { skipped++; continue; }
                var def = RoomCatalog.FindItem(si.Id);
                if (def is null || !layout.IsFurnitureUnlocked(def.Id, stats)) { skipped++; continue; }
                if (def.Unique && applied.Any(x => string.Equals(x.ItemId, def.Id, StringComparison.OrdinalIgnoreCase)))
                    continue;
                var (cx, cy) = RoomLayout.ClampItemPosition(def, si.X, si.Y, tier);
                applied.Add(new PlacedRoomItem
                {
                    ItemId = def.Id, X = cx, Y = cy, Flipped = si.Fl, ZOrderOffset = Math.Clamp(si.Z, -12, 12), LightOn = true
                });
            }

            if (applied.Count == 0)
            {
                message = "分享码解析成功，但当前尚未解锁其中的家具哦～";
                return false;
            }

            layout.PlacedItems = applied;
            layout.EnsureEssentialItem("bed");
            layout.EnsureEssentialItem("work_desk");
            layout.EnsureEssentialItem("weather_window");
            layout.ClampAllToTier();
            message = skipped > 0
                ? $"已导入小窝布局（成功摆放 {applied.Count} 件，{skipped} 件未解锁家具已自动跳过）！"
                : $"完美导入小窝布局（共 {applied.Count} 件家具）！";
            return true;
        }
        catch
        {
            message = "分享码格式损坏，请重新复制完整的 DESKPET-ROOM: 字符串";
            return false;
        }
    }
}

internal static class CustomPaintingImporter
{
    public static string CustomPaintingPath => Path.Combine(App.DataFolder, "custom_painting.png");

    public static bool TryImportAndPixelize(string sourceImagePath, out string message)
    {
        message = "导入自定义像素画失败";
        try
        {
            if (string.IsNullOrWhiteSpace(sourceImagePath) || !File.Exists(sourceImagePath))
            {
                message = "未找到指定的图片文件";
                return false;
            }

            var src = new BitmapImage();
            src.BeginInit();
            src.UriSource = new Uri(sourceImagePath, UriKind.Absolute);
            src.CacheOption = BitmapCacheOption.OnLoad;
            src.DecodePixelWidth = 36;
            src.DecodePixelHeight = 28;
            src.EndInit();
            src.Freeze();

            // Render 44x36 crisp pixel wooden frame + pixelized artwork inside (4,4,36,28)
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(120, 74, 38)), new Pen(new SolidColorBrush(Color.FromRgb(66, 40, 22)), 1), new Rect(0.5, 0.5, 43, 35));
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(182, 126, 70)), null, new Rect(2, 2, 40, 32));
                dc.DrawImage(src, new Rect(4, 4, 36, 28));
            }
            var rtb = new RenderTargetBitmap(44, 36, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);

            Directory.CreateDirectory(App.DataFolder);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using var fs = new FileStream(CustomPaintingPath, FileMode.Create, FileAccess.Write);
            enc.Save(fs);

            message = "已将你的图片像素化装裱进「DIY 像素画框」啦！快摆上小窝墙面看看吧～";
            return true;
        }
        catch (Exception ex)
        {
            message = $"图片解码失败：{ex.Message}";
            return false;
        }
    }
}

internal static class PetCardExporter
{
    public static bool TryExportCardPng(
        string outputPath,
        PetStats stats,
        RoomLayout room,
        ImageSource? petSprite,
        string versionText,
        out string message)
    {
        message = "导出像素宠物名片失败";
        try
        {
            var cozy = room.ComputeCozy(stats);
            var ps = PersonalityEngine.Evaluate(stats, room);
            var achUnlocked = AchievementCatalog.CountUnlocked(stats, room);

            var root = new Border
            {
                Width = 560, Height = 320,
                Background = new LinearGradientBrush(Color.FromRgb(255, 251, 240), Color.FromRgb(246, 236, 212), 45),
                BorderBrush = new SolidColorBrush(Color.FromRgb(218, 178, 92)),
                BorderThickness = new Thickness(4),
                CornerRadius = new CornerRadius(18),
                Padding = new Thickness(20)
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var leftCard = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(250, 242, 222)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(226, 206, 162)),
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(10),
                Margin = new Thickness(0, 0, 16, 0)
            };
            var leftStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            if (petSprite is not null)
            {
                var img = new Image { Source = petSprite, Width = 120, Height = 134, Stretch = Stretch.Uniform };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
                leftStack.Children.Add(img);
            }
            leftStack.Children.Add(new TextBlock
            {
                Text = $"人格：{ps.ArchetypeTitle}", FontSize = 13, FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(126, 82, 22)),
                HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 0)
            });
            leftStack.Children.Add(new TextBlock
            {
                Text = $"称号：{stats.GetPrimaryHabitTitle()}", FontSize = 11,
                Foreground = new SolidColorBrush(Color.FromRgb(138, 118, 86)),
                HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 3, 0, 0)
            });
            leftCard.Child = leftStack;
            Grid.SetColumn(leftCard, 0);
            grid.Children.Add(leftCard);

            var right = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var ownerTag = string.IsNullOrWhiteSpace(stats.UserNickname) ? "桌面伙伴" : $"{stats.UserNickname} 的小桌宠";
            right.Children.Add(new TextBlock
            {
                Text = $"DeskPet · {ownerTag}", FontSize = 20, FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(58, 46, 30))
            });
            right.Children.Add(new TextBlock
            {
                Text = $"陪伴 {Math.Max(1, stats.StreakDays)} 天 · 亲密 Lv.{stats.BondLevel}「{stats.BondTitle}」· 小窝温馨 Lv.{cozy.Level}",
                FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(124, 102, 68)),
                Margin = new Thickness(0, 4, 0, 12)
            });

            string[] rows =
            {
                $"💰 钱包余额：{stats.Coins} 币  |  🏆 成就达成：{achUnlocked}/{AchievementCatalog.All.Length}",
                $"🧭 探险图鉴：{stats.CollectedSouvenirs.Count}/12  |  🌱 温室作物：{stats.DiscoveredCrops.Count}/6",
                $"🍳 料理食谱：{stats.DiscoveredRecipes.Count}/6  |  🐾 邻里访客：{stats.VisitorBonds.Count}/6",
                $"🎰 扭蛋盲盒：{stats.UnlockedGachaPrizes.Count}/6  |  ⏱ 累计专注：{stats.FocusMinutesTotal} 分钟"
            };
            foreach (var r in rows)
            {
                right.Children.Add(new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(255, 253, 246)),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(234, 222, 194)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(10, 5, 10, 5),
                    Margin = new Thickness(0, 0, 0, 6),
                    Child = new TextBlock { Text = r, FontSize = 11.5, Foreground = new SolidColorBrush(Color.FromRgb(74, 62, 44)) }
                });
            }

            right.Children.Add(new TextBlock
            {
                Text = $"{versionText} · 生成于 {DateTime.Now:yyyy-MM-dd HH:mm}",
                FontSize = 10, Foreground = new SolidColorBrush(Color.FromRgb(162, 146, 118)),
                HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 6, 0, 0)
            });

            Grid.SetColumn(right, 1);
            grid.Children.Add(right);
            root.Child = grid;

            root.Measure(new Size(560, 320));
            root.Arrange(new Rect(0, 0, 560, 320));
            root.UpdateLayout();

            var rtb = new RenderTargetBitmap(560, 320, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(root);

            var dir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using var fs = new FileStream(outputPath, FileMode.Create, FileAccess.Write);
            enc.Save(fs);

            message = $"像素宠物名片已导出至：{outputPath}";
            return true;
        }
        catch (Exception ex)
        {
            message = $"导出名片失败：{ex.Message}";
            return false;
        }
    }
}
