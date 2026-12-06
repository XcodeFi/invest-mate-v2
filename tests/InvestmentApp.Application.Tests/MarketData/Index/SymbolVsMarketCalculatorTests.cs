using System.Text.RegularExpressions;
using FluentAssertions;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Index;
using InvestmentApp.Application.MarketData.Screener;
using Xunit;

namespace InvestmentApp.Application.Tests.MarketData.Index;

/// <summary>
/// So sánh mã với VN-Index: hàm thuần trên nến đã căn theo NGÀY (inner join), mọi ngưỡng cố định ghim ở biên, thiếu dữ liệu thì ẩn số (kèm n), không bao giờ ra "mua/bán/chờ".
/// </summary>
public class SymbolVsMarketCalculatorTests
{
    private static readonly DateTime Last = new(2026, 12, 4);   // thứ Sáu

    /// <summary>Nến ngày liên tiếp kết thúc ở <paramref name="last"/>, dựng từ chuỗi lợi suất (returns[i] là lợi suất vào nến i+1; số nến = returns.Count + 1).</summary>
    private static List<StockPriceData> FromReturns(string symbol, decimal start, IReadOnlyList<decimal> returns, DateTime? last = null)
    {
        var closes = new List<decimal> { start };
        foreach (var r in returns) closes.Add(closes[^1] * (1m + r));
        var end = (last ?? Last).Date;
        return closes.Select((c, i) => new StockPriceData
        {
            Symbol = symbol, Date = end.AddDays(-(closes.Count - 1 - i)), Open = c, High = c, Low = c, Close = c, Volume = 1, IsAdjusted = true
        }).ToList();
    }

    /// <summary>Lợi suất có phương sai thật, không phiên nào giảm quá 1%: -0,6% … +0,6%.</summary>
    private static List<decimal> Wave(int n) => Enumerable.Range(0, n).Select(k => 0.002m * ((k % 7) - 3)).ToList();

    private static List<decimal> Scaled(IEnumerable<decimal> r, decimal f) => r.Select(x => x * f).ToList();

    private static MarketContext Ctx(string state = MarketContext.StateSideways, DateTime? asOf = null) => new()
    {
        Available = true, State = state, AsOf = (asOf ?? Last).Date, Close = 1650m, Sessions = 70,
        StateLabel = state switch { MarketContext.StateFavourable => "Thị trường thuận", MarketContext.StateAdverse => "Thị trường nghịch", _ => "Đi ngang / chưa rõ" },
        Banner = "VN-Index ... (số liệu tới phiên 04/12)"
    };

    private static MarketSnapshot Snap(List<StockPriceData> index, string state = MarketContext.StateSideways) => new(Ctx(state, index[^1].Date), index);

    private static SymbolVsMarket Run(List<StockPriceData> stock, List<StockPriceData> index, decimal? beta = null, string state = MarketContext.StateSideways)
        => SymbolVsMarketCalculator.Compute("FPT", stock, Snap(index, state), beta);

    // ---------------- tương quan

    [Fact]
    public void perfectly_proportional_returns_give_correlation_one_and_opposite_returns_give_minus_one()
    {
        var r = Wave(80);
        var index = FromReturns("VNINDEX", 1500m, r);

        var up = Run(FromReturns("FPT", 100_000m, Scaled(r, 2m)), index);
        var down = Run(FromReturns("FPT", 100_000m, Scaled(r, -1m)), index);

        up.Correlation.Shown.Should().BeTrue();
        up.Correlation.Value.Should().Be(1.00m);
        down.Correlation.Value.Should().Be(-1.00m);
    }

    [Fact]
    public void the_correlation_window_is_the_last_60_returns_and_n_is_shown()
    {
        var r = Wave(100);
        var res = Run(FromReturns("FPT", 100_000m, r), FromReturns("VNINDEX", 1500m, r));

        res.AlignedSessions.Should().Be(101);
        res.Correlation.Sessions.Should().Be(60);
        res.Correlation.Value.Should().Be(1.00m);
    }

