using System.Globalization;
using System.Text;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Patterns;
using InvestmentApp.Application.MarketData.Scenarios;

namespace InvestmentApp.Infrastructure.Tests.Backtest;

/// <summary>Một quan sát: tình tiết <see cref="Key"/> ở nhóm tuổi <see cref="Bucket"/>, tại phiên <see cref="Index"/>; vào ở giá mở cửa phiên kế tiếp, cắt lỗ = <see cref="Stop"/> (mức làm kịch bản sai).</summary>
public sealed record ScenarioObservation(string Symbol, string Key, string Bucket, int Index, DateTime Date, decimal Level, decimal Stop, bool BecameBearTrap);

/// <summary>Kết quả mô phỏng một lệnh MUA (kịch bản tăng). Biên độ đi ngược là phân số giá vào (0,02 = 2%).</summary>
public sealed record BullishTrade(ScenarioObservation Obs, TradeOutcome Outcome, decimal Entry, decimal Adverse2, decimal AdverseFull);

/// <summary>Kết quả đo kịch bản giảm: đổi giá đóng cửa sau 5/10/20 phiên so với giá mở cửa phiên vào (đơn vị: phần trăm), đóng cửa dưới giá vào ở phiên +10, giảm thêm tối đa (phần trăm).</summary>
public sealed record BearishTrade(ScenarioObservation Obs, bool Observed, double Chg5, double Chg10, double Chg20, bool BelowEntry10, double MaxDrop);

/// <summary>
/// Lõi back-test v2 (CHỈ dùng trong dự án test): đi từng ngày của mỗi mã bằng CHÍNH <see cref="ScenarioTimeline"/> của sản phẩm, mỗi (tình tiết, nhóm tuổi) cho đúng MỘT quan sát vào ngày đầu tiên nhóm tuổi đó đạt tới
/// (nhóm "1-5" chỉ có khi tình tiết còn hiệu lực ở phiên kế tiếp, nên đã loại các lần hỏng ngay: không thiên lệch người sống sót). Không gọi mạng, không ghi.
/// Kịch bản tăng (vượt đỉnh, bẫy giảm): vào mở cửa phiên sau; cắt lỗ = mức làm kịch bản sai; R = giá vào − cắt lỗ; thành công = chạm giá vào + 2R trước cắt lỗ; nến chạm cả hai tính là cắt lỗ; hết hạn sau 20 phiên;
/// bỏ qua khi mở cửa khoá kịch trần hoặc R ≤ 0. Kịch bản giảm (bẫy tăng, thủng đáy): đo đổi giá sau 5/10/20 phiên; chỉ tính khi đủ 20 phiên sau phiên vào.
/// </summary>
public static class ScenarioBacktestCore
{
    public const int TimeoutSessions = 20;
    public const int ForwardHorizon = 20;
    private static readonly string[] BullishKeys = { ScenarioKeys.Breakout20, ScenarioKeys.Breakout55, ScenarioKeys.BearTrap };
    private static readonly string[] BearishKeys = { ScenarioKeys.FailedBreakout, ScenarioKeys.Breakdown20 };

    public static List<ScenarioObservation> Observations(string symbol, IReadOnlyList<StockPriceData> input)
    {
        var timeline = ScenarioTimeline.Build(input);
        var bars = timeline.Bars;
        var list = new List<ScenarioObservation>();
        foreach (var i in timeline.Instances)
        {
            var trap = timeline.BecameBearTrap(i);
            list.Add(new ScenarioObservation(symbol, i.Key, "0", i.SignalIndex, bars[i.SignalIndex].Date, i.Level, i.InvalidationLevel, trap));
            var next = i.SignalIndex + 1;
            if (next <= i.ActiveThrough)
                list.Add(new ScenarioObservation(symbol, i.Key, "1-5", next, bars[next].Date, i.Level, i.InvalidationLevel, trap));
        }
        return list;
    }

