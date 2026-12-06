using System.Globalization;
using InvestmentApp.Application.Common;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Index;

namespace InvestmentApp.Application.MarketData.Screener;

/// <summary>
/// Bối cảnh thị trường từ nến ngày VN-Index, chỉ để HIỂN THỊ cạnh danh sách sàng lọc: không loại mã, không điểm số, không dự báo.
/// <see cref="Available"/> = false thì mọi số đo đều null và <see cref="State"/> null: không bao giờ ngầm coi là "thuận".
/// </summary>
public sealed class MarketContext
{
    public const string UnavailableText = "Chưa có dữ liệu VN-Index";
    public const string StateFavourable = "thuan";
    public const string StateAdverse = "nghich";
    public const string StateSideways = "sideways";

    public bool Available { get; init; }

    /// <summary>"Chưa có dữ liệu VN-Index" khi không dùng được; null khi có số liệu.</summary>
    public string? UnavailableReason { get; init; }

    /// <summary><c>no-data</c> | <c>stale</c> | <c>short-history</c> | <c>scale-out-of-range</c> | <c>error</c>; null khi có số liệu. Mã máy đọc cho nhật ký và agent.</summary>
    public string? UnavailableCode { get; init; }

    /// <summary><c>thuan</c> | <c>nghich</c> | <c>sideways</c>; null khi không có dữ liệu.</summary>
    public string? State { get; init; }
    public string? StateLabel { get; init; }

    /// <summary>Quy tắc cố định kèm số đo, một câu để đọc cạnh nhãn.</summary>
    public string? Rule { get; init; }

    /// <summary>Câu hiển thị trên biểu ngữ, đã kèm "số liệu tới phiên dd/mm".</summary>
    public string? Banner { get; init; }

    /// <summary>Ngày của nến cuối (phiên đã đóng gần nhất).</summary>
    public DateTime? AsOf { get; init; }

    /// <summary>Điểm chỉ số (đã chia hệ số của nguồn), ví dụ 1653.9.</summary>
    public decimal? Close { get; init; }
    public decimal? Sma20 { get; init; }
    public decimal? Sma50 { get; init; }
    /// <summary>SMA20 của 5 phiên trước, để so độ dốc.</summary>
    public decimal? Sma20Prev5 { get; init; }
    /// <summary>Đóng cửa so với SMA50, %.</summary>
    public decimal? VsSma50Pct { get; init; }
    /// <summary>Đổi giá đóng cửa 20 phiên, %.</summary>
    public decimal? Return20Pct { get; init; }
    /// <summary>Sụt từ đỉnh đóng cửa 50 phiên gần nhất, % (≤ 0).</summary>
    public decimal? DrawdownFrom50HighPct { get; init; }
    public int? Sessions { get; init; }

    public static MarketContext Unavailable(string code) => new() { Available = false, UnavailableReason = UnavailableText, UnavailableCode = code };
}

