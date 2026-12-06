using InvestmentApp.Application.Common;

namespace InvestmentApp.Application.InvestmentTree;

public sealed record TreeFruitPeriods(PeriodFruit Month, PeriodFruit Quarter, PeriodFruit Year);

/// <summary>Đếm trái ngọt (bán lãi) và trái rụng (bán lỗ) theo tháng/quý/năm từ các sự kiện bán đã chốt.</summary>
public static class TreeFruit
{
    public static TreeFruitPeriods Summarize(IEnumerable<RealizedEvent> events, DateTime vnToday)
    {
        var today = vnToday.Date;
        var list = events.Where(e => VietnamDate.DayOf(e.TradeDate) <= today).ToList();
        return new TreeFruitPeriods(
            Sum(list, TreeCalendar.StartOfMonth(today)),
            Sum(list, TreeCalendar.StartOfQuarter(today)),
            Sum(list, TreeCalendar.StartOfYear(today)));
    }

    private static PeriodFruit Sum(List<RealizedEvent> events, DateTime start)
    {
        var inPeriod = events.Where(e => VietnamDate.DayOf(e.TradeDate) >= start).ToList();
        var sweet = inPeriod.Where(e => e.RealizedPnL > 0).ToList();
        var fallen = inPeriod.Where(e => e.RealizedPnL < 0).ToList();
        return new PeriodFruit
        {
            SweetCount = sweet.Count,
            SweetSum = sweet.Sum(e => e.RealizedPnL),
            FallenCount = fallen.Count,
            FallenSum = fallen.Sum(e => e.RealizedPnL),
        };
    }
}
