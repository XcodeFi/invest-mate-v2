using System.Globalization;
using InvestmentApp.Application.MarketData.Patterns;
using InvestmentApp.Domain.Services;

namespace InvestmentApp.Application.MarketData.Scenarios;

/// <summary>Phân vị p10, p50, p90 của mức đổi giá đóng cửa (%) sau một số phiên kể từ phiên vào lệnh.</summary>
public sealed record ForwardRaw(int Sessions, double P10, double P50, double P90);

/// <summary>Số đếm thô của kịch bản tăng (mô phỏng lệnh mua: +2R, chạm mức làm kịch bản sai, hết hạn).</summary>
public sealed record BullishRaw(int Success, int StopFirst, int Timeout, ExcursionRaw TwoSessions, ExcursionRaw WholeTrade);

/// <summary>Số đếm thô của kịch bản giảm (không có lệnh mua): đổi giá sau 5/10/20 phiên, số lần đóng cửa dưới giá vào sau 10 phiên, mức giảm thêm tối đa p50/p90, và (chỉ thủng đáy) số lần thành bẫy giảm.</summary>
public sealed record BearishRaw(IReadOnlyList<ForwardRaw> Forward, int ClosedBelowEntryAt10, ExcursionRaw MaxFurtherDrop, int? BecameBearTrap);

/// <summary>Một dòng số liệu: MỘT kịch bản ở MỘT nhóm tuổi ("0" hoặc "1-5"), mỗi tình tiết đóng góp một quan sát (ngày đầu tiên nhóm tuổi đó đạt tới).</summary>
public sealed record ScenarioRowRaw(string Key, string Bucket, int Episodes, int Clusters, int Skipped, int Censored, BullishRaw? Bullish, BearishRaw? Bearish);

/// <summary>Một lần chạy back-test của kịch bản (hằng số tĩnh, không tính lại lúc phục vụ).</summary>
public sealed record ScenarioSnapshot(DateTime RunDate, DateTime WindowStart, DateTime WindowEnd, string Universe, IReadOnlyList<ScenarioRowRaw> Rows);

public sealed class ForwardChangeStat
{
    public int Sessions { get; init; }
    public string LabelVi { get; init; } = "";
    public double P10 { get; init; }
    public double P50 { get; init; }
    public double P90 { get; init; }
}

/// <summary>
/// Số liệu lịch sử CÓ ĐIỀU KIỆN của một kịch bản ở một nhóm tuổi trên rổ VN30. Mô tả quá khứ trong mẫu, không phải dự báo. Cố ý KHÔNG có điểm số, xác suất, dự đoán hay phán quyết;
/// tỉ lệ chỉ hiện khi đủ mẫu (≥ 30 lần độc lập VÀ ≥ 30 cụm ngày), khoảng Wilson 95% tính theo số cụm.
/// </summary>
public sealed class ScenarioHistoricalMatch
{
    public string Label { get; init; } = "";
    public string Bucket { get; init; } = "";
    public string Universe { get; init; } = "";
    public DateTime RunDate { get; init; }
    public DateTime WindowStart { get; init; }
    public DateTime WindowEnd { get; init; }
    public bool IsStale { get; init; }
    public string? StaleWarning { get; init; }
    public int Episodes { get; init; }
    public int Clusters { get; init; }
    public bool RatesShown { get; init; }
    public string? CountsText { get; init; }
    /// <summary>Kịch bản tăng: ba kết cục theo thứ tự cố định. Rỗng khi chưa đủ mẫu hoặc kịch bản giảm.</summary>
    public List<OutcomeStat> Outcomes { get; init; } = new();
    public bool NoClearEdge { get; init; }
    public string? NoClearEdgeText { get; init; }
    public AdverseExcursionStat? AdverseExcursion { get; init; }
    /// <summary>Kịch bản giảm: đổi giá đóng cửa sau 5, 10, 20 phiên (p10, p50, p90).</summary>
    public List<ForwardChangeStat> ForwardChanges { get; init; } = new();
    public OutcomeStat? ClosedBelowEntryAt10 { get; init; }
    public ExcursionPair? MaxFurtherDrop { get; init; }
    /// <summary>Chỉ với thủng đáy: số lần đóng cửa lại trên đáy trong 5 phiên.</summary>
    public OutcomeStat? BecameBearTrap { get; init; }
}

