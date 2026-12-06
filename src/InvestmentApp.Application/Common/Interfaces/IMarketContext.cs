using InvestmentApp.Application.MarketData.Screener;

namespace InvestmentApp.Application.Interfaces;

/// <summary>
/// Bối cảnh thị trường (VN-Index) cho bộ sàng lọc. Không bao giờ ném lỗi nguồn: không dùng được thì trả <see cref="MarketContext.Unavailable"/> (đóng, không đoán).
/// </summary>
public interface IMarketContextService
{
    Task<MarketContext> GetAsync(CancellationToken ct = default);

    /// <summary>
    /// Bối cảnh VÀ nến VN-Index (điểm chỉ số, đã qua <see cref="InvestmentApp.Application.MarketData.Index.IndexBarScaling"/>) từ CÙNG một lần đọc nguồn:
    /// phép so sánh mã với thị trường dùng lại nến này, không đọc nguồn lần hai. Bối cảnh không dùng được thì <see cref="MarketSnapshot.Bars"/> rỗng (so sánh cũng đóng).
    /// </summary>
    Task<MarketSnapshot> GetSnapshotAsync(CancellationToken ct = default);
}

/// <summary>Bối cảnh VN-Index kèm nến ngày (điểm, tăng dần theo ngày) đã dùng để tính ra nó; rỗng khi bối cảnh không dùng được.</summary>
public sealed record MarketSnapshot(MarketContext Context, IReadOnlyList<StockPriceData> Bars);
