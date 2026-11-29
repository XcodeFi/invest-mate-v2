using System.Text.RegularExpressions;
using InvestmentApp.Application.Common;

namespace InvestmentApp.Application.MarketData.Flow;

/// <summary>Luật ghi mối quan tâm tới mã (hàm thuần, test được): ghi ít để xem một mã không thành một lần ghi DB mỗi request.</summary>
public static partial class FlowInterestPolicy
{
    /// <summary>Số ngày một lần xem/yêu cầu còn tính là "gần đây" khi chọn mã theo dõi.</summary>
    public const int WindowDays = 14;

    [GeneratedRegex("^[A-Z0-9]{3,10}$")]
    private static partial Regex SymbolPattern();

    /// <summary>Cùng luật với nguồn dòng tiền: 3 đến 10 ký tự chữ hoa hoặc số.</summary>
    public static bool IsValidSymbol(string? symbol) => SymbolPattern().IsMatch((symbol ?? string.Empty).Trim().ToUpperInvariant());

    /// <summary>Ghi "đã xem" chỉ khi chưa có hoặc giá trị đang lưu cũ hơn một ngày.</summary>
    public static bool ShouldTouchViewed(DateTime? storedUtc, DateTime nowUtc)
        => storedUtc is null || nowUtc - storedUtc.Value > TimeSpan.FromDays(1);

    /// <summary>Ghi "yêu cầu" tối đa một lần mỗi ngày LỊCH Việt Nam.</summary>
    public static bool ShouldRequest(DateTime? storedUtc, DateTime nowUtc)
        => storedUtc is null || VietnamDate.DayOf(storedUtc.Value) < VietnamDate.DayOf(nowUtc);
}
