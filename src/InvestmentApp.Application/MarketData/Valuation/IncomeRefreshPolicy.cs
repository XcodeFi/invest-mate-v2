namespace InvestmentApp.Application.MarketData.Valuation;

/// <summary>
/// Khi nào cần lấy lại số liệu quý của một mã. Hàm thuần theo giờ Việt Nam.
/// Chỉ lấy khi bản lưu CHƯA có quý mà đến hạn công bố (quý kết thúc cộng 45 ngày), và kiểm tra tối đa mỗi 7 ngày:
/// nguồn có thể chậm một quý (đo 29/11: mã FPT mới đến Q2/2026), nên không được lặp lại việc lấy mỗi lần xem.
/// </summary>
public static class IncomeRefreshPolicy
{
    public const int ReportingLagDays = 45;
    public const int CheckEveryDays = 7;

    /// <summary>Chỉ số quý (năm × 4 + quý − 1) mới nhất mà theo hạn công bố lẽ ra đã có tại <paramref name="todayVn"/>.</summary>
    public static int ExpectedLatestQuarterIndex(DateTime todayVn)
    {
        // Quý q của năm y kết thúc ngày cuối tháng 3q; đến hạn khi (ngày cuối quý + 45 ngày) <= hôm nay.
        for (var idx = todayVn.Year * 4 + 3; idx >= todayVn.Year * 4 - 8; idx--)
        {
            var year = idx / 4;
            var q = idx % 4 + 1;
            var end = new DateTime(year, q * 3, 1).AddMonths(1).AddDays(-1);
            if (end.AddDays(ReportingLagDays).Date <= todayVn.Date) return idx;
        }
        return todayVn.Year * 4 - 8;
    }

    public static bool ShouldRefresh(int? cachedLatestQuarterIndex, DateTime? checkedAtUtc, DateTime nowUtc)
    {
        if (cachedLatestQuarterIndex == null) return true;
        var todayVn = nowUtc.AddHours(7);
        if (cachedLatestQuarterIndex.Value >= ExpectedLatestQuarterIndex(todayVn)) return false;
        return checkedAtUtc == null || nowUtc - checkedAtUtc.Value >= TimeSpan.FromDays(CheckEveryDays);
    }
}
