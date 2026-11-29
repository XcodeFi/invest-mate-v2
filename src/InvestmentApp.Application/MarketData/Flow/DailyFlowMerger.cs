using InvestmentApp.Application.Interfaces;

namespace InvestmentApp.Application.MarketData.Flow;

/// <summary>
/// Gộp ba nguồn dòng tiền theo ngày và gộp vào chuỗi đã lưu. Hàm thuần.
/// Ngày thiếu ở một nguồn thì trường của nguồn đó là <c>null</c>, KHÔNG bao giờ điền 0.
/// </summary>
public static class DailyFlowMerger
{
    public static IReadOnlyList<DailyFlowBar> Join(
        IEnumerable<ForeignFlowRow> foreign, IEnumerable<ProprietaryFlowRow> prop, IEnumerable<MarketDayRow> market)
    {
        var bars = new Dictionary<DateTime, DailyFlowBar>();
        DailyFlowBar Get(DateTime d) => bars.TryGetValue(d.Date, out var b) ? b : new DailyFlowBar { Date = d.Date };

        foreach (var r in foreign)
            bars[r.Date.Date] = Get(r.Date) with
            {
                ForeignBuyVal = r.BuyVal, ForeignSellVal = r.SellVal, ForeignNetVal = r.NetVal, ForeignNetQty = r.NetQty, ForeignOwnPct = r.OwnPct
            };
        foreach (var r in prop)
            bars[r.Date.Date] = Get(r.Date) with { PropBuyVal = r.BuyVal, PropSellVal = r.SellVal, PropNetVal = r.BuyVal - r.SellVal };
        foreach (var r in market)
            bars[r.Date.Date] = Get(r.Date) with
            {
                MatchedQty = r.MatchedQty, MatchedVal = r.MatchedVal, PutThroughQty = r.PutThroughQty, PutThroughVal = r.PutThroughVal
            };

        return bars.Values.OrderBy(b => b.Date).ToList();
    }

    /// <summary>
    /// Thêm các ngày mới vào chuỗi đã lưu, gộp theo ngày: trường nào bản mới có thì ghi đè, trường bản mới không có thì giữ bản cũ
    /// (một nguồn tạm thiếu một ngày không được xoá số đã lưu). Giữ tối đa <paramref name="maxBars"/> ngày mới nhất.
    /// </summary>
    public static IReadOnlyList<DailyFlowBar> MergeInto(IReadOnlyList<DailyFlowBar> existing, IEnumerable<DailyFlowBar> incoming, int maxBars)
    {
        var map = existing.ToDictionary(b => b.Date.Date);
        foreach (var n in incoming)
        {
            if (!map.TryGetValue(n.Date.Date, out var o)) { map[n.Date.Date] = n with { Date = n.Date.Date }; continue; }
            map[n.Date.Date] = new DailyFlowBar
            {
                Date = n.Date.Date,
                ForeignBuyVal = n.ForeignBuyVal ?? o.ForeignBuyVal,
                ForeignSellVal = n.ForeignSellVal ?? o.ForeignSellVal,
                ForeignNetVal = n.ForeignNetVal ?? o.ForeignNetVal,
                ForeignNetQty = n.ForeignNetQty ?? o.ForeignNetQty,
                ForeignOwnPct = n.ForeignOwnPct ?? o.ForeignOwnPct,
                PropBuyVal = n.PropBuyVal ?? o.PropBuyVal,
                PropSellVal = n.PropSellVal ?? o.PropSellVal,
                PropNetVal = n.PropNetVal ?? o.PropNetVal,
                PutThroughQty = n.PutThroughQty ?? o.PutThroughQty,
                PutThroughVal = n.PutThroughVal ?? o.PutThroughVal,
                MatchedQty = n.MatchedQty ?? o.MatchedQty,
                MatchedVal = n.MatchedVal ?? o.MatchedVal
            };
        }
        return map.Values.OrderBy(b => b.Date).TakeLast(maxBars).ToList();
    }
}