public static class ScenarioStatsBuilder
{
    public const int MinEpisodes = 30;
    public const int MinClusters = 30;
    public const int StaleAfterDays = 180;
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>
    /// Lần chạy back-test v2 trực tiếp (chỉ đọc) ngày 29/11/2026 trên chuỗi đã điều chỉnh đã lưu của 30 mã VN30 hiện tại, 29/11/2023 đến 27/11/2026. Sinh bằng ScenarioBacktestLive
    /// (Infrastructure.Tests); không sửa tay. Số liệu mô tả quá khứ trong mẫu, KHÔNG phải dự báo. Quá 180 ngày thì thẻ tự ghi cảnh báo cần chạy lại (xem docs/project-context.md).
    /// </summary>
    public static readonly ScenarioSnapshot? Snapshot =
    new ScenarioSnapshot(new DateTime(2026, 11, 29), new DateTime(2023, 11, 29), new DateTime(2026, 11, 27), "30 mã VN30 hiện tại", new[]
    {
        new ScenarioRowRaw("bear-trap", "0", 205, 56, 1, 2, new BullishRaw(51, 100, 54, new ExcursionRaw(1.4, 3.9), new ExcursionRaw(3.7, 8.6)), null),
        new ScenarioRowRaw("bear-trap", "1-5", 200, 55, 2, 0, new BullishRaw(47, 94, 59, new ExcursionRaw(1.1, 4.0), new ExcursionRaw(3.4, 8.5)), null),
        new ScenarioRowRaw("failed-breakout", "0", 215, 72, 0, 4, null, new BearishRaw(new[] { new ForwardRaw(5, -4.9, -0.2, 5.6), new ForwardRaw(10, -6.6, 0.1, 7.8), new ForwardRaw(20, -9.4, -0.3, 11.2) }, 104, new ExcursionRaw(4.4, 13.5), null)),
        new ScenarioRowRaw("failed-breakout", "1-5", 168, 74, 0, 4, null, new BearishRaw(new[] { new ForwardRaw(5, -4.0, 0.0, 4.9), new ForwardRaw(10, -5.6, 0.3, 7.6), new ForwardRaw(20, -8.0, -0.4, 13.1) }, 76, new ExcursionRaw(4.0, 13.7), null)),
        new ScenarioRowRaw("breakout-55", "0", 226, 60, 8, 0, new BullishRaw(60, 159, 7, new ExcursionRaw(1.9, 5.0), new ExcursionRaw(1.8, 5.6)), null),
        new ScenarioRowRaw("breakout-55", "1-5", 173, 57, 21, 0, new BullishRaw(57, 105, 11, new ExcursionRaw(1.8, 5.7), new ExcursionRaw(2.4, 7.0)), null),
        new ScenarioRowRaw("breakout-20", "0", 276, 64, 15, 0, new BullishRaw(58, 212, 6, new ExcursionRaw(1.8, 4.1), new ExcursionRaw(1.8, 5.1)), null),
        new ScenarioRowRaw("breakout-20", "1-5", 212, 64, 19, 0, new BullishRaw(51, 148, 13, new ExcursionRaw(1.7, 4.2), new ExcursionRaw(2.2, 5.9)), null),
        new ScenarioRowRaw("breakdown-20", "0", 362, 54, 0, 20, null, new BearishRaw(new[] { new ForwardRaw(5, -5.5, 0.5, 6.7), new ForwardRaw(10, -7.2, 0.4, 8.7), new ForwardRaw(20, -7.8, 0.4, 11.3) }, 170, new ExcursionRaw(4.7, 14.2), 201)),
        new ScenarioRowRaw("breakdown-20", "1-5", 271, 55, 0, 19, null, new BearishRaw(new[] { new ForwardRaw(5, -6.0, 0.3, 6.1), new ForwardRaw(10, -8.6, 0.1, 7.9), new ForwardRaw(20, -7.8, 0.0, 10.7) }, 127, new ExcursionRaw(4.7, 15.4), 110)),
    });

