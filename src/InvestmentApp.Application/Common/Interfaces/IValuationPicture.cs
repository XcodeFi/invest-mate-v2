using InvestmentApp.Application.MarketData.Valuation;

namespace InvestmentApp.Application.Interfaces;

/// <summary>Số liệu quý đã lưu bền của một mã, kèm lúc lấy và lúc kiểm tra gần nhất (để không kiểm tra dồn dập khi nguồn chưa có quý mới).</summary>
public sealed record CachedIncome(string Symbol, DateTime FetchedAtUtc, DateTime CheckedAtUtc, IReadOnlyList<QuarterlyIncome> Quarters, string? RevenueLabel = null,
    string Outcome = IncomeOutcome.Ok);

/// <summary>Kết quả lần kiểm gần nhất. Failed/Empty là bản ghi ÂM (không có số liệu, chỉ nhớ lúc kiểm để không gọi lại dồn dập, bền qua khởi động lại và giữa các instance).</summary>
public static class IncomeOutcome
{
    public const string Ok = "ok";
    public const string Failed = "failed";
    public const string Empty = "empty";
}

/// <summary>Số liệu quý đã đọc từ nguồn, kèm nhãn của dòng "doanh thu" theo đúng tên nguồn (ngân hàng: "Tổng doanh thu"; chứng khoán: "Doanh thu thuần về hoạt động kinh doanh").</summary>
public sealed record IncomeHistory(IReadOnlyList<QuarterlyIncome> Quarters, string? RevenueLabel);

/// <summary>Nguồn LNST và doanh thu theo quý: đúng MỘT GET báo cáo kết quả kinh doanh (view=2) cho một mã. Lỗi hoặc sai dạng là ném lỗi.</summary>
public interface IIncomeHistorySource
{
    Task<IncomeHistory> FetchAsync(string symbol, CancellationToken ct = default);
}

public interface ISymbolIncomeStore
{
    Task<CachedIncome?> GetAsync(string symbol, CancellationToken ct = default);
    Task SaveAsync(CachedIncome income, CancellationToken ct = default);
}

/// <summary>Bức tranh đắt/rẻ của MỘT mã. Chỉ gọi nguồn cho mã này (không bao giờ toả ra cả danh sách) và chỉ khi bản lưu chưa có quý mong đợi.</summary>
public interface IValuationPictureService
{
    /// <summary>null khi mã không có trong kho sàng lọc VÀ cũng không có số liệu quý.</summary>
    Task<ValuationPicture?> GetAsync(string symbol, CancellationToken ct = default);
}
