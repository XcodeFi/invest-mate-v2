using System.ComponentModel;
using InvestmentApp.Application.Snapshots.Queries.CompareSnapshots;
using InvestmentApp.Application.Snapshots.Queries.GetSnapshotAtDate;
using InvestmentApp.Application.Snapshots.Queries.GetSnapshotRange;
using MediatR;
using Microsoft.AspNetCore.Http;
using ModelContextProtocol.Server;

namespace InvestmentApp.Api.Mcp;

/// <summary>Danh sách ảnh chụp trong khoảng, kèm tổng số để agent biết đã bị cắt hay chưa.</summary>
public record SnapshotRangeResult(int Total, int Returned, IReadOnlyList<SnapshotDto> Snapshots);

/// <summary>
/// Ảnh chụp danh mục theo ngày (chỉ đọc). Cùng query với REST <c>SnapshotsController</c>; chủ danh mục
/// được kiểm trong handler (danh mục lạ hoặc của người khác: null / danh sách rỗng / lỗi, tuỳ query).
/// </summary>
[McpServerToolType]
public static class SnapshotTools
{
    private const int DefaultLastN = 120;
    private const int MaxLastN = 366;

    [McpServerTool(Name = "get_snapshot_at_date", ReadOnly = true)]
    [Description("Ảnh chụp danh mục tại MỘT ngày: tổng giá trị, tiền mặt, giá trị đang đầu tư, lãi/lỗ chưa và đã thực hiện, lợi suất ngày và luỹ kế, từng vị thế. Null nếu danh mục không phải của bạn hoặc chưa có ảnh chụp ngày đó.")]
    public static async Task<SnapshotDto?> GetSnapshotAtDate(
        [Description("ID danh mục (lấy từ list_portfolios).")] string portfolioId,
        [Description("Ngày cần xem, YYYY-MM-DD.")] DateTime date,
        IMediator mediator, IHttpContextAccessor http, CancellationToken ct)
        => await mediator.Send(new GetSnapshotAtDateQuery { UserId = http.GetUserId(), PortfolioId = portfolioId, Date = date }, ct);

    [McpServerTool(Name = "get_snapshot_range", ReadOnly = true)]
    [Description("Các ảnh chụp danh mục trong một khoảng ngày (dòng thời gian giá trị). Bỏ trống from/to = 3 tháng gần nhất, như màn hình web; muốn toàn bộ lịch sử thì đặt from rất xa (vd 2000-01-01). Chỉ trả lastN ảnh chụp GẦN NHẤT (mặc định 120, tối đa 366); total là số ảnh chụp thực có trong khoảng. Danh mục không phải của bạn cho danh sách rỗng.")]
    public static async Task<SnapshotRangeResult> GetSnapshotRange(
        [Description("ID danh mục (lấy từ list_portfolios).")] string portfolioId,
        IMediator mediator, IHttpContextAccessor http, CancellationToken ct,
        [Description("Từ ngày, YYYY-MM-DD (bỏ trống = 3 tháng trước).")] DateTime? from = null,
        [Description("Đến ngày, YYYY-MM-DD (bỏ trống = hôm nay).")] DateTime? to = null,
        [Description("Số ảnh chụp gần nhất cần trả, 1 đến 366 (bỏ trống = 120).")] int? lastN = null)
    {
        var list = await mediator.Send(new GetSnapshotRangeQuery
        {
            UserId = http.GetUserId(),
            PortfolioId = portfolioId,
            From = from ?? DateTime.UtcNow.AddMonths(-3),
            To = to ?? DateTime.UtcNow
        }, ct);

        var n = Math.Clamp(lastN ?? DefaultLastN, 1, MaxLastN);
        var tail = list.OrderBy(s => s.SnapshotDate).TakeLast(n).ToList();
        return new SnapshotRangeResult(list.Count, tail.Count, tail);
    }

    [McpServerTool(Name = "compare_snapshots", ReadOnly = true)]
    [Description("So sánh ảnh chụp danh mục ở hai ngày: giá trị thay đổi, % thay đổi, chênh lệch lợi suất luỹ kế. Ngày không có ảnh chụp thì phía đó là null. Danh mục không phải của bạn bị từ chối.")]
    public static async Task<SnapshotComparisonDto> CompareSnapshots(
        [Description("ID danh mục (lấy từ list_portfolios).")] string portfolioId,
        [Description("Ngày thứ nhất, YYYY-MM-DD.")] DateTime date1,
        [Description("Ngày thứ hai, YYYY-MM-DD.")] DateTime date2,
        IMediator mediator, IHttpContextAccessor http, CancellationToken ct)
        => await mediator.Send(new CompareSnapshotsQuery { UserId = http.GetUserId(), PortfolioId = portfolioId, Date1 = date1, Date2 = date2 }, ct);
}