    public static BullishTrade Bullish(ScenarioObservation o, IReadOnlyList<StockPriceData> input)
    {
        var bars = input.OrderBy(b => b.Date).ToList();
        var e = o.Index + 1;
        if (e >= bars.Count) return new BullishTrade(o, TradeOutcome.NotObserved, 0, 0, 0);
        var entry = bars[e].Open;
        var r = entry - o.Stop;
        if (entry <= 0 || r <= 0 || entry >= PatternBacktestCore.LimitUpPrice(bars[o.Index].Close))
            return new BullishTrade(o, TradeOutcome.Skipped, entry, 0, 0);

        var target = entry + 2m * r;
        var last = Math.Min(bars.Count - 1, e + TimeoutSessions - 1);
        var outcome = TradeOutcome.Timeout;
        var exit = last;
        for (var k = e; k <= last; k++)
        {
            // kiểm cắt lỗ TRƯỚC: nến chạm cả hai tính là cắt lỗ; nến vào lệnh cũng có thể chạm cắt lỗ
            if (bars[k].Low <= o.Stop) { outcome = TradeOutcome.Trap; exit = k; break; }
            if (bars[k].High >= target) { outcome = TradeOutcome.Success; exit = k; break; }
        }
        if (outcome == TradeOutcome.Timeout && e + TimeoutSessions - 1 > bars.Count - 1) outcome = TradeOutcome.NotObserved;
        return new BullishTrade(o, outcome, entry, Drop(entry, MinLow(bars, e, Math.Min(bars.Count - 1, e + 1))), Drop(entry, MinLow(bars, e, exit)));
    }

    public static BearishTrade Bearish(ScenarioObservation o, IReadOnlyList<StockPriceData> input)
    {
        var bars = input.OrderBy(b => b.Date).ToList();
        var e = o.Index + 1;
        if (e + ForwardHorizon > bars.Count - 1) return new BearishTrade(o, false, 0, 0, 0, false, 0);
        var entry = bars[e].Open;
        if (entry <= 0) return new BearishTrade(o, false, 0, 0, 0, false, 0);
        double Chg(int k) => (double)((bars[e + k].Close - entry) / entry * 100m);
        var maxDrop = (double)((entry - MinLow(bars, e, e + ForwardHorizon)) / entry * 100m);
        return new BearishTrade(o, true, Chg(5), Chg(10), Chg(20), bars[e + 10].Close < entry, Math.Max(0, maxDrop));
    }

    /// <summary>Chạy trọn vẹn: mỗi mã → quan sát → mô phỏng → tổng hợp thành các dòng của <see cref="ScenarioSnapshot"/>.</summary>
    public static List<ScenarioRowRaw> Run(IEnumerable<(string Symbol, IReadOnlyList<StockPriceData> Bars)> series)
    {
        var bullish = new List<BullishTrade>();
        var bearish = new List<BearishTrade>();
        foreach (var (symbol, bars) in series)
        {
            var sorted = bars.OrderBy(b => b.Date).ToList();
            foreach (var o in Observations(symbol, sorted))
            {
                if (BullishKeys.Contains(o.Key)) bullish.Add(Bullish(o, sorted));
                else if (BearishKeys.Contains(o.Key)) bearish.Add(Bearish(o, sorted));
            }
        }
        return Summarise(bullish, bearish);
    }

