using InvestmentApp.Application.Interfaces;

namespace InvestmentApp.Application.InvestmentTree;

public static class VnIndexMonth
{
    /// <summary>% đổi của VN-Index trong tháng: đóng cửa mới nhất so với đóng cửa cuối tháng trước. Null khi thiếu nến của một trong hai.</summary>
    public static decimal? Change(IReadOnlyList<StockPriceData> bars, DateTime vnToday)
    {
        if (bars.Count == 0) return null;
        var monthStart = TreeCalendar.StartOfMonth(vnToday);
        var ordered = bars.OrderBy(b => b.Date).ToList();
        var last = ordered[^1];
        if (last.Date.Date < monthStart) return null;
        var prev = ordered.LastOrDefault(b => b.Date.Date < monthStart);
        if (prev == null || prev.Close <= 0) return null;
        return Math.Round((last.Close / prev.Close - 1m) * 100m, 2);
    }
}
