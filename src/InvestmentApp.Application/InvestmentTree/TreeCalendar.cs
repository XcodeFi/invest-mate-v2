namespace InvestmentApp.Application.InvestmentTree;

/// <summary>Lịch Việt Nam (UTC+7) cho các mốc tháng/quý/năm của cây. Đổi múi giờ dùng <see cref="InvestmentApp.Application.Common.VietnamDate"/>.</summary>
public static class TreeCalendar
{
    /// <summary>12 tháng tròn kết thúc ngày cuối tháng trước; <c>From</c> là ngày cuối tháng cách đó 12 tháng (mốc đầu, không tính vào cửa sổ).</summary>
    public static (DateTime From, DateTime To) Window12(DateTime vnToday)
    {
        var monthStart = StartOfMonth(vnToday);
        return (monthStart.AddMonths(-12).AddDays(-1), monthStart.AddDays(-1));
    }

    public static DateTime StartOfMonth(DateTime d) => new(d.Year, d.Month, 1);
    public static DateTime StartOfQuarter(DateTime d) => new(d.Year, (d.Month - 1) / 3 * 3 + 1, 1);
    public static DateTime StartOfYear(DateTime d) => new(d.Year, 1, 1);
}
