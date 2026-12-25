namespace DeskPet;

internal static class PetLines
{
    public static readonly string[] Greeting = { "你回来啦", "等你好久了", "今天也来了", "欢迎回来" };
    public static readonly string[] Click = { "干嘛", "痒", "别戳了", "在呢在呢", "嗯？", "有事说事" };
    public static readonly string[] PetHead = { "嗯～好舒服", "再摸一会儿嘛", "呼噜呼噜……", "头毛要被揉乱啦", "嘿嘿，喜欢被摸头" };
    public static readonly string[] Dizzy = { "停停停！要晕啦！", "别戳了别戳了，脑袋转圈圈了…", "再戳我可要生气了哦！", "晕头转向了啦～" };
    public static readonly string[] HoldDropArmed = { "拎满 3 秒啦，松手就要自由落体咯～", "抓稳了哦，现在松手我就会掉下去啦！", "准备蹦极！松手就能看我落回底部～" };
    public static readonly string[] DropLand = { "哎哟！安全着陆！", "稳稳接住自己～", "差点摔个大屁墩", "蹦极成功！" };
    public static readonly string[] Sleepy = { "哈欠……好困呀", "这么晚了，还不睡吗？", "眼皮在打架了……" };
    public static readonly string[] Feed = { "谢谢招待", "吃饱啦", "这个可以", "还有吗", "真香" };
    public static readonly string[] ShopFood = { "哇！小卖部买的美食就是香～", "啊呜啊呜，好幸福的味道！", "谢谢老板请客，能量满满啦！" };
    public static readonly string[] ShopMedicine = { "虽然有点苦，但喝完立刻元气满满啦！", "咕嘟咕嘟，身体感觉轻快好多～", "谢谢照顾，健康值回来咯！" };
    public static readonly string[] WorkStart = { "打卡上班！我去认真搬砖赚金币啦～", "打工模式开启！攒够工资就去买新衣服", "小电脑支起来！开始努力干活咯" };
    public static readonly string[] PerchWindow = { "嘿咻！跳到窗口顶上晒太阳啦～", "这里视野真好，我就在标题栏上陪你吧", "居高临下监督你认真干活哦！" };
    public static readonly string[] PlayBall = { "嘿！看我的铁头功顶回去！", "好球！再来一记大力抛球！", "蹦蹦跳跳追球玩最开心啦～", "接住啦！咻——弹回去咯！" };
    public static readonly string[] MusicDance = { "这首节奏好棒！戴上耳机一起摇起来～", "动次打次！忍不住跟着晃起来啦", "耳机戴好，桌面迷你派对开始！" };
    public static readonly string[] FeedTempJunk = { "咔嚓咔嚓！临时垃圾最酥脆啦～", "这些缓存小零食我帮您清干净啦", "清脆可口！桌面又清爽了一点" };
    public static readonly string[] FeedMediaFeast = { "哇！好大一顿豪华影音大餐！吃撑啦～", "超满足！一口气腾出好多硬盘空间", "大快朵颐！今天真是丰盛的一天" };
    public static readonly string[] FeedArchiveNut = { "嘎嘣脆！压缩包像硬壳坚果一样香", "一口咬开压缩包，能量满满！", "虽然壳有点硬，但味道还不错嘛" };
    public static readonly string[] FeedCodeSnack = { "嗯…带点逻辑味的烧脑营养餐！", "吃掉旧代码，Bug 统统退散～", "感觉脑瓜子变聪明了一点点" };
    public static readonly string[] FeedDocument = { "细嚼慢咽，吃完这份旧文档啦", "纸香小饼干，配杯温水刚刚好", "帮你收走旧稿件，轻装上阵吧" };
    public static readonly string[] FocusStart = { "专注模式开启！点亮小台灯陪你一起努力～", "戴上发带！我们一起认真专注吧", "番茄钟滴答开始，加油，我在旁边守着你" };
    public static readonly string[] FocusDone = { "太棒啦！专注圆满完成！快休息 5 分钟吧～", "叮咚！番茄钟达成！伸个懒腰喝口水，你超自律的！", "专注胜利！奖励你歇 5 分钟，我也超开心！" };
    public static readonly string[] FocusBreakDone = { "5 分钟休息结束啦，随时可以开启下一轮专注哦", "充电完毕！精力恢复，准备继续出发吧" };
    public static readonly string[] SitReminder = { "已经连续在电脑前坐了快一小时啦，起来活动一下肩膀、喝口水吧～", "久坐提醒：看看远处放松 20 秒，眼睛会谢谢你的", "辛苦啦！起身走两步再回来，我在这里帮你看着屏幕" };
    public static readonly string[] LateNightCare = { "夜深啦，今天的任务明天再继续吧，早点睡才能元气满满", "哈欠……已经这么晚了，再熬夜我会心疼的哦", "深夜护眼提醒：快保存进度准备睡觉吧～" };
    public static readonly string[] Hungry = { "肚子在叫", "有点饿", "什么时候开饭", "想吃点东西" };
    public static readonly string[] Sad = { "没什么精神", "陪我一下", "有点无聊", "想被摸摸" };
    public static readonly string[] QuestDone = { "今天的事做完了", "任务完成", "我又进步了", "奖励收到了" };
    public static readonly string[] Idle = { "……", "今天天气不错", "你在忙什么", "我在这儿" };

    private static int _lastIndex = -1;

    public static string[] PoolForFlavor(FeedFlavor flavor) => flavor switch
    {
        FeedFlavor.TempJunk => FeedTempJunk,
        FeedFlavor.MediaFeast => FeedMediaFeast,
        FeedFlavor.ArchiveNut => FeedArchiveNut,
        FeedFlavor.CodeSnack => FeedCodeSnack,
        FeedFlavor.Document => FeedDocument,
        _ => Feed
    };

    public static string Pick(string[] pool)
    {
        if (pool.Length == 0) return string.Empty;
        if (pool.Length == 1) return pool[0];
        var index = Random.Shared.Next(pool.Length);
        if (index == _lastIndex) index = (index + 1) % pool.Length;
        _lastIndex = index;
        return pool[index];
    }
}
