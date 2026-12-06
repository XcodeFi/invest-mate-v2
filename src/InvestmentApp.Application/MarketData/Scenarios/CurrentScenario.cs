using InvestmentApp.Application.Interfaces;
using InvestmentApp.Domain.Constants;

namespace InvestmentApp.Application.MarketData.Scenarios;

/// <summary>Các lần trước của CHÍNH mã ở cùng kịch bản trong chuỗi giá đã lưu: chỉ đếm và liệt kê ngày. Số lần quá ít để tính tỉ lệ.</summary>
public sealed class OwnEpisodes
{
    public int Count { get; init; }
    /// <summary>Ngày tín hiệu, mới nhất trước, tối đa 10 ngày.</summary>
    public List<DateTime> Dates { get; init; } = new();
    public string Note { get; init; } = "";
}

/// <summary>Một kịch bản đang xảy ra kèm số liệu lịch sử có điều kiện (nếu có) và các lần trước của chính mã.</summary>
public sealed class CurrentScenarioState
{
    public string Key { get; init; } = "";
    public string TitleVi { get; init; } = "";
    public string Definition { get; init; } = "";
    public DateTime SignalDate { get; init; }
    public int AgeSessions { get; init; }
    public string Bucket { get; init; } = "0";
    public decimal Level { get; init; }
    public decimal InvalidationLevel { get; init; }
    public string InvalidationRule { get; init; } = "";
    public int? SessionsLeftInWindow { get; init; }
    public ScenarioHistoricalMatch? HistoricalMatch { get; init; }
    public string? HistoricalMatchNote { get; init; }
    public OwnEpisodes OwnEpisodes { get; init; } = new();
}

/// <summary>
/// "Kịch bản hiện tại so với lịch sử": mã đang ở kịch bản nào, mức làm kịch bản sai, và tần suất lịch sử của những lần cùng trạng thái và cùng nhóm tuổi.
/// Cố ý KHÔNG có điểm số, xác suất, dự đoán, phán quyết hay khuyến nghị; không có kết luận chung khi có hai kịch bản.
/// </summary>
public sealed class CurrentScenario
{
    public string Label { get; init; } = "Kịch bản hiện tại so với lịch sử";
    public DateTime? AsOfDate { get; init; }
    public bool IsVn30 { get; init; }
    public string? Vn30Note { get; init; }
    public string? Reason { get; init; }
    public string? ReasonText { get; init; }
    public List<CurrentScenarioState> States { get; init; } = new();
    public List<string> Caveats { get; init; } = new();
    public string Disclaimer { get; init; } = "";
}

public static class CurrentScenarioBuilder
{
    public const int MaxOwnDates = 10;

    private static readonly string[] CaveatList =
    {
        "Chỉ một chu kỳ thị trường (2023–2026, phần lớn tăng giá), chưa thấy thị trường xấu kéo dài.",
        "Rổ VN30 hiện tại, nên có thiên lệch sống sót (mã đã rớt khỏi rổ không có mặt).",
        "Sự kiện dồn cụm theo ngày, nên khoảng tin cậy tính theo số cụm chứ không theo số sự kiện.",
        "Biên độ ±7%: bỏ qua lệnh khi giá mở cửa chạm trần; lãi/rủi ro (R) luôn tính từ giá mở cửa phiên sau, không tính từ mức cũ.",
        "Số liệu có điều kiện theo nhóm tuổi của tín hiệu: tín hiệu cùng trạng thái nhưng đã qua 1 đến 5 phiên là một nhóm khác với đúng phiên tín hiệu.",
    };

    public static CurrentScenario Build(string symbol, IReadOnlyList<StockPriceData> bars, DateTimeOffset now, ScenarioSnapshot? snapshot)
    {
        var vn30 = Vn30Basket.IsMember(symbol);
        var detection = ScenarioStateDetector.Detect(bars, now);
        var sorted = bars.OrderBy(b => b.Date).ToList();
        var asOf = sorted.Count > 0 ? sorted[^1].Date : (DateTime?)null;

        var states = new List<CurrentScenarioState>();
        if (detection.States.Count > 0)
        {
            var timeline = ScenarioTimeline.Build(sorted);
            foreach (var s in detection.States)
            {
                var match = ScenarioStatsBuilder.Match(snapshot, s.Key, s.Bucket, now);
                states.Add(new CurrentScenarioState
                {
                    Key = s.Key, TitleVi = s.TitleVi, Definition = s.Definition, SignalDate = s.SignalDate, AgeSessions = s.AgeSessions, Bucket = s.Bucket,
                    Level = s.Level, InvalidationLevel = s.InvalidationLevel, InvalidationRule = s.InvalidationRule, SessionsLeftInWindow = s.SessionsLeftInWindow,
                    HistoricalMatch = match, HistoricalMatchNote = match == null ? "Chưa có số liệu lịch sử cho kịch bản này." : null,
                    OwnEpisodes = Own(timeline, s)
                });
            }
        }

        return new CurrentScenario
        {
            AsOfDate = asOf, IsVn30 = vn30, Vn30Note = vn30 ? null : "Số liệu từ rổ VN30; mã này không thuộc VN30.",
            Reason = detection.Reason, ReasonText = detection.ReasonText, States = states, Caveats = CaveatList.ToList(),
            Disclaimer = "Đây là tần suất lịch sử của những lần trước, không phải xác suất hay dự đoán, và không phải tín hiệu mua hay bán."
        };
    }

    private static OwnEpisodes Own(ScenarioTimeline timeline, ScenarioState state)
    {
        var past = timeline.EpisodesOf(state.Key).Where(i => timeline.Bars[i.SignalIndex].Date < state.SignalDate)
            .Select(i => timeline.Bars[i.SignalIndex].Date).OrderByDescending(d => d).ToList();
        return new OwnEpisodes
        {
            Count = past.Count, Dates = past.Take(MaxOwnDates).ToList(),
            Note = "Số lần trong chuỗi giá đã lưu (khoảng 3 năm; dài hơn chỉ khi API xin months trên 36): quá ít để tính tỉ lệ nên chỉ đếm."
        };
    }
}
