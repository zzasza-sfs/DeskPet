using System.Text.RegularExpressions;

namespace DeskPet;

internal enum PetPersonaPreset { Energetic, Tsundere, Gentle, Chill }

internal sealed class SavedApiProfile
{
    public string Name { get; set; } = string.Empty;
    public string Endpoint { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
}

internal sealed record PersonalitySnapshot(
    int FocusScore,
    int PlayScore,
    int HomeScore,
    int ExploreScore,
    string ArchetypeTitle,
    string ArchetypeSummary);

internal static class PersonaCatalog
{
    public static string GetLabel(PetPersonaPreset p) => p switch
    {
        PetPersonaPreset.Tsundere => "傲娇软萌",
        PetPersonaPreset.Gentle   => "温柔治愈",
        PetPersonaPreset.Chill    => "佛系摸鱼",
        _                         => "元气小太阳"
    };

    public static string GetPromptDirective(PetPersonaPreset p) => p switch
    {
        PetPersonaPreset.Tsundere => "性格带点嘴硬心软的小傲娇（偶尔说“才不是担心你呢”“哼”），但本质非常在意和护着主人。",
        PetPersonaPreset.Gentle   => "性格极其温柔体贴治愈，说话轻声细语、充满共情与情绪安抚。",
        PetPersonaPreset.Chill    => "性格佛系幽默爱适度摸鱼，语气温吞松弛，擅长用轻松的段子帮主人卸下焦虑。",
        _                         => "性格活泼元气、乐观温暖，像桌面上的小太阳一样总能带来满满干劲。"
    };

    public static string DecorateOfflineReply(string baseReply, PetPersonaPreset p, string nickname)
    {
        var prefix = !string.IsNullOrWhiteSpace(nickname) ? $"{nickname}，" : string.Empty;
        return p switch
        {
            PetPersonaPreset.Tsundere => string.IsNullOrEmpty(prefix) ? $"哼，{baseReply}（才不是特意回你的！）" : $"{prefix}哼，{baseReply}",
            PetPersonaPreset.Gentle   => $"{prefix}{baseReply}，慢慢来就好哦～",
            PetPersonaPreset.Chill    => $"{prefix}淡定～{baseReply}，喝口茶摸会鱼吧",
            _                         => $"{prefix}{baseReply}！"
        };
    }
}

internal static class PersonalityEngine
{
    public static PersonalitySnapshot Evaluate(PetStats stats, RoomLayout? room)
    {
        var focus = Math.Min(100, stats.PomodorosCompleted * 12 + stats.FocusMinutesTotal / 3 + stats.CodingMinutesTotal / 2 + stats.HabitRemindersCompleted * 8);
        var play = Math.Min(100, stats.Interactions / 3 + stats.BestBallCombo * 5 + stats.UnlockedGachaPrizes.Count * 10 + stats.ArcadeHighScores.Values.Sum() / 25);
        var cozyScore = room is not null ? room.ComputeCozy(stats).Score : 0;
        var home = Math.Min(100, cozyScore / 2 + stats.TotalCropsHarvested * 6 + stats.TotalDishesCooked * 8 + stats.TotalVisitorVisits * 7);
        var explore = Math.Min(100, stats.ExpeditionsCompleted * 14 + stats.CollectedSouvenirs.Count * 6 + stats.UnlockedHiddenFurniture.Count * 12);

        var maxVal = Math.Max(Math.Max(focus, play), Math.Max(home, explore));
        var minVal = Math.Min(Math.Min(focus, play), Math.Min(home, explore));

        if (maxVal < 12 || (maxVal - minVal <= 10 && maxVal >= 20))
        {
            return new PersonalitySnapshot(focus, play, home, explore,
                "全能小太阳",
                "专注、玩乐、居家与探险均衡成长，各方面都超级贴心！");
        }

        if (focus == maxVal)
            return new PersonalitySnapshot(focus, play, home, explore, "卷王学霸", "陪你专注和敲代码最多，自律力与效率值拉满！");
        if (play == maxVal)
            return new PersonalitySnapshot(focus, play, home, explore, "元气玩伴", "最爱陪你打街机、顶弹力球和追激光笔，快乐制造机！");
        if (home == maxVal)
            return new PersonalitySnapshot(focus, play, home, explore, "居家美食家", "把像素小窝、温室和厨房打理得井井有条，烟火气十足！");
        return new PersonalitySnapshot(focus, play, home, explore, "星海冒险家", "热衷穿越任意门收集全图鉴和神秘家具，充满好奇心！");
    }
}

internal static class MemoryFactExtractor
{
    private static readonly Regex NicknameRegex = new(
        @"(?:以后叫我|叫我|我叫|我的名字是)\s*([^\s，。！？,!?]{1,12})",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex RememberRegex = new(
        @"(?:记住|请记住|别忘了|帮我记一下)[：:\s]*(.{2,42})",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex LikeRegex = new(
        @"(?:我喜欢|我最喜欢|我平时做|我的工作是)\s*([^，。！？\r\n]{2,26})",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static string? TryExtractFromChat(string userText, PetStats stats)
    {
        if (string.IsNullOrWhiteSpace(userText)) return null;
        stats.MemoryFacts ??= new List<string>();
        var text = userText.Trim();

        var nick = NicknameRegex.Match(text);
        if (nick.Success)
        {
            var name = nick.Groups[1].Value.Trim('「', '」', '"', '\'', '吧', '哦', '呀');
            if (name.Length is >= 1 and <= 12)
            {
                stats.UserNickname = name;
                return $"已记住称呼你为「{name}」";
            }
        }

        var rem = RememberRegex.Match(text);
        if (rem.Success)
        {
            var fact = rem.Groups[1].Value.Trim();
            if (AddUniqueFact(stats, fact))
                return $"已记入长期记忆：「{fact}」";
        }

        var like = LikeRegex.Match(text);
        if (like.Success)
        {
            var fact = text.Length <= 36 ? text : like.Value.Trim();
            if (AddUniqueFact(stats, fact))
                return $"悄悄记在小本本里啦：「{fact}」";
        }

        return null;
    }

    public static bool AddUniqueFact(PetStats stats, string fact)
    {
        stats.MemoryFacts ??= new List<string>();
        var clean = (fact ?? string.Empty).Trim();
        if (clean.Length < 2) return false;
        if (clean.Length > 48) clean = clean[..48];
        if (stats.MemoryFacts.Any(f => string.Equals(f, clean, StringComparison.OrdinalIgnoreCase)))
            return false;
        stats.MemoryFacts.Insert(0, clean);
        if (stats.MemoryFacts.Count > 12)
            stats.MemoryFacts.RemoveRange(12, stats.MemoryFacts.Count - 12);
        return true;
    }
}
