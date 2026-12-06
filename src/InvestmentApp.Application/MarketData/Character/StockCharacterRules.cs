using System.Globalization;
using InvestmentApp.Application.MarketData.Screener;
using InvestmentApp.Application.MarketData.Valuation;

namespace InvestmentApp.Application.MarketData.Character;

/// <summary>Một nhãn tính chất: khoá máy đọc, tên hiển thị, QUY TẮC đã dùng và các SỐ làm căn cứ (để người dùng và agent tự kiểm).</summary>
public sealed record CharacterTag(string Key, string Label, string Rule, IReadOnlyList<string> Numbers);

/// <summary>Các nhãn của một mã cộng ghi chú (ví dụ beta bị bỏ vì thanh khoản thấp). Luôn là phân loại theo quy tắc, không phải khuyến nghị.</summary>
public sealed record CharacterProfile(IReadOnlyList<CharacterTag> Tags, IReadOnlyList<string> Notes)
{
    public string Basis => StockCharacterRules.BasisText;
}

/// <summary>
/// Tính chất cổ phiếu (FIFO #21 C1), hàm thuần trên số liệu đã có trong kho sàng lọc: không gọi thêm nguồn nào.
/// Chu kỳ / phòng thủ theo NHÓM NGÀNH CẤP 1 (chỉ có 11 mã), theo siêu ngành đã công bố của Morningstar (Cyclical: Basic Materials, Consumer Cyclical,
/// Financial Services, Real Estate; Defensive: Consumer Defensive, Healthcare, Utilities; Sensitive: Communication Services, Energy, Industrials, Technology).
/// Chỉ nhóm nào ánh xạ gọn được mới có nhãn; nhóm lẫn (2000, 3000, 5000, 8000) và nhóm Sensitive (0001, 6000, 9000) không có nhãn chu kỳ/phòng thủ.
/// Hai danh sách rời nhau nên một mã không thể vừa chu kỳ vừa phòng thủ.
/// </summary>
public static class StockCharacterRules
{
    public const string BasisText = "Phân loại theo quy tắc từ số liệu đã công bố, không phải khuyến nghị.";

    /// <summary>Nhóm ngành cấp 1 → Materials (Basic Materials của Morningstar).</summary>
    public static readonly IReadOnlyList<string> CyclicalGroups = new[] { "1000" };

    /// <summary>Nhóm ngành cấp 1 → Dược phẩm và Y tế (Healthcare), Tiện ích Cộng đồng (Utilities).</summary>
    public static readonly IReadOnlyList<string> DefensiveGroups = new[] { "4000", "7000" };

    private const string BankGroup = "8301";
    /// <summary>Beta không dương (nhà cung cấp trả 0.0 khi không có số): không dùng. Dùng chung với so sánh mã với VN-Index.</summary>
    public const string NonPositiveBetaNote = "Beta ≤ 0: không dùng, không đáng tin trên dữ liệu ngày";
    public const decimal HighBeta = 1.8m;
    public const decimal LowBeta = 0.5m;
    private const decimal MinAdtvForBetaBn = 1m;
    public const decimal SmallCapBn = 5_000m;
    public const decimal LargeCapBn = 30_000m;
    private const int ValuePercentile = 30;

    private static readonly IReadOnlyDictionary<string, string> MorningstarSector = new Dictionary<string, string>
    {
        ["1000"] = "Basic Materials",
        ["4000"] = "Healthcare",
        ["7000"] = "Utilities",
    };

    private static bool InList(IReadOnlyList<string> list, string? group) => list.Any(g => IcbNames.SameCode(g, group));

    private static string Num(decimal v) => v.ToString("0.##", CultureInfo.GetCultureInfo("vi-VN"));

    public static CharacterProfile ForSnapshot(ScreenerRow row, IndustryComparison? industry)
    {
        var tags = new List<CharacterTag>();
        var notes = new List<string>();
        var group = row.IcbGroup?.Trim();
        var groupName = IcbNames.NameOf(group);
        var sector = group == null ? "" : $"{group}{(groupName == null ? "" : " (" + groupName + ")")}";

        if (InList(CyclicalGroups, group))
            tags.Add(new CharacterTag("cyclical", "Chu kỳ",
                $"Nhóm ngành cấp 1 thuộc siêu ngành Chu kỳ (Cyclical) của Morningstar: {MorningstarSector[Canon(group!)]} (Basic Materials). Chỉ xét theo nhóm ngành cấp 1, không theo từng mã.",
                new[] { $"Nhóm ngành cấp 1: {sector}" }));
        else if (InList(DefensiveGroups, group))
            tags.Add(new CharacterTag("defensive", "Phòng thủ",
                $"Nhóm ngành cấp 1 thuộc siêu ngành Phòng thủ (Defensive) của Morningstar: {MorningstarSector[Canon(group!)]}. Chỉ xét theo nhóm ngành cấp 1, không theo từng mã.",
                new[] { $"Nhóm ngành cấp 1: {sector}" }));

        if (IcbNames.SameCode(group, BankGroup))
            tags.Add(new CharacterTag("bank", "Ngân hàng",
                "Nhóm ngân hàng (8301): nhạy với chu kỳ tín dụng và lãi suất; không xếp vào chu kỳ hay phòng thủ.",
                new[] { $"Nhóm ngành cấp 1: {sector}" }));

        AddBeta(row, tags, notes);
        AddSize(row, tags);
        AddValue(industry, tags);

        return new CharacterProfile(tags, notes);
    }

