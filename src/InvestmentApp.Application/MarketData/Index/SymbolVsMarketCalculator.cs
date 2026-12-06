using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Character;
using InvestmentApp.Application.MarketData.Screener;

namespace InvestmentApp.Application.MarketData.Index;

/// <summary>
/// So sánh mã với VN-Index: hàm thuần, mọi ngưỡng là hằng số có tên (không chỉnh theo từng lần gọi). Nến mã và nến chỉ số nối theo NGÀY (inner join); lợi suất tính trên các nến chung liên tiếp.
/// Thiếu dữ liệu thì ẩn số kèm n, đóng (không đoán). Beta chỉ là số của nguồn. Chữ ra ngoài không có lời khuyên: chỉ bối cảnh kèm "không phải khuyến nghị".
/// </summary>
public static class SymbolVsMarketCalculator
{
    public const int ShortReturnSessions = 20;
    public const int LongReturnSessions = 60;
    public const int CorrelationMaxWindow = 60;
    public const int CorrelationMinReturns = 40;
    public const int RelativeStrengthSessions = 20;
    /// <summary>Dải "tương đương" của sức mạnh tương đối: đổi tỷ lệ trong ±2% (biên tính là tương đương).</summary>
    public const decimal RelativeStrengthBandPct = 2m;
    /// <summary>Phiên "giảm mạnh" của VN-Index: giảm hơn 1% (đúng −1% không tính).</summary>
    public const decimal DownDayThreshold = -0.01m;
    public const int DownDayMinSessions = 5;
    public const int DownDayMaxLookbackReturns = 250;
    /// <summary>Nến chung cuối được cách nến cuối của chỉ số tối đa bấy nhiêu ngày lịch (cùng ngưỡng nến cũ của bối cảnh thị trường).</summary>
    public const int MaxStockLagDays = MarketContextEvaluator.MaxLastBarAgeDays;

    public const string InsufficientNote = "chưa đủ dữ liệu";
    public const string NonPositiveBetaNote = StockCharacterRules.NonPositiveBetaNote;
    public const string Disclaimer = "Đây là bối cảnh, không phải khuyến nghị.";
    public const string BetaSource = "Beta do nhà cung cấp dữ liệu (24hmoney) công bố; không tự tính và không phải tương quan.";

    private static readonly IReadOnlyList<string> RuleTexts = new[]
    {
        "Nến của mã và của VN-Index được nối theo ngày; ngày chỉ một bên có nến bị bỏ.",
        "Lợi suất 20 và 60 phiên: đổi giá đóng cửa qua 20 hoặc 60 phiên chung (cần 21 hoặc 61 nến chung).",
        "Tương quan: hệ số Pearson của lợi suất ngày trong tối đa 60 phiên gần nhất, chỉ in khi có từ 40 lợi suất chung.",
        "Sức mạnh tương đối 20 phiên: đổi của tỷ lệ giá mã / điểm VN-Index; trong ±2% là tương đương.",
        "Phiên giảm mạnh: phiên VN-Index giảm hơn 1%; chỉ in trung bình khi có từ 5 phiên.",
        "Beta: số của nhà cung cấp dữ liệu, không phải tương quan."
    };

    private readonly record struct Pair(DateTime Date, decimal Stock, decimal Index);

    public static SymbolVsMarket Compute(string symbol, IReadOnlyList<StockPriceData>? stockBars, MarketSnapshot market, decimal? providerBeta)
    {
        // Beta ≤ 0 là "không có số" của nhà cung cấp (trả 0.0): ẩn như bộ sàng lọc, không in thành số.
        var betaUsable = providerBeta is > 0m;
        var beta = new BetaFact
        {
            Value = betaUsable ? providerBeta : null, Source = BetaSource,
            Note = providerBeta == null ? "chưa có" : betaUsable ? null : NonPositiveBetaNote
        };
        var ctx = market.Context;
        var marketBlock = new MarketBlock
        {
            Available = ctx.Available, State = ctx.State, StateLabel = ctx.StateLabel, Banner = ctx.Banner, AsOf = ctx.AsOf
        };

        if (!ctx.Available || market.Bars.Count == 0)
            return Closed(symbol, "market-unavailable", MarketContext.UnavailableText, marketBlock, beta);

        var index = market.Bars.Where(b => b.Close > 0).GroupBy(b => b.Date.Date).Select(g => g.Last()).ToDictionary(b => b.Date.Date, b => b.Close);
        var aligned = (stockBars ?? Array.Empty<StockPriceData>())
            .Where(b => b.Close > 0)
            .GroupBy(b => b.Date.Date).Select(g => g.Last())
            .OrderBy(b => b.Date)
            .Where(b => index.ContainsKey(b.Date.Date))
            .Select(b => new Pair(b.Date.Date, b.Close, index[b.Date.Date]))
            .ToList();

        if (aligned.Count < 2)
            return Closed(symbol, "no-stock-data", "Chưa có đủ nến của mã trùng ngày với VN-Index", marketBlock, beta, aligned.Count);

        var indexLast = index.Keys.Max();
        if ((indexLast - aligned[^1].Date).Days > MaxStockLagDays)
            return Closed(symbol, "stock-stale", "Nến của mã đã cũ so với VN-Index", marketBlock, beta, aligned.Count);

        var returns = new List<(decimal Stock, decimal Index)>();
        for (var i = 1; i < aligned.Count; i++)
            returns.Add((aligned[i].Stock / aligned[i - 1].Stock - 1m, aligned[i].Index / aligned[i - 1].Index - 1m));

        var rs = RelativeStrength(aligned);
        var situation = BuildSituation(ctx.State, rs.Trend);

        return new SymbolVsMarket
        {
            Symbol = symbol, Available = true, Market = marketBlock, Beta = beta,
            AlignedSessions = aligned.Count, OverlapReturns = returns.Count,
            Return20 = PeriodReturnOf(aligned, ShortReturnSessions),
            Return60 = PeriodReturnOf(aligned, LongReturnSessions),
            Correlation = CorrelationOf(returns),
            RelativeStrength20 = rs,
            DownDays = DownDaysOf(returns),
            Situation = situation, Disclaimer = situation == null ? null : Disclaimer,
            Rules = RuleTexts
        };
    }

