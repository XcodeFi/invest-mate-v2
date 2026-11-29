using System.Globalization;

namespace InvestmentApp.Application.MarketData.Valuation;

/// <summary>
/// Bức tranh "đắt hay rẻ" của một mã: vị trí so với nhóm ngành cấp 1 và tăng trưởng LNST/doanh thu so với cùng kỳ.
/// Cố ý KHÔNG có điểm số, kết luận hay khuyến nghị; <see cref="Summary"/> chỉ ghép các sự kiện đo được.
/// </summary>
public sealed class ValuationPicture
{
    public const string GranularityNote = "So sánh thô theo nhóm ngành cấp 1; chưa có ngành chi tiết.";

    public string Symbol { get; init; } = "";
    public IndustryComparison Industry { get; init; } = new();
    public IncomeGrowthResult Growth { get; init; } = new();

    /// <summary>Các câu sự kiện đã ghép từ số đo (mỗi phần tử một sự kiện), thứ tự đã chọn theo loại nhóm.</summary>
    public List<string> Facts { get; init; } = new();

    /// <summary>Các sự kiện nối bằng " · ". Chỉ sự kiện đo được, không từ nguyên nhân hay khuyến nghị.</summary>
    public string Summary { get; init; } = "";

    /// <summary>LNST/doanh thu đến quý nào (nguồn có thể chậm một quý); null khi không có dữ liệu.</summary>
    public string? IncomeDataThrough { get; init; }

    /// <summary>Tên dòng "doanh thu" đúng như nguồn gọi ("Doanh thu thuần", "Tổng doanh thu" của ngân hàng, "Doanh thu thuần về hoạt động kinh doanh" của chứng khoán); null khi nguồn không có dòng này.</summary>
    public string? RevenueLabel { get; init; }

    /// <summary>Thời điểm lấy dữ liệu báo cáo (UTC); null khi chưa có.</summary>
    public DateTime? IncomeFetchedAtUtc { get; init; }

    public List<string> Notes { get; init; } = new() { GranularityNote };
}

/// <summary>Ghép câu tóm tắt từ số đo. Hàm thuần; mọi chữ sinh ra đi qua đây và qua test cấm từ.</summary>
public static class ValuationSummary
{
    private static readonly CultureInfo Vi = new("vi-VN");

    public static ValuationPicture Build(string symbol, IndustryComparison industry, IncomeGrowthResult growth, DateTime? incomeFetchedAtUtc = null, string? revenueLabel = null)
    {
        var facts = new List<string>();
        var order = industry.IsFinance ? new[] { "pb4q", "roe", "pe4q" } : new[] { "pe4q", "pb4q", "roe" };

        if (!industry.HasGroup)
            facts.Add("Chưa có mã nhóm ngành để so");
        else
            foreach (var key in order)
            {
                var m = industry.Metrics.FirstOrDefault(x => x.Key == key);
                if (m != null) facts.Add(MetricFact(m));
            }

        AddGrowth(facts, "LNST 4 quý", growth.NetProfitFourQuarters, "so với 4 quý trước");
        AddGrowth(facts, growth.LatestQuarter == null ? "LNST quý" : $"LNST {growth.LatestQuarter}", growth.NetProfitQuarterYoY, "so với cùng quý năm trước");
        AddGrowth(facts, $"{(string.IsNullOrWhiteSpace(revenueLabel) ? "Doanh thu" : revenueLabel)} 4 quý", growth.RevenueFourQuarters, "so với 4 quý trước");
        if (growth.LatestQuarter != null) facts.Add($"Số liệu LNST và doanh thu đến {growth.LatestQuarter}");

        return new ValuationPicture
        {
            Symbol = symbol,
            Industry = industry,
            Growth = growth,
            Facts = facts,
            Summary = string.Join(" · ", facts),
            IncomeDataThrough = growth.LatestQuarter,
            RevenueLabel = revenueLabel,
            IncomeFetchedAtUtc = incomeFetchedAtUtc
        };
    }

    public static string Label(string key) => key switch
    {
        "pe4q" => "P/E 4 quý",
        "pb4q" => "P/B",
        "roe" => "ROE",
        "marketCap" => "Vốn hoá",
        _ => key
    };

    private static string MetricFact(IndustryMetricComparison m)
    {
        var label = Label(m.Key);
        if (m.Comparable) return $"{label} ở P{m.Percentile} nhóm ngành cấp 1 (n={m.PeerCount})";
        return m.Reason switch
        {
            "not_applicable_loss" => $"{label} không áp dụng (lỗ hoặc vốn chủ âm)",
            "out_of_range" => $"{label} ngoài khoảng so (trên 100)",
            "too_few_peers" => $"{label}: nhóm ngành quá ít mã để so (n={m.PeerCount})",
            _ => $"{label} chưa có dữ liệu"
        };
    }

    private static void AddGrowth(List<string> facts, string label, GrowthChange g, string against)
    {
        switch (g.Status)
        {
            case "ok":
                facts.Add($"{label} {Signed(g.ChangePct!.Value)}% {against}" + (g.Huge ? " (biến động rất lớn)" : ""));
                break;
            case "base_not_positive":
            case "base_tiny":
                facts.Add($"{label} không so được (cơ sở âm hoặc gần 0), chênh {Signed(g.AbsChange!.Value)} tỷ đồng");
                break;
            default:
                facts.Add($"{label} chưa có dữ liệu để so");
                break;
        }
    }

    private static string Signed(decimal v) => (v > 0 ? "+" : "") + v.ToString("0.#", Vi);
}