    private static string Canon(string group) => MorningstarSector.Keys.First(k => IcbNames.SameCode(k, group));

    private static void AddBeta(ScreenerRow row, List<CharacterTag> tags, List<string> notes)
    {
        if (row.Beta is not { } beta) return;   // chưa có số: không nhãn, không ghi chú
        if (beta <= 0m)
        {
            // Beta không dương (về ca âm: 18/263 mã thanh khoản đủ ngày 29/11/2026) không có nghĩa là "biến động thấp": không gắn nhãn, nhưng nói rõ vì sao
            notes.Add(NonPositiveBetaNote);
            return;
        }
        if (beta < HighBeta && beta >= LowBeta) return;

        var adtv = row.AdtvBn;
        if (adtv is null || adtv < MinAdtvForBetaBn)
        {
            notes.Add($"Beta không dùng: thanh khoản thấp (giá trị giao dịch bình quân 10 phiên {(adtv is null ? "chưa có" : Num(adtv.Value) + " tỷ")}, dưới {Num(MinAdtvForBetaBn)} tỷ), beta không tin cậy.");
            return;
        }

        var number = $"Beta: {Num(beta)}";
        tags.Add(beta >= HighBeta
            ? new CharacterTag("beta-high", "Beta cao", $"Beta từ {Num(HighBeta)} trở lên: biến động mạnh hơn thị trường chung.", new[] { number })
            : new CharacterTag("beta-low", "Beta thấp", $"Beta trên 0 và dưới {Num(LowBeta)}: biến động chưa tới một nửa thị trường chung.", new[] { number }));
    }

    private static void AddSize(ScreenerRow row, List<CharacterTag> tags)
    {
        var cap = row.MarketCapBn;
        var number = $"Vốn hoá: {Num(cap)} tỷ đồng";
        tags.Add(cap < SmallCapBn
            ? new CharacterTag("size-small", "Quy mô nhỏ", $"Vốn hoá dưới {Num(SmallCapBn)} tỷ đồng (ngưỡng cố định của ứng dụng, không phải chuẩn thị trường).", new[] { number })
            : cap >= LargeCapBn
                ? new CharacterTag("size-large", "Quy mô lớn", $"Vốn hoá từ {Num(LargeCapBn)} tỷ đồng trở lên (ngưỡng cố định của ứng dụng, không phải chuẩn thị trường).", new[] { number })
                : new CharacterTag("size-mid", "Quy mô vừa", $"Vốn hoá từ {Num(SmallCapBn)} đến dưới {Num(LargeCapBn)} tỷ đồng (ngưỡng cố định của ứng dụng, không phải chuẩn thị trường).", new[] { number }));
    }

    private static void AddValue(IndustryComparison? industry, List<CharacterTag> tags)
    {
        if (industry is not { HasGroup: true }) return;
        var pe = industry.Metrics.FirstOrDefault(m => m.Key == "pe4q");
        var pb = industry.Metrics.FirstOrDefault(m => m.Key == "pb4q");
        bool Low(IndustryMetricComparison? m) => m is { Comparable: true, Percentile: <= ValuePercentile };
        string Line(string name, IndustryMetricComparison m) => $"{name}: P{m.Percentile} trong nhóm ngành (n={m.PeerCount})";

        if (industry.IsFinance)
        {
            if (!Low(pb)) return;
            tags.Add(new CharacterTag("value-vs-industry", "Giá trị so ngành",
                $"Với nhóm tài chính, dẫn bằng P/B: P/B nằm từ P{ValuePercentile} trở xuống trong nhóm ngành cấp 1 (vị trí thấp nghĩa là P/B thấp so với các mã cùng nhóm).",
                new[] { Line("P/B", pb!) }));
            return;
        }

        if (!Low(pe) || !Low(pb)) return;
        tags.Add(new CharacterTag("value-vs-industry", "Giá trị so ngành",
            $"P/E 4 quý và P/B cùng nằm từ P{ValuePercentile} trở xuống trong nhóm ngành cấp 1 (vị trí thấp nghĩa là P/E và P/B thấp so với các mã cùng nhóm).",
            new[] { Line("P/E 4 quý", pe!), Line("P/B", pb!) }));
    }
}
