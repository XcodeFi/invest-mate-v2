using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Flow;
using InvestmentApp.Domain.Entities;

namespace InvestmentApp.Infrastructure.Services.Flow;

/// <summary>
/// Mã theo dõi dòng tiền theo tầng: (1) vị thế đang mở (mua ròng dương), (2) mọi watchlist chưa xoá, (3) mã có người xem hoặc yêu cầu trong 14 ngày gần đây (mới xem nhất trước).
/// Bỏ trùng (giữ tầng thấp nhất), cắt ở <c>max</c> (tầng cao bị cắt trước). KHÔNG còn rổ VN30 mặc định: mã ngoài ba tầng này được lấy theo yêu cầu khi có người xem.
/// </summary>
public class FlowTrackedSymbols : IFlowTrackedSymbols
{
    private readonly IWatchlistRepository _watchlists;
    private readonly ITradeRepository _trades;
    private readonly IFlowSymbolInterest _interest;
    private readonly TimeProvider _time;

    public FlowTrackedSymbols(IWatchlistRepository watchlists, ITradeRepository trades, IFlowSymbolInterest interest, TimeProvider time)
    {
        _watchlists = watchlists;
        _trades = trades;
        _interest = interest;
        _time = time;
    }

    /// <summary>Số chỗ tối đa dành riêng cho mã được yêu cầu (tầng ba) khi tầng một và hai đã đầy.</summary>
    public const int ReservedForRequests = 5;

    public async Task<IReadOnlyList<FlowTrackedSymbol>> GetAsync(int max, CancellationToken ct = default)
    {
        if (max <= 0) return Array.Empty<FlowTrackedSymbol>();

        var since = _time.GetUtcNow().UtcDateTime.AddDays(-FlowInterestPolicy.WindowDays);
        var interest = await LoadInterestAsync(since, ct);
        var requested = new HashSet<string>(interest.Where(i => i.RequestedAt >= since).Select(i => i.Symbol), StringComparer.Ordinal);

        var result = new List<FlowTrackedSymbol>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        void Add(string symbol, int tier)
        {
            if (seen.Add(symbol)) result.Add(new FlowTrackedSymbol(symbol, tier, requested.Contains(symbol)));
        }

        var open = (await _trades.GetAllAsync(ct))
            .GroupBy(t => Normalize(t.Symbol))
            .Where(g => g.Key != null && g.Sum(t => t.TradeType == TradeType.BUY ? t.Quantity : -t.Quantity) > 0)
            .Select(g => g.Key!)
            .OrderBy(s => s, StringComparer.Ordinal);
        foreach (var s in open) Add(s, 1);

        var watch = (await _watchlists.GetAllAsync(ct))
            .Where(w => !w.IsDeleted)
            .SelectMany(w => w.Items)
            .Select(i => Normalize(i.Symbol))
            .Where(s => s != null)
            .OrderBy(s => s, StringComparer.Ordinal);
        foreach (var s in watch) Add(s!, 2);

        // Chỗ dành riêng: mã được yêu cầu mà chưa nằm ở tầng một hay hai luôn có chỗ dù hai tầng đó đã đầy, tối đa ReservedForRequests chỗ.
        // Không có yêu cầu thì hai tầng giữ đủ `max`. Quá ReservedForRequests yêu cầu mới khi hai tầng đầy thì phần dư chờ (ADR-0023).
        var waiting = interest.Count(i => requested.Contains(i.Symbol) && !seen.Contains(i.Symbol));
        var head = result.Take(Math.Max(0, max - Math.Min(ReservedForRequests, waiting))).ToList();
        var kept = new HashSet<string>(head.Select(h => h.Symbol), StringComparer.Ordinal);

        // Tầng ba: mã đã yêu cầu trước (đang chờ dữ liệu), rồi lần quan tâm gần nhất, rồi theo mã.
        foreach (var i in interest.OrderByDescending(i => requested.Contains(i.Symbol)).ThenByDescending(i => Latest(i)).ThenBy(i => i.Symbol, StringComparer.Ordinal))
        {
            if (head.Count >= max) break;
            if (kept.Add(i.Symbol)) head.Add(new FlowTrackedSymbol(i.Symbol, 3, requested.Contains(i.Symbol)));
        }

        return head;
    }

    /// <summary>Kho mối quan tâm hỏng thì vị thế và watchlist vẫn được theo dõi (chỉ mất tầng ba), không làm hỏng cả lượt.</summary>
    private async Task<IReadOnlyList<FlowInterest>> LoadInterestAsync(DateTime since, CancellationToken ct)
    {
        try
        {
            return (await _interest.GetRecentAsync(since, ct))
                .Select(i => i with { Symbol = Normalize(i.Symbol) ?? string.Empty })
                .Where(i => i.Symbol.Length > 0 && Latest(i) >= since)
                .ToList();
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { return Array.Empty<FlowInterest>(); }
    }

    private static DateTime Latest(FlowInterest i) => new[] { i.LastViewedAt ?? DateTime.MinValue, i.RequestedAt ?? DateTime.MinValue }.Max();

    private static string? Normalize(string? s)
    {
        var t = s?.Trim().ToUpperInvariant();
        return string.IsNullOrEmpty(t) ? null : t;
    }
}
