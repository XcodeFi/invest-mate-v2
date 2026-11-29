using InvestmentApp.Application.Interfaces;
using InvestmentApp.Domain.Constants;
using InvestmentApp.Domain.Entities;

namespace InvestmentApp.Infrastructure.Services.Flow;

/// <summary>VN30 trước (thứ tự rổ), rồi mã trong mọi watchlist chưa xoá, rồi mã còn vị thế mở (mua ròng dương) — bỏ trùng, cắt ở <c>max</c>.</summary>
public class FlowTrackedSymbols : IFlowTrackedSymbols
{
    private readonly IWatchlistRepository _watchlists;
    private readonly ITradeRepository _trades;

    public FlowTrackedSymbols(IWatchlistRepository watchlists, ITradeRepository trades)
    {
        _watchlists = watchlists;
        _trades = trades;
    }

    public async Task<IReadOnlyList<string>> GetAsync(int max, CancellationToken ct = default)
    {
        if (max <= 0) return Array.Empty<string>();

        var result = new List<string>(Vn30Basket.Symbols);
        var seen = new HashSet<string>(result, StringComparer.Ordinal);

        var watch = (await _watchlists.GetAllAsync(ct))
            .Where(w => !w.IsDeleted)
            .SelectMany(w => w.Items)
            .Select(i => Normalize(i.Symbol));
        foreach (var s in watch.Where(s => s != null).OrderBy(s => s, StringComparer.Ordinal))
            if (seen.Add(s!)) result.Add(s!);

        var open = (await _trades.GetAllAsync(ct))
            .GroupBy(t => Normalize(t.Symbol))
            .Where(g => g.Key != null && g.Sum(t => t.TradeType == TradeType.BUY ? t.Quantity : -t.Quantity) > 0)
            .Select(g => g.Key!)
            .OrderBy(s => s, StringComparer.Ordinal);
        foreach (var s in open)
            if (seen.Add(s)) result.Add(s);

        return result.Take(max).ToList();
    }

    private static string? Normalize(string? s)
    {
        var t = s?.Trim().ToUpperInvariant();
        return string.IsNullOrEmpty(t) ? null : t;
    }
}