    [Theory]
    [InlineData(41, true)]    // 41 nến = 40 lợi suất: đủ
    [InlineData(40, false)]   // 40 nến = 39 lợi suất: chưa đủ
    public void correlation_needs_at_least_40_overlapping_returns(int sessions, bool shown)
    {
        var r = Wave(sessions - 1);
        var index = FromReturns("VNINDEX", 1500m, Wave(80));
        var stock = FromReturns("FPT", 100_000m, r);

        var res = Run(stock, index);

        res.AlignedSessions.Should().Be(sessions);
        res.Correlation.Shown.Should().Be(shown);
        res.Correlation.Sessions.Should().Be(sessions - 1, "n luôn được in, kể cả khi chưa đủ");
        if (shown) res.Correlation.Value.Should().NotBeNull();
        else { res.Correlation.Value.Should().BeNull(); res.Correlation.Note.Should().Be("chưa đủ dữ liệu"); }
    }

    [Fact]
    public void a_constant_stock_has_no_correlation_not_zero_and_not_nan()
    {
        var flat = Enumerable.Repeat(0m, 79).ToList();

        var res = Run(FromReturns("FPT", 100_000m, flat), FromReturns("VNINDEX", 1500m, Wave(79)));

        res.Correlation.Value.Should().BeNull();
        res.Correlation.Shown.Should().BeFalse();
    }

    // ---------------- căn theo ngày

    [Fact]
    public void a_missing_stock_bar_and_an_index_only_holiday_are_dropped_by_the_date_join()
    {
        var indexReturns = Wave(69);
        var index = FromReturns("VNINDEX", 1500m, indexReturns);              // 70 nến
        var stock = FromReturns("FPT", 100_000m, indexReturns);               // cùng ngày
        stock.RemoveAt(30);                                                   // cổ phiếu thiếu một phiên (tạm ngừng) mà chỉ số có
        stock.Add(new StockPriceData { Symbol = "FPT", Date = Last.AddDays(-200), Close = 90_000m, Open = 90_000m, High = 90_000m, Low = 90_000m, IsAdjusted = true }); // nến của mã mà chỉ số không có

        var res = Run(stock.OrderBy(b => b.Date).ToList(), index);

        res.AlignedSessions.Should().Be(69);
        res.OverlapReturns.Should().Be(68);
    }

    [Fact]
    public void duplicate_dates_keep_the_last_bar_and_unordered_input_is_sorted()
    {
        var r = Wave(60);
        var index = FromReturns("VNINDEX", 1500m, r);
        var stock = FromReturns("FPT", 100_000m, r);
        stock.Add(new StockPriceData { Symbol = "FPT", Date = stock[^1].Date, Open = 1, High = 1, Low = 1, Close = stock[^1].Close, Volume = 1, IsAdjusted = true });
        stock.Reverse();

        var res = Run(stock, index);

        res.AlignedSessions.Should().Be(61);
        res.Return20.StockPct.Should().Be(res.Return20.IndexPct);
    }

    // ---------------- lợi suất 20 và 60 phiên

    [Fact]
    public void returns_over_20_and_60_sessions_and_the_gap_in_percentage_points()
    {
        // 61 nến: 60 lợi suất. Mã tăng đều 1% mỗi phiên, chỉ số đi ngang.
        var stock = FromReturns("FPT", 100_000m, Enumerable.Repeat(0.01m, 60).ToList());
        var index = FromReturns("VNINDEX", 1500m, Enumerable.Repeat(0m, 60).ToList());

        var res = Run(stock, index);

        res.Return20.StockPct.Should().Be(Math.Round((decimal)(Math.Pow(1.01, 20) - 1) * 100m, 2, MidpointRounding.AwayFromZero));
        res.Return20.IndexPct.Should().Be(0m);
        res.Return20.DifferencePoints.Should().Be(res.Return20.StockPct);
        res.Return60.StockPct.Should().Be(Math.Round((decimal)(Math.Pow(1.01, 60) - 1) * 100m, 2, MidpointRounding.AwayFromZero));
        res.Return60.DifferencePoints.Should().Be(res.Return60.StockPct);
    }

    [Theory]
    [InlineData(61, true, true)]    // 61 nến thẳng hàng: đủ cho 60 phiên
    [InlineData(60, true, false)]   // 60 nến: chỉ đủ 20
    [InlineData(21, true, false)]   // 21 nến: vừa đủ 20
    [InlineData(20, false, false)]  // 20 nến: không đủ 20
    public void return_windows_need_n_plus_one_aligned_closes(int sessions, bool has20, bool has60)
    {
        var r = Wave(sessions - 1);
        var res = Run(FromReturns("FPT", 100_000m, r), FromReturns("VNINDEX", 1500m, r));

        (res.Return20.DifferencePoints != null).Should().Be(has20);
        (res.Return60.DifferencePoints != null).Should().Be(has60);
        if (!has20) res.Return20.Note.Should().Be("chưa đủ dữ liệu");
        if (!has60) res.Return60.Note.Should().Be("chưa đủ dữ liệu");
    }

