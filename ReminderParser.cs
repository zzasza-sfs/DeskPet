using System.Text.RegularExpressions;

namespace DeskPet;

internal sealed record PetReminder(string Id, DateTime TriggerAt, string Message, bool IsDailyRecurring = false);

internal static class ReminderParser
{
    private static readonly Regex RelativeRegex = new(
        @"(?:(?<h>\d+)\s*(?:个小时|小时|时|h))?\s*(?:(?<m>\d+)\s*(?:分钟|分|min|m))?\s*(?:(?<s>\d+)\s*(?:秒钟|秒|sec|s))?\s*(?:后|之后|以后)\s*(?:提醒我|提醒|叫我|闹钟|喊我)\s*(?<msg>.+)?$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex ClockRegex = new(
        @"(?<h>[01]?\d|2[0-3])\s*(?:[:：点时])\s*(?:(?<half>半)|(?<m>[0-5]?\d)\s*分?)?\s*(?:提醒我|提醒|叫我|闹钟|喊我)\s*(?<msg>.+)?$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static bool TryParse(string input, DateTime now, out PetReminder? reminder)
    {
        reminder = null;
        if (string.IsNullOrWhiteSpace(input)) return false;

        var text = input.Trim();
        var dailyRecurring = text.Contains("每天", StringComparison.OrdinalIgnoreCase)
                             || text.Contains("每日", StringComparison.OrdinalIgnoreCase);

        var rel = RelativeRegex.Match(text);
        if (rel.Success)
        {
            int.TryParse(rel.Groups["h"].Value, out var h);
            int.TryParse(rel.Groups["m"].Value, out var m);
            int.TryParse(rel.Groups["s"].Value, out var s);

            var span = new TimeSpan(Math.Clamp(h, 0, 24), Math.Clamp(m, 0, 1440), Math.Clamp(s, 0, 3600));
            if (span.TotalSeconds >= 3 && span.TotalHours <= 24)
            {
                var msg = CleanMessage(rel.Groups["msg"].Value);
                reminder = new PetReminder(Guid.NewGuid().ToString("N")[..8], now + span, msg);
                return true;
            }
        }

        var clk = ClockRegex.Match(text);
        if (clk.Success && int.TryParse(clk.Groups["h"].Value, out var hour))
        {
            var minute = clk.Groups["half"].Success
                ? 30
                : (int.TryParse(clk.Groups["m"].Value, out var parsedMin) ? parsedMin : 0);

            if (hour is >= 0 and <= 23 && minute is >= 0 and <= 59)
            {
                var target = new DateTime(now.Year, now.Month, now.Day, hour, minute, 0);
                if (target <= now.AddSeconds(5))
                    target = target.AddDays(1);

                var msg = CleanMessage(clk.Groups["msg"].Value);
                reminder = new PetReminder(Guid.NewGuid().ToString("N")[..8], target, msg, dailyRecurring);
                return true;
            }
        }

        return false;
    }

    private static string CleanMessage(string raw)
    {
        var cleaned = raw.Trim().TrimStart('：', ':', '，', ',', '去', '要');
        return string.IsNullOrWhiteSpace(cleaned) ? "到时间啦！" : cleaned;
    }
}
