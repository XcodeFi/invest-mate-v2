namespace InvestmentApp.Application.MarketData.Valuation;

/// <summary>Một quý báo cáo kết quả kinh doanh (24hmoney financial-report view=2), đơn vị TỶ đồng. Null = nguồn không có số quý đó.</summary>
public sealed record QuarterlyIncome(int Year, int Quarter, decimal? Revenue, decimal? NetProfit)
{
    public int Index => Year * 4 + (Quarter - 1);
    public string Label => $"Q{Quarter}/{Year}";
}

/// <summary>Thay đổi của một chỉ tiêu so với kỳ cơ sở. Không bao giờ chia cho cơ sở âm hoặc ≈ 0.</summary>
public sealed class GrowthChange
{
    public decimal? Current { get; init; }
    public decimal? Base { get; init; }

    /// <summary>% thay đổi ((hiện tại / cơ sở − 1) × 100), chỉ khi cơ sở dương và đủ lớn.</summary>
    public decimal? ChangePct { get; init; }

    /// <summary>Chênh tuyệt đối (tỷ đồng), có cả khi không tính được %.</summary>
    public decimal? AbsChange { get; init; }

    /// <summary><c>ok</c>, <c>base_not_positive</c> (cơ sở ≤ 0), <c>base_tiny</c> (cơ sở ≈ 0) hoặc <c>unavailable</c> (thiếu số).</summary>
    public string Status { get; init; } = "unavailable";

    /// <summary>|% thay đổi| vượt ngưỡng "biến động rất lớn".</summary>
    public bool Huge { get; init; }
}

public sealed class IncomeGrowthResult
{
    /// <summary>Quý mới nhất có trong dữ liệu (ví dụ <c>Q2/2026</c>); null khi không có dữ liệu.</summary>
    public string? LatestQuarter { get; init; }

    public GrowthChange NetProfitQuarterYoY { get; init; } = new();
    public GrowthChange NetProfitFourQuarters { get; init; } = new();
    public GrowthChange RevenueQuarterYoY { get; init; } = new();
    public GrowthChange RevenueFourQuarters { get; init; } = new();
}

/// <summary>
/// Tăng trưởng LNST và doanh thu: quý gần nhất so với cùng quý năm trước, và 4 quý gần nhất so với 4 quý liền trước. Hàm thuần.
/// Ghép quý theo (năm, quý) chứ không theo vị trí (một quý thiếu không được làm lệch cả dãy); tổng 4 quý chỉ tính khi đủ 8 quý liên tiếp.
/// </summary>
public static class IncomeGrowth
{
    public static IncomeGrowthResult Compute(IReadOnlyList<QuarterlyIncome> quarters, ValuationOptions? options = null)
    {
        options ??= new ValuationOptions();
        var byIndex = quarters.GroupBy(q => q.Index).ToDictionary(g => g.Key, g => g.First());
        if (byIndex.Count == 0) return new IncomeGrowthResult();

        var latest = byIndex[byIndex.Keys.Max()];
        var ly = byIndex.GetValueOrDefault(latest.Index - 4);

        GrowthChange Yoy(Func<QuarterlyIncome, decimal?> pick)
            => Change(pick(latest), ly == null ? null : pick(ly), options);

        GrowthChange Four(Func<QuarterlyIncome, decimal?> pick)
        {
            var cur = Enumerable.Range(0, 4).Select(i => byIndex.GetValueOrDefault(latest.Index - i)).ToList();
            var prev = Enumerable.Range(4, 4).Select(i => byIndex.GetValueOrDefault(latest.Index - i)).ToList();
            return Change(SumAll(cur, pick), SumAll(prev, pick), options);
        }

        return new IncomeGrowthResult
        {
            LatestQuarter = latest.Label,
            NetProfitQuarterYoY = Yoy(q => q.NetProfit),
            NetProfitFourQuarters = Four(q => q.NetProfit),
            RevenueQuarterYoY = Yoy(q => q.Revenue),
            RevenueFourQuarters = Four(q => q.Revenue)
        };
    }

    private static decimal? SumAll(List<QuarterlyIncome?> qs, Func<QuarterlyIncome, decimal?> pick)
    {
        decimal total = 0;
        foreach (var q in qs)
        {
            if (q == null || pick(q) is not { } v) return null;   // thiếu một quý là không có tổng, không bao giờ coi là 0
            total += v;
        }
        return total;
    }

    public static GrowthChange Change(decimal? current, decimal? baseline, ValuationOptions options)
    {
        if (current is not { } c || baseline is not { } b) return new GrowthChange { Current = current, Base = baseline, Status = "unavailable" };

        var abs = Math.Round(c - b, 2);
        if (b <= 0) return new GrowthChange { Current = c, Base = b, AbsChange = abs, Status = "base_not_positive" };
        if (b <= options.TinyBaseBn) return new GrowthChange { Current = c, Base = b, AbsChange = abs, Status = "base_tiny" };

        var pct = Math.Round((c / b - 1) * 100, 1);
        return new GrowthChange { Current = c, Base = b, AbsChange = abs, ChangePct = pct, Status = "ok", Huge = Math.Abs(pct) > options.HugeChangePct };
    }
}