    // ---------------- sức mạnh tương đối 20 phiên

    [Theory]
    [InlineData(0.10, "manh-hon")]    // mã +10% so với chỉ số đi ngang: tỷ lệ +10%
    [InlineData(-0.10, "yeu-hon")]
    [InlineData(0.01, "tuong-duong")]
    [InlineData(-0.01, "tuong-duong")]
    public void relative_strength_over_20_sessions_is_banded_at_plus_minus_2_percent(double stockMove, string expected)
    {
        var stock = FromReturns("FPT", 100_000m, Enumerable.Range(0, 20).Select(i => i == 19 ? (decimal)stockMove : 0m).ToList());
        var index = FromReturns("VNINDEX", 1500m, Enumerable.Repeat(0m, 20).ToList());

        var res = Run(stock, index);

        res.RelativeStrength20.Trend.Should().Be(expected);
        res.RelativeStrength20.ChangePct.Should().Be(Math.Round((decimal)stockMove * 100m, 2, MidpointRounding.AwayFromZero));
    }

    [Theory]
    [InlineData(0.02, "tuong-duong")]    // đúng +2,00%: biên không tính là mạnh hơn
    [InlineData(0.0201, "manh-hon")]
    [InlineData(-0.02, "tuong-duong")]
    [InlineData(-0.0201, "yeu-hon")]
    public void the_band_edge_is_inclusive_to_in_line(double stockMove, string expected)
    {
        var stock = FromReturns("FPT", 100_000m, Enumerable.Range(0, 20).Select(i => i == 19 ? (decimal)stockMove : 0m).ToList());
        var index = FromReturns("VNINDEX", 1500m, Enumerable.Repeat(0m, 20).ToList());

        Run(stock, index).RelativeStrength20.Trend.Should().Be(expected);
    }

    [Fact]
    public void relative_strength_needs_21_aligned_closes()
    {
        var r = Wave(19);   // 20 nến
        var res = Run(FromReturns("FPT", 100_000m, r), FromReturns("VNINDEX", 1500m, r));

        res.RelativeStrength20.Trend.Should().BeNull();
        res.RelativeStrength20.ChangePct.Should().BeNull();
        res.RelativeStrength20.Note.Should().Be("chưa đủ dữ liệu");
    }

    [Fact]
    public void relative_strength_compares_the_ratio_so_a_fall_smaller_than_the_market_reads_as_stronger()
    {
        // chỉ số -10% trong 20 phiên, mã -5%: tỷ lệ mã / chỉ số tăng.
        var index = FromReturns("VNINDEX", 1500m, Enumerable.Range(0, 20).Select(i => i == 19 ? -0.10m : 0m).ToList());
        var stock = FromReturns("FPT", 100_000m, Enumerable.Range(0, 20).Select(i => i == 19 ? -0.05m : 0m).ToList());

        var res = Run(stock, index);

        res.RelativeStrength20.Trend.Should().Be("manh-hon");
        res.RelativeStrength20.ChangePct.Should().BeGreaterThan(2m);
    }

    // ---------------- phiên chỉ số giảm mạnh

    [Fact]
    public void down_day_behaviour_averages_the_stock_on_sessions_the_index_fell_more_than_1_percent()
    {
        var idx = Wave(79).ToList();
        var stk = Scaled(idx, 1m);
        foreach (var k in new[] { 10, 20, 30, 40, 50, 60 }) { idx[k] = -0.02m; stk[k] = -0.03m; }

        var res = Run(FromReturns("FPT", 100_000m, stk), FromReturns("VNINDEX", 1500m, idx));

        res.DownDays.Shown.Should().BeTrue();
        res.DownDays.Sessions.Should().Be(6);
        res.DownDays.AvgIndexReturnPct.Should().Be(-2m);
        res.DownDays.AvgStockReturnPct.Should().Be(-3m);
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(4, false)]
    public void down_day_behaviour_is_hidden_below_5_sessions_but_n_is_still_shown(int downDays, bool shown)
    {
        var idx = Wave(79).ToList();
        var stk = idx.ToList();
        for (var k = 0; k < downDays; k++) { idx[10 + k * 5] = -0.02m; stk[10 + k * 5] = -0.03m; }

        var res = Run(FromReturns("FPT", 100_000m, stk), FromReturns("VNINDEX", 1500m, idx));

        res.DownDays.Sessions.Should().Be(downDays);
        res.DownDays.Shown.Should().Be(shown);
        if (!shown) { res.DownDays.AvgStockReturnPct.Should().BeNull(); res.DownDays.AvgIndexReturnPct.Should().BeNull(); }
    }

