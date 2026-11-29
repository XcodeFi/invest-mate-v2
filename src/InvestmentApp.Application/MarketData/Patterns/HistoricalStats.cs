using System.Globalization;
using InvestmentApp.Domain.Services;

namespace InvestmentApp.Application.MarketData.Patterns;

/// <summary>Phân vị p50 và p90 của mức giảm bất lợi so với giá vào, % giá vào.</summary>
public sealed record ExcursionRaw(double P50, double P90);

/// <summary>Số đếm thô của một loại sự kiện trong lần chạy back-test. <c>FailedWithin5</c> = null khi trường đó không áp dụng.</summary>
public sealed record BacktestKindRaw(string Key, string TitleVi, int Episodes, int Clusters, int Success, int StopFirst, int Timeout, int Skipped, int Censored,
    int? FailedWithin5, ExcursionRaw TwoSessions, ExcursionRaw WholeTrade);

/// <summary>Một lần chạy back-test đã chốt: ngày chạy, khoảng dữ liệu, rổ và số đếm từng loại. Là hằng số tĩnh, không tính lại trong lúc phục vụ.</summary>
public sealed record BacktestSnapshot(DateTime RunDate, DateTime WindowStart, DateTime WindowEnd, string Universe, IReadOnlyList<BacktestKindRaw> Kinds);

/// <summary>Một kết cục: số lần, và (chỉ khi đủ mẫu) tần suất kèm khoảng Wilson 95% tính theo số cụm.</summary>
public sealed class OutcomeStat
{
    public string Key { get; init; } = "";
    public string LabelVi { get; init; } = "";
    public int Count { get; init; }
    public decimal? Pct { get; init; }
    public decimal? Low95 { get; init; }
    public decimal? High95 { get; init; }
}

public sealed class ExcursionPair
{
    public double P50 { get; init; }
    public double P90 { get; init; }
}

public sealed class AdverseExcursionStat
{
    public string LabelVi { get; init; } = "";
    public ExcursionPair TwoSessions { get; init; } = new();
    public ExcursionPair WholeTrade { get; init; } = new();
}

public sealed class HistoricalKindStats
{
    public string Key { get; init; } = "";
    public string TitleVi { get; init; } = "";
    public int Episodes { get; init; }
    public int Clusters { get; init; }
    public int Skipped { get; init; }
    public int Censored { get; init; }
    /// <summary>Chỉ true khi cả số lần độc lập lẫn số cụm đều đạt ngưỡng; không thì chỉ có <see cref="CountsText"/>.</summary>
    public bool RatesShown { get; init; }
    public string? CountsText { get; init; }
    /// <summary>Ba kết cục theo thứ tự cố định (đạt +2R trước, chạm cắt lỗ trước, hết hạn). Rỗng khi chưa đủ mẫu.</summary>
    public List<OutcomeStat> Outcomes { get; init; } = new();
    public bool NoClearEdge { get; init; }
    public string? NoClearEdgeText { get; init; }
    public OutcomeStat? FailedBreakout { get; init; }
    public AdverseExcursionStat? AdverseExcursion { get; init; }
}

/// <summary>
/// Thống kê lịch sử của mẫu giá, từ MỘT lần chạy back-test tĩnh trên VN30. Mô tả quá khứ trong mẫu, không phải dự báo.
/// Cố ý KHÔNG có điểm số, xác suất hay phán quyết; mọi tỉ lệ đều kèm khoảng tin cậy và chỉ hiện khi đủ mẫu.
/// </summary>
public sealed class HistoricalStats
{
    public string Label { get; init; } = "";
    public DateTime RunDate { get; init; }
    public DateTime WindowStart { get; init; }
    public DateTime WindowEnd { get; init; }
    public string Universe { get; init; } = "";
    public string Method { get; init; } = "";
    public List<string> Caveats { get; init; } = new();
    public bool IsStale { get; init; }
    public string? StaleWarning { get; init; }
    public List<HistoricalKindStats> Kinds { get; init; } = new();
}

public static class HistoricalStatsBuilder
{
    public const int MinEpisodes = 30;
    public const int MinClusters = 30;
    public const int StaleAfterDays = 180;
    public const string BearTrapKey = "bear-trap";

    /// <summary>
    /// Lần chạy thật, chỉ đọc, trên chuỗi đã điều chỉnh đã lưu của VN30 (30 mã), ngày chạy 28/11/2026, dữ liệu 29/11/2023–27/11/2026.
    /// Chạy lại bằng bộ back-test trong dự án kiểm thử Infrastructure (xem docs/project-context.md), rồi cập nhật hằng số này cùng test ghim số.
    /// </summary>
    public static readonly BacktestSnapshot Snapshot = new(
        new DateTime(2026, 11, 28), new DateTime(2023, 11, 29), new DateTime(2026, 11, 27), "30 mã VN30 hiện tại",
        new[]
        {
            new BacktestKindRaw("cup-with-handle", "Cốc tay cầm", 9, 8, 2, 1, 6, 0, 0, null, new ExcursionRaw(2.1, 3.1), new ExcursionRaw(2.8, 12.1)),
            new BacktestKindRaw("donchian-20", "Khi giá vượt đỉnh 20 phiên", 415, 65, 73, 87, 255, 1, 5, 218, new ExcursionRaw(1.8, 4.6), new ExcursionRaw(4.8, 11.3)),
            new BacktestKindRaw("donchian-55", "Khi giá vượt đỉnh 55 phiên", 232, 59, 45, 44, 143, 0, 2, 108, new ExcursionRaw(1.8, 4.9), new ExcursionRaw(5.3, 12.4)),
            new BacktestKindRaw(BearTrapKey, "Sau bẫy giảm giá (giá lấy lại hỗ trợ)", 271, 57, 102, 112, 57, 10, 0, null, new ExcursionRaw(1.3, 3.9), new ExcursionRaw(2.8, 8.0)),
        });

