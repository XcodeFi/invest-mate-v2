namespace InvestmentApp.Application.MarketData.Screener;

/// <summary>Một nhóm ngành trong bảng sức mạnh: so với mặt bằng toàn thị trường (xếp hạng tương đối), KHÔNG phải tăng hay giảm tuyệt đối.</summary>
public sealed class SectorStrengthRow
{
    /// <summary>Mã ICB của 24hmoney (4 chữ số).</summary>
    public string Code { get; init; } = "";

    /// <summary>Tên ngành (chỉ mã đã đối chiếu với nguồn); null khi chưa có tên: không đoán.</summary>
    public string? Name { get; init; }

    /// <summary>Số mã có xếp hạng RS3T trong nhóm (mẫu số của trung vị).</summary>
    public int N { get; init; }

    /// <summary>Số mã của nhóm thiếu xếp hạng RS3T (không vào trung vị, vẫn được đếm).</summary>
    public int MissingTrend { get; init; }

    /// <summary>Trung vị RS3T (1–99, số chẵn thì lấy trung bình hai giữa); null khi <see cref="N"/> dưới ngưỡng, kèm <see cref="Conclusive"/> = false.</summary>
    public decimal? MedianRs3m { get; init; }

    public bool Conclusive { get; init; }
}

public sealed class SectorStrengthSummary
{
    /// <summary>Số mã trong tập cố định có xếp hạng RS3T.</summary>
    public int PopulationN { get; init; }
    public int PopulationMissingTrend { get; init; }
    public decimal? PopulationMedianRs3m { get; init; }
    public List<SectorStrengthRow> Sectors { get; init; } = new();
    public int MinSectorN { get; init; } = SectorStrengthCalculator.MinSectorN;
    public string Note { get; init; } = SectorStrengthCalculator.Note;

    public SectorStrengthRow? Find(string? code) =>
        string.IsNullOrWhiteSpace(code) ? null : Sectors.FirstOrDefault(s => s.Code == code);
}

/// <summary>
/// Sức mạnh nhóm ngành tính trong bộ nhớ từ CHÍNH kho dữ liệu sàng lọc (không gọi thêm nguồn). Tập mã là CỐ ĐỊNH, không phụ thuộc tiêu chí người dùng:
/// mọi sàn, chỉ áp tầng thanh khoản/giá/vốn hoá với ngưỡng mặc định của ADR-0020 (không áp danh sách HOSE, không áp sàn đã chọn, không áp chất lượng hay xu hướng),
/// để bảng không đổi theo ô lọc và mã penny không lấn át. Chỉ trung vị RS3T (tỷ lệ mã trên P50 mang cùng thông tin nên bỏ). Dưới <see cref="MinSectorN"/> mã thì không kết luận.
/// Không xếp hạng các ngành với nhau: bảng theo mã ngành.
/// </summary>
public static class SectorStrengthCalculator
{
    public const int MinSectorN = 15;
    public const string Note = "Trung vị xếp hạng sức mạnh 3 tháng (P1–P99) của các mã đủ thanh khoản, giá và vốn hoá theo ngưỡng mặc định, trên mọi sàn. Là so sánh tương đối với mặt bằng toàn thị trường, không phải tăng hay giảm tuyệt đối.";

    /// <summary>Tập cố định dùng chung cho mọi thống kê ngành: mọi sàn, chỉ áp thanh khoản/giá/vốn hoá mặc định (không đổi theo tiêu chí người dùng).</summary>
    public static List<ScreenerRow> Population(IReadOnlyList<ScreenerRow> rows)
    {
        var d = new ScreenerCriteria();
        return rows.Where(r =>
            r.AdtvBn is { } adtv && adtv >= d.MinAdtvBn && r.PriceVnd >= d.MinPriceVnd && r.MarketCapBn >= d.MinMarketCapBn).ToList();
    }

    public static SectorStrengthSummary Compute(IReadOnlyList<ScreenerRow> rows)
    {
        var population = Population(rows);

        var sectors = population
            .Where(r => !string.IsNullOrWhiteSpace(r.IcbGroup))
            .GroupBy(r => r.IcbGroup!, StringComparer.Ordinal)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g =>
            {
                var ranks = g.Where(r => r.Rs3m != null).Select(r => r.Rs3m!.Value).ToList();
                var conclusive = ranks.Count >= MinSectorN;
                return new SectorStrengthRow
                {
                    Code = g.Key, Name = IcbNames.NameOf(g.Key), N = ranks.Count, MissingTrend = g.Count() - ranks.Count,
                    MedianRs3m = conclusive ? Median(ranks) : null, Conclusive = conclusive
                };
            }).ToList();

        var all = population.Where(r => r.Rs3m != null).Select(r => r.Rs3m!.Value).ToList();
        return new SectorStrengthSummary
        {
            PopulationN = all.Count,
            PopulationMissingTrend = population.Count - all.Count,
            PopulationMedianRs3m = all.Count > 0 ? Median(all) : null,
            Sectors = sectors
        };
    }

    /// <summary>Trung vị; số phần tử chẵn thì trung bình hai giá trị giữa (ví dụ 50 và 51 là 50,5).</summary>
    public static decimal Median(IReadOnlyList<int> values)
    {
        var sorted = values.OrderBy(v => v).ToList();
        var mid = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2m;
    }
}

/// <summary>Trung vị P/E 4 quý của một ngành trên tập cố định (chỉ mã có P/E dương); <see cref="Conclusive"/> khi có từ <see cref="SectorStrengthCalculator.MinSectorN"/> mã.</summary>
public sealed record SectorPe(decimal? Median, int N, bool Conclusive);

/// <summary>
/// Trung vị P/E theo ngành cho chế độ "P/E thấp hơn trung vị ngành". Cùng tập cố định với bảng sức mạnh ngành (<see cref="SectorStrengthCalculator.Population"/>), chỉ lấy mã có
/// P/E &gt; 0 (âm là lỗ, 0 hoặc vắng là chưa có số: không vào tập). Đơn vị pe4Q là số lần giá / EPS bốn quý, đã ghim bằng bản chụp thật của nguồn. Ngành dưới 15 mã thì không kết luận.
/// </summary>
public static class SectorPeCalculator
{
    public static Dictionary<string, SectorPe> Compute(IReadOnlyList<ScreenerRow> rows)
        => SectorStrengthCalculator.Population(rows)
            .Where(r => !string.IsNullOrWhiteSpace(r.IcbGroup) && r.Pe4Q is > 0)
            .GroupBy(r => r.IcbGroup!, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g =>
            {
                var pes = g.Select(r => r.Pe4Q!.Value).ToList();
                var conclusive = pes.Count >= SectorStrengthCalculator.MinSectorN;
                return new SectorPe(conclusive ? Median(pes) : null, pes.Count, conclusive);
            }, StringComparer.Ordinal);

    /// <summary>Trung vị; số phần tử chẵn thì trung bình hai giá trị giữa.</summary>
    public static decimal Median(IReadOnlyList<decimal> values)
    {
        var sorted = values.OrderBy(v => v).ToList();
        var mid = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2m;
    }
}