    [Fact]
    public void down_days_are_counted_over_the_last_250_returns_only_the_oldest_boundary_return_in_and_the_one_before_it_out()
    {
        var idx = Wave(251).ToList();      // 251 lợi suất: chỉ 250 lợi suất cuối được xét, lợi suất đầu (chỉ số 0) bị cắt
        var stk = idx.ToList();
        foreach (var k in new[] { 0, 1, 100, 120, 140, 160 }) { idx[k] = -0.02m; stk[k] = -0.03m; }

        var res = Run(FromReturns("FPT", 100_000m, stk), FromReturns("VNINDEX", 1500m, idx));

        res.AlignedSessions.Should().Be(252);
        res.DownDays.Sessions.Should().Be(5, "lợi suất số 1 là biên cũ nhất còn trong 250, lợi suất số 0 đã ra ngoài");
        res.DownDays.Shown.Should().BeTrue();
        res.DownDays.AvgIndexReturnPct.Should().Be(-2m);
        res.DownDays.AvgStockReturnPct.Should().Be(-3m);
    }

    [Fact]
    public void exactly_two_common_bars_is_available_with_one_return_and_every_metric_says_not_enough_data()
    {
        var res = Run(FromReturns("FPT", 100_000m, new[] { 0.02m }), FromReturns("VNINDEX", 1500m, new[] { 0.01m }));

        res.Available.Should().BeTrue("hai nến chung đã đủ để nối, khác một nến chung là no-stock-data");
        res.UnavailableCode.Should().BeNull();
        res.AlignedSessions.Should().Be(2);
        res.OverlapReturns.Should().Be(1);
        res.Return20.Note.Should().Be(SymbolVsMarketCalculator.InsufficientNote);
        res.Return60.Note.Should().Be(SymbolVsMarketCalculator.InsufficientNote);
        res.Correlation.Shown.Should().BeFalse();
        res.Correlation.Note.Should().Be(SymbolVsMarketCalculator.InsufficientNote);
        res.RelativeStrength20.Note.Should().Be(SymbolVsMarketCalculator.InsufficientNote);
        res.DownDays.Shown.Should().BeFalse();
        res.DownDays.Note.Should().Be(SymbolVsMarketCalculator.InsufficientNote);
        res.Situation.Should().BeNull();
    }

    [Fact]
    public void exactly_minus_1_percent_is_not_a_down_day()
    {
        var idx = Wave(79).ToList();
        for (var k = 0; k < 8; k++) idx[10 + k * 5] = -0.01m;

        var res = Run(FromReturns("FPT", 100_000m, idx), FromReturns("VNINDEX", 1500m, idx));

        res.DownDays.Sessions.Should().Be(0);
    }

    // ---------------- beta: chỉ giá trị của nguồn, ghi nguồn, không tự tính

    [Fact]
    public void beta_is_the_provider_value_with_its_source_and_never_computed()
    {
        var r = Wave(80);
        var withBeta = Run(FromReturns("FPT", 100_000m, Scaled(r, 3m)), FromReturns("VNINDEX", 1500m, r), beta: 1.27m);
        var without = Run(FromReturns("FPT", 100_000m, Scaled(r, 3m)), FromReturns("VNINDEX", 1500m, r), beta: null);

        withBeta.Beta.Value.Should().Be(1.27m, "không phải 3 dù hồi quy từ nến sẽ ra 3");
        withBeta.Beta.Source.Should().Contain("24hmoney");
        without.Beta.Value.Should().BeNull();
        without.Beta.Note.Should().Be("chưa có");
    }

