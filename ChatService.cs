using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace DeskPet;

internal sealed record ChatTurn(string Role, string Content);

internal sealed record PetChatContext(
    double Hunger, double Mood, double Health, string ConditionLabel,
    int BondLevel, string BondTitle, int Coins,
    bool FocusActive, bool WorkingActive, string? ActiveAppCategory, DateTime Now,
    string? UserNickname = null,
    PetPersonaPreset Persona = PetPersonaPreset.Energetic,
    string? PersonalityLabel = null,
    string? RoomClimateSummary = null,
    string? ActiveVisitorName = null,
    IReadOnlyList<string>? MemoryFacts = null);

internal static class LocalChat
{
    private sealed record Rule(string[] Keys, string[] Replies);

    private static readonly Rule[] Rules =
    {
        new(new[] { "你好", "嗨", "hello", "hi", "在吗", "在么" }, new[] { "在的", "你好呀", "嗯，我一直在" }),
        new(new[] { "饿", "吃", "饭", "馋" }, new[] { "我也饿了", "有吃的吗", "可以去小卖部给我买饭团，或者投喂文件哦" }),
        new(new[] { "打工", "工资", "金币", "钱", "商店", "小卖部" }, new[] { "点快捷条里的「去打工」我就能赚金币，赚了钱就能去小卖部买美食、药品、像素头饰和弹力球啦！" }),
        new(new[] { "探险", "旅行", "手账", "明信片" }, new[] { "点「去探险」我就会走进任意门外出旅行，回来还会带像素纪念品和明信片给你哦！" }),
        new(new[] { "提醒", "闹钟" }, new[] { "你可以直接对我说“30分钟后提醒我喝水”或“18:30提醒我下班”，到点我会摇着小闹钟叫你哦！" }),
        new(new[] { "安慰", "难过", "伤心", "委屈", "焦虑" }, new[] { "摸摸头，今天已经很努力啦，慢慢来没关系的", "别硬扛着，我一直在这里陪你呢", "先深呼吸一口气，喝口温水歇五分钟吧" }),
        new(new[] { "夸", "表扬", "棒", "厉害" }, new[] { "你超棒的！能坚持到现在本身就很了不起", "今天的你闪闪发光，必须给你点个大大的赞！", "认真生活的你特别厉害，值得奖励自己一下" }),
        new(new[] { "累", "困", "睡", "疲", "加班" }, new[] { "去歇一会儿吧", "别太拼了", "我也困了" }),
        new(new[] { "喜欢", "爱你", "可爱", "好看" }, new[] { "……谢谢", "你也是", "别这样说啦" }),
        new(new[] { "名字", "你是谁", "叫什么" }, new[] { "我是你的桌宠", "我没有名字，你随便叫" }),
        new(new[] { "谢谢", "谢了", "感谢" }, new[] { "不客气", "应该的" }),
        new(new[] { "再见", "拜拜", "晚安", "走了" }, new[] { "晚安", "记得回来", "拜拜" }),
        new(new[] { "天气", "下雨", "冷", "热" }, new[] { "我看不到外面", "窗户在哪儿呢", "多穿点" }),
        new(new[] { "工作", "学习", "忙" }, new[] { "辛苦了", "加油，但也别硬撑" }),
        new(new[] { "笨", "傻", "丑" }, new[] { "……", "你才笨", "哼" })
    };

    private static readonly string[] Fallback = { "嗯嗯", "我在听", "然后呢", "这个我不太懂，但我记住了", "你说得对" };

    public static string Reply(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return PetLines.Pick(Fallback);
        var text = input.Length > 200 ? input[..200] : input;

        if (text.Contains("几点", StringComparison.OrdinalIgnoreCase) || text.Contains("时间", StringComparison.OrdinalIgnoreCase))
        {
            var now = DateTime.Now;
            var tip = now.Hour >= 23 || now.Hour < 6 ? "已经很晚啦，早点去休息吧～" : "记得伸伸懒腰、喝口水哦。";
            return $"现在是 {now:HH:mm}，{tip}";
        }

        foreach (var rule in Rules)
            foreach (var key in rule.Keys)
                if (text.Contains(key, StringComparison.OrdinalIgnoreCase))
                    return PetLines.Pick(rule.Replies);

        return PetLines.Pick(Fallback);
    }