    public static List<ScenarioRowRaw> Summarise(IEnumerable<BullishTrade> bullish, IEnumerable<BearishTrade> bearish)
    {
        var rows = new List<ScenarioRowRaw>();
        foreach (var g in bullish.GroupBy(t => (t.Obs.Key, t.Obs.Bucket)))
        {
            var done = g.Where(t => t.Outcome is TradeOutcome.Success or TradeOutcome.Trap or TradeOutcome.Timeout).ToList();
            var a2 = done.Select(t => (double)t.Adverse2).OrderBy(x => x).ToArray();
            var af = done.Select(t => (double)t.AdverseFull).OrderBy(x => x).ToArray();
            rows.Add(new ScenarioRowRaw(g.Key.Key, g.Key.Bucket, done.Count, Clusters(done.Select(t => t.Obs.Date)),
                g.Count(t => t.Outcome == TradeOutcome.Skipped), g.Count(t => t.Outcome == TradeOutcome.NotObserved),
                new BullishRaw(done.Count(t => t.Outcome == TradeOutcome.Success), done.Count(t => t.Outcome == TradeOutcome.Trap), done.Count(t => t.Outcome == TradeOutcome.Timeout),
                    new ExcursionRaw(Pct(a2, 50), Pct(a2, 90)), new ExcursionRaw(Pct(af, 50), Pct(af, 90))), null));
        }
        foreach (var g in bearish.GroupBy(t => (t.Obs.Key, t.Obs.Bucket)))
        {
            var done = g.Where(t => t.Observed).ToList();
            double[] Sorted(Func<BearishTrade, double> f) => done.Select(f).OrderBy(x => x).ToArray();
            var forward = new[] { (5, Sorted(t => t.Chg5)), (10, Sorted(t => t.Chg10)), (20, Sorted(t => t.Chg20)) }
                .Select(x => new ForwardRaw(x.Item1, Round1(Raw(x.Item2, 10)), Round1(Raw(x.Item2, 50)), Round1(Raw(x.Item2, 90)))).ToList();
            var drop = Sorted(t => t.MaxDrop);
            rows.Add(new ScenarioRowRaw(g.Key.Key, g.Key.Bucket, done.Count, Clusters(done.Select(t => t.Obs.Date)), 0, g.Count(t => !t.Observed), null,
                new BearishRaw(forward, done.Count(t => t.BelowEntry10), new ExcursionRaw(Round1(Raw(drop, 50)), Round1(Raw(drop, 90))),
                    g.Key.Key == ScenarioKeys.Breakdown20 ? done.Count(t => t.Obs.BecameBearTrap) : null)));
        }
        var order = ScenarioKeys.All.ToList();
        return rows.OrderBy(r => order.IndexOf(r.Key)).ThenBy(r => r.Bucket == "0" ? 0 : 1).ToList();
    }

    /// <summary>Số cụm ngày: các ngày cách nhau không quá 5 ngày gộp thành một.</summary>
    private static int Clusters(IEnumerable<DateTime> dates)
    {
        var clusters = 0;
        DateTime? prev = null;
        foreach (var d in dates.Select(x => x.Date).OrderBy(x => x))
        {
            if (prev == null || (d - prev.Value).TotalDays > 5) clusters++;
            prev = d;
        }
        return clusters;
    }

    private static double Raw(double[] sorted, int p) => PatternBacktestCore.Percentile(sorted, p) ?? 0;
    private static double Pct(double[] sortedFractions, int p) => Round1(Raw(sortedFractions, p) * 100);
    private static double Round1(double v) => Math.Round(v, 1, MidpointRounding.AwayFromZero);