    public static HistoricalStats Current(DateTimeOffset now) => Build(Snapshot, now);

    public static HistoricalStats Build(BacktestSnapshot snap, DateTimeOffset now)
    {
        var ageDays = (now.UtcDateTime.Date - snap.RunDate.Date).TotalDays;
        var stale = ageDays > StaleAfterDays;
        var years = (int)Math.Round((snap.WindowEnd - snap.WindowStart).TotalDays / 365.25, MidpointRounding.AwayFromZero);
        return new HistoricalStats
        {
            Label = "Tần suất lịch sử của mẫu này (không phải xác suất)",
            RunDate = snap.RunDate, WindowStart = snap.WindowStart, WindowEnd = snap.WindowEnd, Universe = snap.Universe,
            Method = "Quy ước: vào ở giá mở cửa phiên sau tín hiệu; cắt lỗ = đáy 10 phiên trước × 0,99; mục tiêu = +2R (R = mức − cắt lỗ); nến chạm cả hai thì tính là chạm cắt lỗ; hết hạn sau 20 phiên; mỗi mã tối đa một sự kiện mỗi 20 phiên.",
            Caveats = new List<string>
            {
                "Chỉ một chu kỳ thị trường (2023–2026, phần lớn tăng giá), chưa thấy thị trường xấu kéo dài.",
                "Rổ VN30 hiện tại, nên có thiên lệch sống sót (mã đã rớt khỏi rổ không có mặt).",
                "Sự kiện dồn cụm theo ngày, nên khoảng tin cậy tính theo số cụm chứ không theo số sự kiện.",
                "Biên độ ±7%: bỏ qua lệnh khi giá mở cửa chạm trần hoặc đã ở mục tiêu.",
            },
            IsStale = stale,
            StaleWarning = stale ? string.Create(CultureInfo.InvariantCulture, $"Số liệu chạy ngày {snap.RunDate:dd/MM/yyyy}, đã quá {StaleAfterDays} ngày: cần chạy lại back-test.") : null,
            Kinds = snap.Kinds.Select(k => BuildKind(k, years)).ToList()
        };
    }

    private static HistoricalKindStats BuildKind(BacktestKindRaw k, int years)
    {
        var shown = k.Episodes >= MinEpisodes && k.Clusters >= MinClusters;
        if (!shown)
            return new HistoricalKindStats
            {
                Key = k.Key, TitleVi = k.TitleVi, Episodes = k.Episodes, Clusters = k.Clusters, Skipped = k.Skipped, Censored = k.Censored, RatesShown = false,
                CountsText = string.Create(CultureInfo.InvariantCulture, $"{k.Episodes} lần trong {years} năm — chưa đủ mẫu để tính tỉ lệ")
            };

        var success = Outcome("reached-2r", "đạt +2R trước khi chạm cắt lỗ", k.Success, k);
        var stop = Outcome("stopped-first", "chạm cắt lỗ trước", k.StopFirst, k);
        var timeout = Outcome("timeout", "hết hạn, không chạm cả hai", k.Timeout, k);
        var overlap = IntervalsOverlap(success.Low95!.Value, success.High95!.Value, stop.Low95!.Value, stop.High95!.Value);
        // Với bẫy giảm giá, "quay lại dưới đỉnh cũ" bằng 0 do cách dựng (tín hiệu là ngày quay lại), nên ẩn thay vì khoe số 0.
        var failed = k.FailedWithin5 != null && k.Key != BearTrapKey
            ? Outcome("failed-breakout-within-5", "đóng cửa quay lại dưới đỉnh cũ trong 5 phiên (thành bẫy phá vỡ)", k.FailedWithin5.Value, k)
            : null;
        return new HistoricalKindStats
        {
            Key = k.Key, TitleVi = k.TitleVi, Episodes = k.Episodes, Clusters = k.Clusters, Skipped = k.Skipped, Censored = k.Censored, RatesShown = true,
            Outcomes = new List<OutcomeStat> { success, stop, timeout },
            NoClearEdge = overlap,
            NoClearEdgeText = overlap ? "Đạt +2R không nhiều hơn chạm cắt lỗ — không có lợi thế rõ ràng." : null,
            FailedBreakout = failed,
            AdverseExcursion = new AdverseExcursionStat
            {
                LabelVi = "ngoài lãi, thường giảm bao nhiêu",
                TwoSessions = new ExcursionPair { P50 = k.TwoSessions.P50, P90 = k.TwoSessions.P90 },
                WholeTrade = new ExcursionPair { P50 = k.WholeTrade.P50, P90 = k.WholeTrade.P90 }
            }
        };
    }

    /// <summary>Tần suất = k / n thô; khoảng Wilson 95% tính với n_eff = số cụm (sự kiện dồn cụm nên n thô làm khoảng hẹp giả tạo).</summary>
    private static OutcomeStat Outcome(string key, string label, int count, BacktestKindRaw k)
    {
        var (low, high) = ExpectancyCalculator.WilsonInterval((double)count / k.Episodes, k.Clusters);
        return new OutcomeStat
        {
            Key = key, LabelVi = label, Count = count,
            Pct = Round1(100m * count / k.Episodes), Low95 = Round1(100m * low), High95 = Round1(100m * high)
        };
    }

    /// <summary>Hai khoảng đóng chồng nhau (chạm đúng một đầu mút cũng là chồng).</summary>
    public static bool IntervalsOverlap(decimal lowA, decimal highA, decimal lowB, decimal highB) => lowA <= highB && lowB <= highA;

    private static decimal Round1(decimal v) => Math.Round(v, 1, MidpointRounding.AwayFromZero);
}
