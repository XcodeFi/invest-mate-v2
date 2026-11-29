using InvestmentApp.Application.MarketData.Screener;

namespace InvestmentApp.Application.Interfaces;

/// <summary>
/// Bối cảnh thị trường (VN-Index) cho bộ sàng lọc. Không bao giờ ném lỗi nguồn: không dùng được thì trả <see cref="MarketContext.Unavailable"/> (đóng, không đoán).
/// </summary>
public interface IMarketContextService
{
    Task<MarketContext> GetAsync(CancellationToken ct = default);
}