    /// <summary>Dòng số liệu cho (kịch bản, nhóm tuổi), hoặc null khi không có.</summary>
    public static ScenarioHistoricalMatch? Match(ScenarioSnapshot? snap, string key, string bucket, DateTimeOffset now)
    {
        var row = snap?.Rows.FirstOrDefault(r => r.Key == key && r.Bucket == bucket);
        if (snap == null || row == null) return null;

        var stale = (now.UtcDateTime.Date - snap.RunDate.Date).TotalDays > StaleAfterDays;
        var years = (int)Math.Round((snap.WindowEnd - snap.WindowStart).TotalDays / 365.25, MidpointRounding.AwayFromZero);
        var shown = row.Episodes >= MinEpisodes && row.Clusters >= MinClusters;
        var warning = stale ? string.Create(Inv, $"Số liệu chạy ngày {snap.RunDate:dd/MM/yyyy}, đã quá {StaleAfterDays} ngày: cần chạy lại back-test.") : null;
        const string label = "Tần suất lịch sử của những lần cùng trạng thái và cùng nhóm tuổi (không phải xác suất)";

        if (!shown)
            return new ScenarioHistoricalMatch
            {
                Label = label, Bucket = bucket, Universe = snap.Universe, RunDate = snap.RunDate, WindowStart = snap.WindowStart, WindowEnd = snap.WindowEnd,
                IsStale = stale, StaleWarning = warning, Episodes = row.Episodes, Clusters = row.Clusters, RatesShown = false,
                CountsText = string.Create(Inv, $"{row.Episodes} lần trong {years} năm — chưa đủ mẫu để tính tỉ lệ")
            };

        var outcomes = new List<OutcomeStat>();
        var noEdge = false;
        AdverseExcursionStat? adverse = null;
        if (row.Bullish is { } bu)
        {
            var success = Outcome("reached-2r", "đạt +2R (tính từ giá vào) trước khi chạm mức làm kịch bản sai", bu.Success, row);
            var stop = Outcome("stopped-first", "chạm mức làm kịch bản sai trước", bu.StopFirst, row);
            var timeout = Outcome("timeout", "hết hạn 20 phiên, không chạm cả hai", bu.Timeout, row);
            outcomes.AddRange(new[] { success, stop, timeout });
            noEdge = HistoricalStatsBuilder.IntervalsOverlap(success.Low95!.Value, success.High95!.Value, stop.Low95!.Value, stop.High95!.Value);
            adverse = new AdverseExcursionStat
            {
                LabelVi = "ngoài lãi, thường giảm bao nhiêu",
                TwoSessions = new ExcursionPair { P50 = bu.TwoSessions.P50, P90 = bu.TwoSessions.P90 },
                WholeTrade = new ExcursionPair { P50 = bu.WholeTrade.P50, P90 = bu.WholeTrade.P90 }
            };
        }

        var forward = new List<ForwardChangeStat>();
        OutcomeStat? below = null, trap = null;
        ExcursionPair? maxDrop = null;
        if (row.Bearish is { } be)
        {
            forward = be.Forward.OrderBy(f => f.Sessions)
                .Select(f => new ForwardChangeStat { Sessions = f.Sessions, LabelVi = $"Sau {f.Sessions} phiên", P10 = f.P10, P50 = f.P50, P90 = f.P90 }).ToList();
            below = Outcome("closed-below-entry-at-10", "đóng cửa dưới giá vào sau 10 phiên", be.ClosedBelowEntryAt10, row);
            maxDrop = new ExcursionPair { P50 = be.MaxFurtherDrop.P50, P90 = be.MaxFurtherDrop.P90 };
            if (be.BecameBearTrap is { } bt) trap = Outcome("became-bear-trap", "đóng cửa lại trên đáy trong 5 phiên (thành bẫy giảm giá)", bt, row);
        }

        return new ScenarioHistoricalMatch
        {
            Label = label, Bucket = bucket, Universe = snap.Universe, RunDate = snap.RunDate, WindowStart = snap.WindowStart, WindowEnd = snap.WindowEnd,
            IsStale = stale, StaleWarning = warning, Episodes = row.Episodes, Clusters = row.Clusters, RatesShown = true,
            Outcomes = outcomes, NoClearEdge = noEdge, NoClearEdgeText = noEdge ? "Đạt +2R không nhiều hơn chạm mức sai — không có lợi thế rõ ràng." : null,
            AdverseExcursion = adverse, ForwardChanges = forward, ClosedBelowEntryAt10 = below, MaxFurtherDrop = maxDrop, BecameBearTrap = trap
        };
    }

    /// <summary>Tần suất = k / n thô; khoảng Wilson 95% với n hiệu dụng = số cụm (cùng luật với thẻ thống kê tĩnh).</summary>
    private static OutcomeStat Outcome(string key, string label, int count, ScenarioRowRaw row)
    {
        var (low, high) = ExpectancyCalculator.WilsonInterval((double)count / row.Episodes, row.Clusters);
        return new OutcomeStat
        {
            Key = key, LabelVi = label, Count = count,
            Pct = Round1(100m * count / row.Episodes), Low95 = Round1(100m * low), High95 = Round1(100m * high)
        };
    }

    private static decimal Round1(decimal v) => Math.Round(v, 1, MidpointRounding.AwayFromZero);
}
