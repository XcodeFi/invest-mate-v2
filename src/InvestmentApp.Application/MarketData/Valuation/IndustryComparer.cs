using InvestmentApp.Application.MarketData.Screener;

namespace InvestmentApp.Application.MarketData.Valuation;

/// <summary>Ngưỡng so sánh trong ngành; đặt tên để test khoá giá trị mặc định.</summary>
public sealed class ValuationOptions
{
    /// <summary>Số mã tối thiểu trong nhóm SAU khi loại các giá trị không dùng được; ít hơn thì "ngành quá ít mã để so".</summary>
    public int MinPeers { get; init; } = 5;

    /// <summary>P/E 4 quý chỉ so khi nằm trong (0, MaxPe]; lỗ (≤ 0) hoặc quá cao (&gt; MaxPe) bị loại khỏi tập so.</summary>
    public decimal MaxPe { get; init; } = 100m;

    /// <summary>Biến động YoY vượt ngưỡng này (theo giá trị tuyệt đối, %) được gắn "biến động rất lớn".</summary>
    public decimal HugeChangePct { get; init; } = 300m;

    /// <summary>Cơ sở so sánh có giá trị tuyệt đối không lớn hơn ngưỡng này (tỷ đồng) coi như ≈ 0: không tính %.</summary>
    public decimal TinyBaseBn { get; init; } = 0.5m;
}

/// <summary>Một chỉ số của một mã so với nhóm ngành của nó. Chỉ có số đo và vị trí, không có điểm hay kết luận.</summary>
public sealed class IndustryMetricComparison
{
    /// <summary><c>pe4q</c>, <c>pb4q</c>, <c>roe</c> hoặc <c>marketCap</c>.</summary>
    public string Key { get; init; } = "";
    public decimal? Value { get; init; }

    /// <summary>Số mã dùng được trong nhóm cho chỉ số này (sau khi loại), gồm cả chính mã.</summary>
    public int PeerCount { get; init; }

    /// <summary>Có đủ mã để so và giá trị của mã nằm trong tập so không.</summary>
    public bool Comparable { get; init; }

    /// <summary>Lý do không so được (khi <see cref="Comparable"/> = false): <c>not_applicable_loss</c>, <c>out_of_range</c>, <c>no_value</c>, <c>too_few_peers</c>.</summary>
    public string? Reason { get; init; }

    public decimal? Median { get; init; }
    public decimal? P25 { get; init; }
    public decimal? P75 { get; init; }

    /// <summary>Vị trí trong ngành 0–100 (số phần trăm mã trong tập so có giá trị thấp hơn, hoà tính một nửa). 20 nghĩa là thấp hơn khoảng 80% mã cùng ngành.</summary>
    public int? Percentile { get; init; }

    /// <summary>Chênh so với trung vị ngành, % ((giá trị / trung vị − 1) × 100).</summary>
    public decimal? VsMedianPct { get; init; }
}

public sealed class IndustryComparison
{
    public string? Group { get; init; }

    /// <summary>Số mã có mã nhóm này trong toàn bộ kho dữ liệu.</summary>
    public int GroupSize { get; init; }

    /// <summary>Nhóm tài chính (mã bắt đầu bằng 8): dẫn bằng P/B, P/E ít ý nghĩa hơn.</summary>
    public bool IsFinance { get; init; }

    public bool HasGroup { get; init; }
    public List<IndustryMetricComparison> Metrics { get; init; } = new();

    /// <summary>Vốn hoá lớn thứ <see cref="CapRank"/> trong <see cref="GroupSize"/> mã của ngành (1 = lớn nhất); null khi không có nhóm.</summary>
    public int? CapRank { get; init; }
}

/// <summary>
/// So sánh một mã với ngành của nó, tính từ chính kho dữ liệu sàng lọc trong bộ nhớ (không thêm lệnh gọi nào). Hàm thuần.
/// Nhóm so sánh = đúng mã ngành như nguồn trả, không gộp, không đoán cấp cha; không đủ mã sau khi loại thì không so.
/// </summary>
public static class IndustryComparer
{
    public static IReadOnlyDictionary<string, IndustryComparison> CompareAll(IReadOnlyList<ScreenerRow> universe, ValuationOptions? options = null)
    {
        options ??= new ValuationOptions();
        var byGroup = universe.Where(r => !string.IsNullOrWhiteSpace(r.IcbGroup)).GroupBy(r => r.IcbGroup!.Trim(), StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
        var stats = byGroup.ToDictionary(kv => kv.Key, kv => BuildStats(kv.Value, options), StringComparer.Ordinal);

        var result = new Dictionary<string, IndustryComparison>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in universe)
        {
            var group = string.IsNullOrWhiteSpace(row.IcbGroup) ? null : row.IcbGroup!.Trim();
            result[row.Symbol] = group == null ? new IndustryComparison { HasGroup = false } : Build(row, group, byGroup[group], stats[group], options);
        }
        return result;
    }

    public static IndustryComparison Compare(string symbol, IReadOnlyList<ScreenerRow> universe, ValuationOptions? options = null)
        => CompareAll(universe, options).TryGetValue(symbol, out var c) ? c : new IndustryComparison { HasGroup = false };

