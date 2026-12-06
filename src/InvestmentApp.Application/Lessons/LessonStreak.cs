using InvestmentApp.Application.Common;

namespace InvestmentApp.Application.Lessons;

/// <summary>
/// Chuỗi ngày học: số ngày lịch Việt Nam (UTC+7) liên tiếp có ít nhất một bài hoàn thành, kết thúc HÔM NAY hoặc HÔM QUA
/// (chưa học hôm nay thì chuỗi hôm qua chưa đứt). Tính khi đọc; không lưu. Mốc ở tương lai không bao giờ nối được vào chuỗi (con trỏ chỉ đi lùi từ hôm nay/hôm qua) nên không cần lọc.
/// </summary>
public static class LessonStreak
{
    public static int Compute(IEnumerable<DateTime> completedAtUtc, DateTime nowUtc)
    {
        var today = VietnamDate.Today(nowUtc);
        var days = completedAtUtc.Select(VietnamDate.DayOf).ToHashSet();

        var cursor = days.Contains(today) ? today : today.AddDays(-1);
        var streak = 0;
        while (days.Contains(cursor))
        {
            streak++;
            cursor = cursor.AddDays(-1);
        }
        return streak;
    }
}