    [Theory]
    [InlineData(0.0)]      // nhà cung cấp trả 0.0 khi không có số (MCH, KLB, VPX, VCK ngày kiểm thật)
    [InlineData(-0.4)]
    public void a_non_positive_beta_is_hidden_with_the_screener_note_not_printed_as_a_number(double beta)
    {
        var r = Wave(80);

        var res = Run(FromReturns("FPT", 100_000m, r), FromReturns("VNINDEX", 1500m, r), beta: (decimal)beta);

        res.Beta.Value.Should().BeNull();
        res.Beta.Note.Should().Be("Beta ≤ 0: không dùng, không đáng tin trên dữ liệu ngày");
        res.Beta.Source.Should().Contain("24hmoney");
    }

    [Fact]
    public void the_smallest_positive_beta_is_still_shown()
    {
        var r = Wave(80);

        Run(FromReturns("FPT", 100_000m, r), FromReturns("VNINDEX", 1500m, r), beta: 0.01m).Beta.Value.Should().Be(0.01m);
    }

    [Fact]
    public void the_beta_note_is_the_one_the_screener_uses()
    {
        InvestmentApp.Application.MarketData.Character.StockCharacterRules.NonPositiveBetaNote.Should().Be(SymbolVsMarketCalculator.NonPositiveBetaNote);
    }

    [Fact]
    public void the_situation_text_itself_ends_with_the_disclaimer_and_the_separate_field_stays()
    {
        var stock = FromReturns("FPT", 100_000m, Enumerable.Range(0, 20).Select(i => i == 19 ? 0.10m : 0m).ToList());

        var res = Run(stock, FromReturns("VNINDEX", 1500m, Enumerable.Repeat(0m, 20).ToList()));

        res.Situation.Should().EndWith(SymbolVsMarketCalculator.Disclaimer);
        res.Disclaimer.Should().Be(SymbolVsMarketCalculator.Disclaimer);
    }

    // ---------------- không dùng được: đóng, không đoán

    [Fact]
    public void an_unavailable_market_gives_no_numbers_and_no_situation()
    {
        var r = Wave(80);
        var snap = new MarketSnapshot(MarketContext.Unavailable("stale"), Array.Empty<StockPriceData>());

        var res = SymbolVsMarketCalculator.Compute("FPT", FromReturns("FPT", 100_000m, r), snap, 1.1m);

        res.Available.Should().BeFalse();
        res.UnavailableCode.Should().Be("market-unavailable");
        res.UnavailableReason.Should().Be("Chưa có dữ liệu VN-Index");
        res.Return20.DifferencePoints.Should().BeNull();
        res.Correlation.Value.Should().BeNull();
        res.Situation.Should().BeNull();
        res.Beta.Value.Should().Be(1.1m, "beta là số của nguồn, độc lập với nến chỉ số");
    }

    [Fact]
    public void a_stock_with_no_bars_or_no_overlap_is_unavailable()
    {
        var index = FromReturns("VNINDEX", 1500m, Wave(80));

        var none = Run(new List<StockPriceData>(), index);
        var apart = Run(FromReturns("FPT", 100_000m, Wave(80), Last.AddDays(-400)), index);

        none.Available.Should().BeFalse();
        none.UnavailableCode.Should().Be("no-stock-data");
        apart.Available.Should().BeFalse();
        apart.UnavailableCode.Should().Be("no-stock-data");
    }

    [Fact]
    public void a_single_shared_session_is_not_a_comparison()
    {
        var index = FromReturns("VNINDEX", 1500m, Wave(80));
        var stock = FromReturns("FPT", 100_000m, new List<decimal>());   // một nến duy nhất, trùng ngày cuối của chỉ số

        var res = Run(stock, index);

        res.AlignedSessions.Should().Be(1);
        res.Available.Should().BeFalse();
        res.UnavailableCode.Should().Be("no-stock-data");
    }

    [Fact]
    public void a_stock_series_that_stopped_long_before_the_index_is_stale_not_compared()
    {
        var r = Wave(80);
        var index = FromReturns("VNINDEX", 1500m, r);
        var stock = FromReturns("FPT", 100_000m, r, Last.AddDays(-10));   // dừng cách chỉ số 10 ngày

        var res = Run(stock, index);

        res.Available.Should().BeFalse();
        res.UnavailableCode.Should().Be("stock-stale");
        res.Return20.DifferencePoints.Should().BeNull();
    }

    [Fact]
    public void the_stock_may_trail_the_index_by_up_to_4_days()
    {
        var r = Wave(80);
        var res = Run(FromReturns("FPT", 100_000m, r, Last.AddDays(-4)), FromReturns("VNINDEX", 1500m, r));

        res.Available.Should().BeTrue();
    }

