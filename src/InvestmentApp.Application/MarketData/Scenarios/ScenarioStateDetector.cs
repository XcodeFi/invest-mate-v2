using System.Globalization;
using InvestmentApp.Application.Interfaces;

namespace InvestmentApp.Application.MarketData.Scenarios;

/// <summary>
/// Bộ dò kịch bản hiện tại trên chuỗi giá ngày ĐÃ điều chỉnh (đã bỏ nến đang hình thành). Hàm THUẦN: không I/O, không đổi đầu vào, không phụ thuộc thứ tự đầu vào.
/// Không điều chỉnh, thiếu lịch sử hoặc phiên cuối quá cũ thì không có kịch bản và có lý do. Tối đa <see cref="MaxStates"/> kịch bản, mới nhất trước; không có kết luận chung.
/// </summary>
public static class ScenarioStateDetector
{
    public const int MinBars = 56;
    public const int MaxStates = 2;
    public const int StaleAfterTradingDays = 3;

    public static ScenarioDetection Detect(IReadOnlyList<StockPriceData> input, DateTimeOffset? asOf = null)
    {
        var bars = input.OrderBy(b => b.Date).ToList();
        if (bars.Count < MinBars) return None("insufficient-history", "Chưa đủ lịch sử để xét kịch bản (cần ít nhất 56 phiên).");
        if (bars.Any(b => !b.IsAdjusted)) return None("unadjusted", "Chuỗi giá chưa điều chỉnh theo sự kiện quyền nên không xét kịch bản.");
        if (asOf != null && WeekdaysBetween(bars[^1].Date, asOf.Value.UtcDateTime.Date) > StaleAfterTradingDays)
            return None("stale", "Phiên cuối của chuỗi giá đã cũ (hơn 3 ngày giao dịch) nên không xét kịch bản.");

        var states = Order(ScenarioTimeline.Build(bars).ActiveAt(bars.Count - 1));
        return states.Count > 0
            ? new ScenarioDetection { States = states }
            : None("no-scenario", "Hiện không ở kịch bản nào có thống kê.");
    }

    /// <summary>Mới nhất (tuổi nhỏ) trước; cùng tuổi thì theo thứ tự cố định của <see cref="ScenarioKeys.All"/>; giữ tối đa <see cref="MaxStates"/>.</summary>
    public static List<ScenarioState> Order(IEnumerable<ScenarioState> states)
    {
        var order = ScenarioKeys.All.ToList();
        return states.OrderBy(s => s.AgeSessions).ThenBy(s => order.IndexOf(s.Key)).Take(MaxStates).ToList();
    }

    private static ScenarioDetection None(string reason, string text) => new() { Reason = reason, ReasonText = text };

    /// <summary>Số ngày thứ Hai đến thứ Sáu trong (from, to]; ngày lễ không được tính riêng.</summary>
    private static int WeekdaysBetween(DateTime from, DateTime to)
    {
        var count = 0;
        for (var d = from.Date.AddDays(1); d <= to.Date; d = d.AddDays(1))
            if (d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)) count++;
        return count;
    }
}

/// <summary>Chữ hiển thị của từng kịch bản (tiếng Việt có dấu). Số giá viết theo kiểu Việt Nam, tối đa hai số lẻ.</summary>
internal static class ScenarioTexts
{
    private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");

    public static string Fmt(decimal v) => v.ToString("0.##", Vi);

    public static ScenarioState ToState(ScenarioInstance i, IReadOnlyList<StockPriceData> bars, int t)
    {
        var age = t - i.SignalIndex;
        var left = Math.Max(0, ScenarioTimeline.Window - age);
        var watch = left > 0 ? $"còn {left} phiên theo dõi." : "hết cửa sổ 5 phiên theo dõi.";
        var n = i.Key == ScenarioKeys.Breakout55 ? 55 : 20;
        var (title, definition, rule, sessionsLeft) = i.Key switch
        {
            ScenarioKeys.Breakout20 or ScenarioKeys.Breakout55 => (
                $"Vừa vượt đỉnh {n} phiên",
                $"Giá đóng cửa vượt đỉnh cao nhất của {n} phiên trước (nến phá vỡ đầu tiên) và chưa có phiên nào đóng cửa trở lại dưới đỉnh đó.",
                $"Kịch bản sai (thành bẫy tăng giá) nếu đóng cửa dưới {Fmt(i.Level)}; {watch}",
                (int?)left),
            ScenarioKeys.FailedBreakout => (
                "Bẫy tăng giá (phá vỡ thất bại)",
                "Giá đóng cửa vượt đỉnh 20 phiên rồi đóng cửa trở lại dưới đỉnh đó trong 5 phiên.",
                $"Kịch bản sai nếu đóng cửa lại trên {Fmt(i.Level)}.",
                (int?)null),
            ScenarioKeys.Breakdown20 => (
                "Vừa thủng đáy 20 phiên",
                "Giá đóng cửa thủng đáy thấp nhất của 20 phiên trước (nến thủng đầu tiên) và chưa đóng cửa lại trên đáy đó.",
                $"Kịch bản sai nếu đóng cửa lại trên {Fmt(i.Level)} (khi đó thành bẫy giảm giá); {watch}",
                (int?)left),
            _ => (
                "Bẫy giảm giá (thủng đáy rồi lấy lại)",
                "Giá đóng cửa thủng đáy 20 phiên rồi đóng cửa lại trên đáy đó trong 5 phiên; tín hiệu là phiên lấy lại, biết ngay ở phiên đó.",
                $"Kịch bản sai nếu giá chạm {Fmt(i.InvalidationLevel)}.",
                (int?)null)
        };
        return new ScenarioState
        {
            Key = i.Key, TitleVi = title, AgeSessions = age, Bucket = age == 0 ? "0" : "1-5", SignalDate = bars[i.SignalIndex].Date,
            Level = i.Level, InvalidationLevel = i.InvalidationLevel, InvalidationRule = rule, Definition = definition, SessionsLeftInWindow = sessionsLeft
        };
    }
}