    /// <summary>Đoạn mã C# dán vào <c>ScenarioStatsBuilder.Snapshot</c> sau lần chạy trực tiếp; số theo văn hoá bất biến.</summary>
    public static string ToSnapshotCode(IReadOnlyList<ScenarioRowRaw> rows, DateTime runDate, DateTime from, DateTime to, string universe)
    {
        var inv = CultureInfo.InvariantCulture;
        string D(DateTime d) => $"new DateTime({d.Year}, {d.Month}, {d.Day})";
        string N(double v) => v.ToString("0.0", inv);
        string X(ExcursionRaw e) => $"new ExcursionRaw({N(e.P50)}, {N(e.P90)})";
        var sb = new StringBuilder();
        sb.AppendLine($"new ScenarioSnapshot({D(runDate)}, {D(from)}, {D(to)}, \"{universe}\", new[]");
        sb.AppendLine("{");
        foreach (var r in rows)
        {
            var bu = r.Bullish == null ? "null" : $"new BullishRaw({r.Bullish.Success}, {r.Bullish.StopFirst}, {r.Bullish.Timeout}, {X(r.Bullish.TwoSessions)}, {X(r.Bullish.WholeTrade)})";
            var be = r.Bearish == null
                ? "null"
                : $"new BearishRaw(new[] {{ {string.Join(", ", r.Bearish.Forward.Select(f => $"new ForwardRaw({f.Sessions}, {N(f.P10)}, {N(f.P50)}, {N(f.P90)})"))} }}, {r.Bearish.ClosedBelowEntryAt10}, {X(r.Bearish.MaxFurtherDrop)}, {(r.Bearish.BecameBearTrap?.ToString(inv) ?? "null")})";
            sb.AppendLine($"    new ScenarioRowRaw(\"{r.Key}\", \"{r.Bucket}\", {r.Episodes}, {r.Clusters}, {r.Skipped}, {r.Censored}, {bu}, {be}),");
        }
        sb.AppendLine("})");
        return sb.ToString();
    }

    /// <summary>Báo cáo chữ: mỗi dòng một (kịch bản, nhóm tuổi) với số đếm; không in tỉ lệ (tỉ lệ do sản phẩm tính, có cổng 30 lần và 30 cụm).</summary>
    public static string Format(IReadOnlyList<ScenarioRowRaw> rows, int symbols, DateTime from, DateTime to)
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.AppendLine($"Back-test kịch bản VN30 hiện tại: {symbols} mã, {from:yyyy-MM-dd} đến {to:yyyy-MM-dd}. Vào mở cửa phiên sau, cắt lỗ = mức làm kịch bản sai, R từ giá vào.");
        sb.AppendLine("Đơn vị biên độ và đổi giá: phần trăm giá vào. Chỉ ĐẾM ở đây; tỉ lệ và khoảng tin cậy do sản phẩm tính khi đủ 30 lần độc lập và 30 cụm.");
        sb.AppendLine();
        foreach (var r in rows)
        {
            sb.Append($"{r.Key,-16} nhóm {r.Bucket,-3} | n={r.Episodes} cụm={r.Clusters} bỏ qua={r.Skipped} chưa đủ phiên={r.Censored}");
            if (r.Bullish is { } b)
                sb.Append(string.Format(inv, " | đạt +2R={0} chạm mức sai={1} hết hạn={2} | ngược 2 phiên p50/p90={3}/{4} cả lệnh={5}/{6}", b.Success, b.StopFirst, b.Timeout,
                    b.TwoSessions.P50, b.TwoSessions.P90, b.WholeTrade.P50, b.WholeTrade.P90));
            if (r.Bearish is { } be)
                sb.Append(string.Format(inv, " | đổi giá {0} | dưới giá vào sau 10 phiên={1} | giảm thêm tối đa p50/p90={2}/{3}{4}",
                    string.Join(" ", be.Forward.Select(f => $"+{f.Sessions}: {f.P10}/{f.P50}/{f.P90}")), be.ClosedBelowEntryAt10, be.MaxFurtherDrop.P50, be.MaxFurtherDrop.P90,
                    be.BecameBearTrap is { } t ? $" | thành bẫy giảm={t}" : ""));
            sb.AppendLine();
        }
        return sb.ToString();
    }

    private static decimal Drop(decimal entry, decimal low) => entry <= 0 ? 0 : Math.Max(0m, (entry - low) / entry);

    private static decimal MinLow(List<StockPriceData> bars, int from, int to)
    {
        var min = decimal.MaxValue;
        for (var k = Math.Max(0, from); k <= to; k++) min = Math.Min(min, bars[k].Low);
        return min;
    }
}
