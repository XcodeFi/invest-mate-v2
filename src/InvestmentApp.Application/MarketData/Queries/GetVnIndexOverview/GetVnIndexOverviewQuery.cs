using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Screener;
using MediatR;

namespace InvestmentApp.Application.MarketData.Queries.GetVnIndexOverview;

/// <summary>Trạng thái VN-Index (bối cảnh thị trường) kèm sự kiện gần đây ghi cho chỉ số. Dữ liệu công khai, không gắn người dùng.</summary>
public class GetVnIndexOverviewQuery : IRequest<VnIndexOverview>
{
}

public sealed class VnIndexOverview
{
    public MarketContext Context { get; init; } = null!;
    public IReadOnlyList<VnIndexEventDto> Events { get; init; } = Array.Empty<VnIndexEventDto>();

    /// <summary>Vì sao danh sách sự kiện trống (chưa có nguồn tin cho chỉ số); null khi có sự kiện.</summary>
    public string? EventsNote { get; init; }
}

public sealed class VnIndexEventDto
{
    public DateTime EventDate { get; init; }
    public string EventType { get; init; } = "";
    public string Title { get; init; } = "";
    public string? Description { get; init; }
    public string? Source { get; init; }
}

public class GetVnIndexOverviewQueryHandler : IRequestHandler<GetVnIndexOverviewQuery, VnIndexOverview>
{
    public const string IndexSymbol = "VNINDEX";
    public const int EventDays = 30;
    public const int MaxEvents = 10;
    public const string NoEventsNote = "Chưa có sự kiện nào ghi cho VN-Index trong 30 ngày; nguồn tin sự kiện hiện chỉ có theo mã cổ phiếu, chưa có cho chỉ số.";

    private readonly IMarketContextService _market;
    private readonly IMarketEventRepository _events;
    private readonly TimeProvider _time;

    public GetVnIndexOverviewQueryHandler(IMarketContextService market, IMarketEventRepository events, TimeProvider time)
    {
        _market = market;
        _events = events;
        _time = time;
    }

    public async Task<VnIndexOverview> Handle(GetVnIndexOverviewQuery request, CancellationToken ct)
    {
        var context = await _market.GetAsync(ct);

        var now = _time.GetUtcNow().UtcDateTime;
        var list = new List<VnIndexEventDto>();
        try
        {
            var found = await _events.GetBySymbolAsync(IndexSymbol, now.AddDays(-EventDays), now, ct);
            list = found.OrderByDescending(e => e.EventDate).Take(MaxEvents).Select(e => new VnIndexEventDto
            {
                EventDate = e.EventDate, EventType = e.EventType.ToString(), Title = e.Title, Description = e.Description, Source = e.Source
            }).ToList();
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { /* kho sự kiện lỗi: vẫn trả bối cảnh, danh sách trống kèm ghi chú */ }

        return new VnIndexOverview { Context = context, Events = list, EventsNote = list.Count == 0 ? NoEventsNote : null };
    }
}