/// <summary>
/// Quy tắc bối cảnh, hàm thuần trên nến ngày VN-Index. Quy tắc chốt (không chỉnh theo từng lần gọi):
/// "thuận" = đóng cửa TRÊN SMA50 hơn 1% VÀ SMA20 hôm nay cao hơn SMA20 của 5 phiên trước; "nghịch" = đóng cửa DƯỚI SMA50 hơn 1% VÀ SMA20 thấp hơn; còn lại (kể cả bằng đúng biên) là "đi ngang / chưa rõ".
/// Nguồn trả giá nhân <see cref="ProviderPriceScale"/> (cùng hệ số với cổ phiếu); chia ở đây bằng hằng số có tên và kiểm khoảng hợp lý, thiếu một trong hai thì KHÔNG dùng
/// (đóng, không đoán): đổi hệ số ở nguồn phải làm biểu ngữ báo "chưa có dữ liệu", không phải in một mức chỉ số sai.
/// </summary>
public static class MarketContextEvaluator
{
    public const decimal ProviderPriceScale = IndexBarScaling.ProviderPriceScale;
    public const decimal MinPlausibleIndexPoints = IndexBarScaling.MinPlausiblePoints;
    public const decimal MaxPlausibleIndexPoints = IndexBarScaling.MaxPlausiblePoints;
    public const int MinSessions = 55;
    public const int MaxLastBarAgeDays = 4;
    public const int ShortWindow = 20;
    public const int LongWindow = 50;
    public const int SlopeLookback = 5;
    public const int ReturnLookback = 20;
    public const decimal BandFraction = 0.01m;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static MarketContext Evaluate(IReadOnlyList<StockPriceData>? bars, DateTime nowUtc)
    {
        if (bars == null || bars.Count == 0) return MarketContext.Unavailable("no-data");

        var ordered = bars.Where(b => b.Close > 0).GroupBy(b => b.Date.Date).Select(g => g.Last()).OrderBy(b => b.Date).ToList();
        if (ordered.Count == 0) return MarketContext.Unavailable("no-data");

        var last = ordered[^1];
        var ageDays = (VietnamDate.Today(nowUtc) - last.Date.Date).Days;
        if (ageDays > MaxLastBarAgeDays) return MarketContext.Unavailable("stale");

        if (ordered.Count < MinSessions) return MarketContext.Unavailable("short-history");

        var scaled = IndexBarScaling.ToPoints(ordered);
        if (scaled == null) return MarketContext.Unavailable("scale-out-of-range");
        var closes = scaled.Select(b => b.Close).ToList();
        var close = closes[^1];

        var n = closes.Count;
        var sma20 = Average(closes, n - ShortWindow, ShortWindow);
        var sma50 = Average(closes, n - LongWindow, LongWindow);
        var sma20Prev5 = Average(closes, n - ShortWindow - SlopeLookback, ShortWindow);
        var return20 = (close / closes[n - 1 - ReturnLookback] - 1m) * 100m;
        var high50 = closes.Skip(n - LongWindow).Max();
        var drawdown = (close / high50 - 1m) * 100m;
        var vsSma50 = (close / sma50 - 1m) * 100m;

        var below = close < sma50 * (1m - BandFraction);
        var above = close > sma50 * (1m + BandFraction);
        var falling = sma20 < sma20Prev5;
        var rising = sma20 > sma20Prev5;
        var state = above && rising ? MarketContext.StateFavourable
            : below && falling ? MarketContext.StateAdverse
            : MarketContext.StateSideways;

        var asOf = last.Date.Date;
        var numbers = string.Create(Inv, $"đóng cửa {Pts(close)}, MA20 {Pts(sma20)} (5 phiên trước {Pts(sma20Prev5)}), MA50 {Pts(sma50)}, so MA50 {Signed(vsSma50)}%");
        var stamp = $"số liệu tới phiên {asOf:dd/MM}";

        var (label, rule, banner) = state switch
        {
            MarketContext.StateFavourable => ("Thị trường thuận",
                $"Thuận = đóng cửa trên MA50 hơn 1% và MA20 đang dốc lên. {numbers}.",
                $"VN-Index trên MA50 hơn 1% và MA20 đang dốc lên ({stamp})."),
            MarketContext.StateAdverse => ("Thị trường nghịch",
                $"Nghịch = đóng cửa dưới MA50 hơn 1% và MA20 đang dốc xuống. {numbers}.",
                $"VN-Index dưới MA50 hơn 1% và MA20 đang dốc xuống ({stamp})."),
            _ => ("Đi ngang / chưa rõ",
                $"Không thoả điều kiện thuận hay nghịch (cần lệch MA50 hơn 1% và MA20 cùng chiều). {numbers}.",
                $"VN-Index đi ngang / chưa rõ: {numbers} ({stamp}).")
        };

        return new MarketContext
        {
            Available = true, State = state, StateLabel = label, Rule = rule, Banner = banner, AsOf = asOf, Sessions = n,
            Close = Round(close), Sma20 = Round(sma20), Sma50 = Round(sma50), Sma20Prev5 = Round(sma20Prev5),
            VsSma50Pct = Round(vsSma50), Return20Pct = Round(return20), DrawdownFrom50HighPct = Round(drawdown)
        };
    }

    private static decimal Average(List<decimal> closes, int start, int count)
    {
        var sum = 0m;
        for (var i = start; i < start + count; i++) sum += closes[i];
        return sum / count;
    }

    private static decimal Round(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);
    /// <summary>Dạng Việt Nam (1.653,9) dựng tay từ định dạng bất biến: không phụ thuộc dữ liệu văn hoá của máy (container có thể chạy chế độ globalization bất biến).</summary>
    private static string Pts(decimal v) => Round(v).ToString("#,0.##", Inv).Replace(',', '~').Replace('.', ',').Replace('~', '.');
    private static string Signed(decimal v) => (v > 0 ? "+" : "") + Round(v).ToString("0.##", Inv);
}
