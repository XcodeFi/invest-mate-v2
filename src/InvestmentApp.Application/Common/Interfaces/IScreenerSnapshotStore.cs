using InvestmentApp.Application.MarketData.Screener;

namespace InvestmentApp.Application.Interfaces;

/// <summary>Bản tốt gần nhất của kho dữ liệu toàn thị trường đã lưu bền, cùng thời điểm lấy (<c>AsOf</c>).</summary>
public sealed record PersistedUniverse(IReadOnlyList<ScreenerRow> Rows, DateTimeOffset AsOf);

/// <summary>Bản tốt gần nhất của các danh sách HOSE đã lưu bền, cùng thời điểm lấy.</summary>
public sealed record PersistedHose(HoseLists Lists, DateTimeOffset AsOf);

/// <summary>
/// Kho bền cho bộ đệm của bộ sàng lọc, để instance mới khởi động (Cloud Run scale-to-zero) không phải lấy lại cả thị trường.
/// Mỗi loại một bản ghi, ghi đè khi lấy thành công. Chỉ là bản sao để khởi động nhanh, không phải nguồn sự thật:
/// người gọi nuốt lỗi của kho này (ghi cảnh báo rồi đi tiếp), bộ sàng lọc không được hỏng vì bộ đệm.
/// </summary>
public interface IScreenerSnapshotStore
{
    Task<PersistedUniverse?> GetUniverseAsync(CancellationToken ct = default);
    Task SaveUniverseAsync(PersistedUniverse universe, CancellationToken ct = default);
    Task<PersistedHose?> GetHoseAsync(CancellationToken ct = default);
    Task SaveHoseAsync(PersistedHose hose, CancellationToken ct = default);
}