    private static SymbolVsMarket Closed(string symbol, string code, string reason, MarketBlock market, BetaFact beta, int aligned = 0) => new()
    {
        AlignedSessions = aligned, Symbol = symbol, Available = false, UnavailableCode = code, UnavailableReason = reason, Market = market, Beta = beta,
        Return20 = new PeriodReturn { Note = InsufficientNote }, Return60 = new PeriodReturn { Note = InsufficientNote },
        Correlation = new CorrelationFact { Note = InsufficientNote },
        RelativeStrength20 = new RelativeStrengthFact { Note = InsufficientNote },
        DownDays = new DownDayFact { Note = InsufficientNote },
        Rules = RuleTexts
    };

    private static PeriodReturn PeriodReturnOf(List<Pair> a, int sessions)
    {
        if (a.Count < sessions + 1) return new PeriodReturn { Note = InsufficientNote };
        var now = a[^1];
        var then = a[a.Count - 1 - sessions];
        var stock = (now.Stock / then.Stock - 1m) * 100m;
        var idx = (now.Index / then.Index - 1m) * 100m;
        return new PeriodReturn { StockPct = Round(stock), IndexPct = Round(idx), DifferencePoints = Round(Round(stock) - Round(idx)) };
    }

    private static RelativeStrengthFact RelativeStrength(List<Pair> a)
    {
        if (a.Count < RelativeStrengthSessions + 1) return new RelativeStrengthFact { Note = InsufficientNote };
        var now = a[^1];
        var then = a[a.Count - 1 - RelativeStrengthSessions];
        // (sNow/iNow) / (sThen/iThen) − 1, nhân chéo để không dính sai số chia (biên ±2% phải đúng).
        var change = Round(((now.Stock * then.Index) / (then.Stock * now.Index) - 1m) * 100m);
        var (trend, label) = change > RelativeStrengthBandPct ? ("manh-hon", "Mạnh hơn thị trường")
            : change < -RelativeStrengthBandPct ? ("yeu-hon", "Yếu hơn thị trường")
            : ("tuong-duong", "Tương đương thị trường");
        return new RelativeStrengthFact { ChangePct = change, Trend = trend, TrendLabel = label };
    }

    private static CorrelationFact CorrelationOf(List<(decimal Stock, decimal Index)> returns)
    {
        var window = returns.Skip(Math.Max(0, returns.Count - CorrelationMaxWindow)).ToList();
        var n = window.Count;
        if (n < CorrelationMinReturns) return new CorrelationFact { Sessions = n, Shown = false, Note = InsufficientNote };

        var xs = window.Select(r => (double)r.Index).ToArray();
        var ys = window.Select(r => (double)r.Stock).ToArray();
        var mx = xs.Average();
        var my = ys.Average();
        double sxy = 0, sxx = 0, syy = 0;
        for (var i = 0; i < n; i++)
        {
            sxy += (xs[i] - mx) * (ys[i] - my);
            sxx += (xs[i] - mx) * (xs[i] - mx);
            syy += (ys[i] - my) * (ys[i] - my);
        }
        // Mã không đổi giá (hoặc chỉ số không đổi) thì tương quan không xác định: ẩn, không in 0.
        if (sxx <= 1e-18 || syy <= 1e-18) return new CorrelationFact { Sessions = n, Shown = false, Note = InsufficientNote };

        var r = Math.Clamp(sxy / Math.Sqrt(sxx * syy), -1d, 1d);
        return new CorrelationFact { Value = Round((decimal)r), Sessions = n, Shown = true };
    }

    private static DownDayFact DownDaysOf(List<(decimal Stock, decimal Index)> returns)
    {
        var recent = returns.Skip(Math.Max(0, returns.Count - DownDayMaxLookbackReturns));
        var down = recent.Where(r => r.Index < DownDayThreshold).ToList();
        if (down.Count < DownDayMinSessions)
            return new DownDayFact { Sessions = down.Count, Shown = false, Note = InsufficientNote };
        return new DownDayFact
        {
            Sessions = down.Count, Shown = true,
            AvgStockReturnPct = Round(down.Average(r => r.Stock) * 100m),
            AvgIndexReturnPct = Round(down.Average(r => r.Index) * 100m)
        };
    }

    private static string? BuildSituation(string? marketState, string? trend)
    {
        if (marketState == null || trend == null) return null;
        var market = marketState switch
        {
            MarketContext.StateFavourable => "Thị trường đang thuận",
            MarketContext.StateAdverse => "Thị trường đang nghịch",
            _ => "Thị trường đang đi ngang / chưa rõ"
        };
        var stock = trend switch
        {
            "manh-hon" => "mã này mạnh hơn thị trường 20 phiên qua (tỷ lệ giá mã / VN-Index tăng hơn 2%)",
            "yeu-hon" => "mã này yếu hơn thị trường 20 phiên qua (tỷ lệ giá mã / VN-Index giảm hơn 2%)",
            _ => "mã này đi cùng thị trường 20 phiên qua (tỷ lệ giá mã / VN-Index lệch trong 2%)"
        };
        return $"{market}; {stock}. {Disclaimer}";
    }

    private static decimal Round(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);
}