    private sealed record GroupStats(Dictionary<string, List<decimal>> Sets);

    private static decimal? Pe(ScreenerRow r, ValuationOptions o) => r.Pe4Q is > 0 && r.Pe4Q <= o.MaxPe ? r.Pe4Q : null;
    private static decimal? Pb(ScreenerRow r) => r.Pb4Q is > 0 ? r.Pb4Q : null;

    /// <summary>ROE đúng bằng 0 là "chưa có số" của nguồn (đo 29/11: 399 trên 1.827 mã), không phải kết quả: bỏ khỏi tập so.</summary>
    private static decimal? Roe(ScreenerRow r) => r.Roe is { } v && v != 0 ? v : null;

    private static GroupStats BuildStats(List<ScreenerRow> rows, ValuationOptions o) => new(new Dictionary<string, List<decimal>>
    {
        ["pe4q"] = rows.Select(r => Pe(r, o)).Where(v => v.HasValue).Select(v => v!.Value).OrderBy(v => v).ToList(),
        ["pb4q"] = rows.Select(Pb).Where(v => v.HasValue).Select(v => v!.Value).OrderBy(v => v).ToList(),
        ["roe"] = rows.Select(Roe).Where(v => v.HasValue).Select(v => v!.Value).OrderBy(v => v).ToList(),
        ["marketCap"] = rows.Select(r => r.MarketCapBn).OrderBy(v => v).ToList(),
    });

    private static IndustryComparison Build(ScreenerRow row, string group, List<ScreenerRow> members, GroupStats stats, ValuationOptions o)
    {
        var metrics = new List<IndustryMetricComparison>
        {
            Metric("pe4q", Shown(row.Pe4Q), Pe(row, o), stats, o, row.Pe4Q is < 0 ? "not_applicable_loss" : row.Pe4Q > o.MaxPe ? "out_of_range" : null),
            Metric("pb4q", Shown(row.Pb4Q), Pb(row), stats, o, row.Pb4Q is < 0 ? "not_applicable_loss" : null),
            Metric("roe", Shown(row.Roe), Roe(row), stats, o, null),
            Metric("marketCap", row.MarketCapBn, row.MarketCapBn, stats, o, null),
        };
        var rank = 1 + members.Count(m => m.MarketCapBn > row.MarketCapBn);
        return new IndustryComparison
        {
            Group = group, GroupSize = members.Count, HasGroup = true, IsFinance = group.StartsWith('8'),
            Metrics = metrics, CapRank = rank
        };
    }

    private static IndustryMetricComparison Metric(string key, decimal? shown, decimal? usable, GroupStats stats, ValuationOptions o, string? unusableReason)
    {
        var set = stats.Sets[key];
        if (set.Count < o.MinPeers)
            return new IndustryMetricComparison { Key = key, Value = shown, PeerCount = set.Count, Comparable = false, Reason = "too_few_peers" };
        if (usable == null)
            return new IndustryMetricComparison { Key = key, Value = shown, PeerCount = set.Count, Comparable = false, Reason = unusableReason ?? "no_value" };

        var median = Quantile(set, 0.5m);
        return new IndustryMetricComparison
        {
            Key = key, Value = shown, PeerCount = set.Count, Comparable = true,
            Median = Round(median), P25 = Round(Quantile(set, 0.25m)), P75 = Round(Quantile(set, 0.75m)),
            Percentile = MidRankPercentile(set, usable.Value),
            VsMedianPct = median > 0 ? Round((usable.Value / median - 1) * 100) : null
        };
    }

    /// <summary>0 từ nguồn nghĩa là chưa có số: hiển thị là vắng mặt (null), không phải 0.</summary>
    private static decimal? Shown(decimal? v) => v is 0 ? null : v;

    private static decimal Round(decimal v) => Math.Round(v, 2);

    /// <summary>Phân vị tuyến tính (kiểu 7 của R/Excel PERCENTILE.INC) trên dãy đã sắp tăng.</summary>
    public static decimal Quantile(IReadOnlyList<decimal> sorted, decimal q)
    {
        if (sorted.Count == 0) throw new ArgumentException("rỗng", nameof(sorted));
        if (sorted.Count == 1) return sorted[0];
        var pos = (sorted.Count - 1) * q;
        var lo = (int)Math.Floor(pos);
        var hi = Math.Min(lo + 1, sorted.Count - 1);
        return sorted[lo] + (sorted[hi] - sorted[lo]) * (pos - lo);
    }

    /// <summary>100 × (số mã thấp hơn + một nửa số mã bằng) / n, làm tròn; giá trị của chính mã đã nằm trong tập.</summary>
    public static int MidRankPercentile(IReadOnlyList<decimal> sorted, decimal value)
    {
        var less = sorted.Count(v => v < value);
        var equal = sorted.Count(v => v == value);
        return (int)Math.Round(100m * (less + equal / 2m) / sorted.Count, MidpointRounding.AwayFromZero);
    }
}