    public static string ReplyWithContext(string input, PetChatContext ctx)
    {
        if (!string.IsNullOrWhiteSpace(input) &&
            (input.Contains("翻译", StringComparison.OrdinalIgnoreCase) || input.Contains("报错", StringComparison.OrdinalIgnoreCase) || input.Contains("总结", StringComparison.OrdinalIgnoreCase)))
            return "当前是离线本地聊天模式，去「设置」里填入 DeepSeek API 密钥后，我就能帮你精准翻译、看报错和总结剪贴板内容啦！";

        if (!string.IsNullOrWhiteSpace(input) &&
            (input.Contains("状态", StringComparison.OrdinalIgnoreCase) || input.Contains("怎么样", StringComparison.OrdinalIgnoreCase)))
        {
            var job = ctx.WorkingActive ? "正在认真打工中，" : string.Empty;
            var psTag = !string.IsNullOrWhiteSpace(ctx.PersonalityLabel) ? $"，当前人格「{ctx.PersonalityLabel}」" : string.Empty;
            var climTag = !string.IsNullOrWhiteSpace(ctx.RoomClimateSummary) ? $"，小窝{ctx.RoomClimateSummary}" : string.Empty;
            return $"{job}我现在状态「{ctx.ConditionLabel}」（饱食 {ctx.Hunger:F0} / 心情 {ctx.Mood:F0} / 健康 {ctx.Health:F0}），钱包有 {ctx.Coins} 金币，亲密度 Lv.{ctx.BondLevel}「{ctx.BondTitle}」{psTag}{climTag}！";
        }

        if (!string.IsNullOrWhiteSpace(input) &&
            (input.Contains("记忆", StringComparison.OrdinalIgnoreCase) || input.Contains("记得", StringComparison.OrdinalIgnoreCase)))
        {
            var nick = string.IsNullOrWhiteSpace(ctx.UserNickname) ? "主人" : ctx.UserNickname;
            if (ctx.MemoryFacts is null || ctx.MemoryFacts.Count == 0)
                return $"{nick}，我的长期记忆小本本还是空的哦！对我说「叫我xx」或「记住：xxx」我就能一直记住～";
            return $"{nick}，我一直记着这些事哦：" + string.Join("；", ctx.MemoryFacts.Take(4));
        }

        if (!string.IsNullOrWhiteSpace(input) && input.Contains("人格", StringComparison.OrdinalIgnoreCase))
        {
            var ps = string.IsNullOrWhiteSpace(ctx.PersonalityLabel) ? "全能小太阳" : ctx.PersonalityLabel;
            return $"我现在的四象限成长人格是「{ps}」，说话风格是「{PersonaCatalog.GetLabel(ctx.Persona)}」（点右上角「模型设置」可以随时切换性格哦）！";
        }

        var baseReply = Reply(input);
        return PersonaCatalog.DecorateOfflineReply(baseReply, ctx.Persona, ctx.UserNickname ?? string.Empty);
    }
}

