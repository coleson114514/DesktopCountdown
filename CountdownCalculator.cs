namespace DesktopCountdown;

public sealed record CountdownResult(int RemainingDays, string StatusText, bool IsPast, int DaysSince);

/// <summary>
/// 倒计时语义：
/// - 包含目标日：目标日当天剩余 0 天，提示“今天是{名称}目标日”。
/// - 不包含目标日：目标日前一天剩余 0 天，提示“明天就是{名称}目标日”；目标日当天视为已到。
/// </summary>
public static class CountdownCalculator
{
    public static CountdownResult Calculate(string targetName, DateTime targetDate, bool includeTargetDay, DateTime? today = null)
    {
        DateTime current = (today ?? DateTime.Today).Date;
        DateTime target = targetDate.Date;
        int diff = (target - current).Days;

        if (includeTargetDay)
        {
            if (diff > 0) return new CountdownResult(diff, "", false, 0);
            if (diff == 0) return new CountdownResult(0, $"今天是{targetName}目标日", false, 0);
            return new CountdownResult(0, $"{targetName}目标日已过去 {-diff} 天", true, -diff);
        }

        if (diff > 1) return new CountdownResult(diff - 1, "", false, 0);
        if (diff == 1) return new CountdownResult(0, $"明天就是{targetName}目标日", false, 0);
        if (diff == 0) return new CountdownResult(0, $"{targetName}目标日已到", false, 0);
        return new CountdownResult(0, $"{targetName}目标日已过去 {-diff} 天", true, -diff);
    }
}