    // ---------------- câu tình huống (không khuyến nghị)

    [Theory]
    [InlineData(MarketContext.StateAdverse, 0.10, "Thị trường đang nghịch; mã này mạnh hơn thị trường 20 phiên qua (tỷ lệ giá mã / VN-Index tăng hơn 2%). Đây là bối cảnh, không phải khuyến nghị.")]
    [InlineData(MarketContext.StateFavourable, -0.10, "Thị trường đang thuận; mã này yếu hơn thị trường 20 phiên qua (tỷ lệ giá mã / VN-Index giảm hơn 2%). Đây là bối cảnh, không phải khuyến nghị.")]
    [InlineData(MarketContext.StateSideways, 0.0, "Thị trường đang đi ngang / chưa rõ; mã này đi cùng thị trường 20 phiên qua (tỷ lệ giá mã / VN-Index lệch trong 2%). Đây là bối cảnh, không phải khuyến nghị.")]
    public void the_situation_sentence_combines_market_state_and_relative_strength_by_fixed_rules(string state, double stockMove, string expected)
    {
        var stock = FromReturns("FPT", 100_000m, Enumerable.Range(0, 20).Select(i => i == 19 ? (decimal)stockMove : 0m).ToList());
        var index = FromReturns("VNINDEX", 1500m, Enumerable.Repeat(0m, 20).ToList());

        var res = Run(stock, index, state: state);

        res.Situation.Should().Be(expected);
        res.Disclaimer.Should().Be("Đây là bối cảnh, không phải khuyến nghị.");
    }

    [Fact]
    public void no_situation_without_a_relative_strength_reading()
    {
        var r = Wave(10);
        var res = Run(FromReturns("FPT", 100_000m, r), FromReturns("VNINDEX", 1500m, Wave(80)));

        res.Available.Should().BeTrue();
        res.Situation.Should().BeNull();
    }

    [Fact]
    public void no_text_anywhere_says_buy_sell_or_wait()
    {
        var banned = new Regex(@"(?<![\p{L}])(mua|bán|chờ|đợi|nên)(?![\p{L}])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        var texts = new List<string>();
        foreach (var state in new[] { MarketContext.StateFavourable, MarketContext.StateAdverse, MarketContext.StateSideways })
        foreach (var move in new[] { 0.10m, -0.10m, 0m })
        {
            var stock = FromReturns("FPT", 100_000m, Enumerable.Range(0, 80).Select(i => i == 79 ? move : Wave(80)[i]).ToList());
            var res = Run(stock, FromReturns("VNINDEX", 1500m, Wave(80)), 1.2m, state);
            texts.AddRange(AllStrings(res));
        }
        var short1 = Run(FromReturns("FPT", 100_000m, Wave(10)), FromReturns("VNINDEX", 1500m, Wave(80)));
        texts.AddRange(AllStrings(short1));
        texts.AddRange(AllStrings(SymbolVsMarketCalculator.Compute("FPT", new List<StockPriceData>(), new MarketSnapshot(MarketContext.Unavailable("no-data"), Array.Empty<StockPriceData>()), null)));

        texts.Should().NotBeEmpty();
        texts.Where(t => banned.IsMatch(t)).Should().BeEmpty();
    }

    private static IEnumerable<string> AllStrings(object o)
    {
        foreach (var p in o.GetType().GetProperties())
        {
            var v = p.GetValue(o);
            if (v is string s) yield return s;
            else if (v is IEnumerable<string> list) foreach (var x in list) yield return x;
            else if (v != null && p.PropertyType.Namespace == typeof(SymbolVsMarket).Namespace)
                foreach (var x in AllStrings(v)) yield return x;
        }
    }

    [Fact]
    public void the_market_block_carries_state_label_and_the_as_of_banner_for_the_card()
    {
        var r = Wave(80);
        var res = Run(FromReturns("FPT", 100_000m, r), FromReturns("VNINDEX", 1500m, r), state: MarketContext.StateAdverse);

        res.Market.State.Should().Be("nghich");
        res.Market.StateLabel.Should().Be("Thị trường nghịch");
        res.Market.Banner.Should().Contain("số liệu tới phiên");
        res.Market.AsOf.Should().Be(Last);
        res.Symbol.Should().Be("FPT");
    }
}