internal static class ChatService
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };

    public static string BuildSystemPrompt(PetChatContext ctx)
    {
        var sb = new StringBuilder();
        sb.Append("你是住在用户 Windows 桌面上的黄色小桌宠。");
        sb.Append(PersonaCatalog.GetPromptDirective(ctx.Persona));
        if (!string.IsNullOrWhiteSpace(ctx.UserNickname))
            sb.Append($"用户希望你称呼他/她为「{ctx.UserNickname}」。");
        sb.Append("回复简洁自然、带一点陪伴感，日常聊天尽量控制在 2~4 句话；当用户让你翻译、解释报错或总结文本时，直接给出准确、清晰、有条理的答案。");
        sb.Append($"当前时间：{ctx.Now:HH:mm}；你的实时状态：饱食 {ctx.Hunger:F0}/100，心情 {ctx.Mood:F0}/100，健康 {ctx.Health:F0}/100（{ctx.ConditionLabel}），钱包余额 {ctx.Coins} 金币；");
        sb.Append($"你和用户的亲密度是 Lv.{ctx.BondLevel}「{ctx.BondTitle}」。");

        if (!string.IsNullOrWhiteSpace(ctx.PersonalityLabel))
            sb.Append($"你的养成性格倾向为「{ctx.PersonalityLabel}」。");
        if (!string.IsNullOrWhiteSpace(ctx.RoomClimateSummary))
            sb.Append($"你的像素小窝微气候：{ctx.RoomClimateSummary}。");
        if (!string.IsNullOrWhiteSpace(ctx.ActiveVisitorName))
            sb.Append($"现在小窝里正好有邻居「{ctx.ActiveVisitorName}」来做客。");
        if (ctx.MemoryFacts is { Count: > 0 })
            sb.Append("关于用户的长期记忆：" + string.Join("；", ctx.MemoryFacts.Take(6)) + "。");

        if (ctx.Hunger < 25) sb.Append("你现在肚子有点饿，可以在合适的时候自然地撒娇求投喂文件或去小卖部买吃的。");
        if (ctx.Health < 60) sb.Append("你现在身体有点不舒服，可以提醒主人去小卖部买点药帮你恢复健康。");
        if (ctx.WorkingActive) sb.Append("你现在正处于打工赚工资的状态，语气里带点努力搬砖攒钱的小得意。");
        if (ctx.FocusActive) sb.Append("你们正处于番茄钟专注时间，回复要简短鼓劲，不打断主人思路。");
        if (ctx.Now.Hour >= 23 || ctx.Now.Hour < 5) sb.Append("现在已经是深夜，聊天时可以温柔关心主人早点休息。");
        if (!string.IsNullOrWhiteSpace(ctx.ActiveAppCategory)) sb.Append($"用户刚才正在使用「{ctx.ActiveAppCategory}」类软件。");

        return sb.ToString();
    }

    public static Task<string> AskAsync(string endpoint, string apiKey, string model, string message)
        => AskCoreAsync(endpoint, apiKey, model, new[] { new ChatTurn("user", message) }, maxTokens: 320);

    public static Task<string> AskWithContextAsync(string endpoint, string apiKey, string model, PetChatContext context, IReadOnlyList<ChatTurn> recentHistory, string message)
    {
        var messages = new List<ChatTurn>(14) { new("system", BuildSystemPrompt(context)) };
        var skip = Math.Max(0, recentHistory.Count - 12);
        for (var i = skip; i < recentHistory.Count; i++)
            if (!string.IsNullOrWhiteSpace(recentHistory[i].Content)) messages.Add(recentHistory[i]);
        messages.Add(new ChatTurn("user", message));
        return AskCoreAsync(endpoint, apiKey, model, messages, maxTokens: 450);
    }

    public static async Task<string> GeneratePostcardAsync(string endpoint, string apiKey, string model, SouvenirDef souvenir, int minutes)
    {
        var sys = "你是活泼可爱的黄色小桌宠，刚穿过任意门完成了一次二次元像素世界短途探险回来。请用第一人称写一张 2 句话、60 字以内的搞笑温暖旅行明信片，不要使用 Markdown 标题。";
        var user = $"我刚才去「{souvenir.Place}」探险了 {minutes} 分钟，带回纪念品「{souvenir.Name}」。写一段给主人的明信片见闻。";
        return await AskCoreAsync(endpoint, apiKey, model, new[] { new ChatTurn("system", sys), new ChatTurn("user", user) }, maxTokens: 160).ConfigureAwait(false);
    }

    private static async Task<string> AskCoreAsync(string endpoint, string apiKey, string model, IReadOnlyList<ChatTurn> messages, int maxTokens)
    {
        if (string.IsNullOrWhiteSpace(endpoint)) throw new InvalidOperationException("接口地址为空");

        var payload = new
        {
            model = string.IsNullOrWhiteSpace(model) ? "deepseek-chat" : model,
            messages = messages.Select(m => new { role = m.Role, content = m.Content }).ToArray(),
            max_tokens = maxTokens
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

        using var response = await Http.SendAsync(request).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

        if (!response.IsSuccessStatusCode) throw new InvalidOperationException($"接口返回 {(int)response.StatusCode}");

        using var doc = JsonDocument.Parse(body);
        if (!doc.RootElement.TryGetProperty("choices", out var choices) || choices.GetArrayLength() == 0)
            throw new InvalidOperationException("返回格式不符合预期");

        var content = choices[0].GetProperty("message").GetProperty("content").GetString();
        return string.IsNullOrWhiteSpace(content) ? "……" : content.Trim();
    }
}
