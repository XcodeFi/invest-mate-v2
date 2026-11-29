using FluentAssertions;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Screener;
using Xunit;

namespace InvestmentApp.Application.Tests.MarketData.Screener;

/// <summary>
/// Bối cảnh VN-Index: quy tắc cố định ở biên (bằng đúng ngưỡng, độ dốc 0, 54/55 phiên, nến cũ 4/5 ngày), hệ số 1000 của nguồn và khoảng hợp lý [200, 5000] điểm (đóng khi lệch),
/// số đo có ghim số, và chữ trên biểu ngữ.
/// </summary>
public class MarketContextEvaluatorTests
{
    // Chủ nhật 29/11/2026 12:00Z = 19:00 giờ VN; nến cuối thứ Sáu 27/11 cách 2 ngày.
    private static readonly DateTime Now = new(2026, 11, 29, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime LastDay = new(2026, 11, 27);

    /// <summary>Nến ngày liên tiếp kết thúc ở <paramref name="last"/>; giá là ĐIỂM chỉ số, nhân 1000 như nguồn trả.</summary>
    private static List<StockPriceData> Bars(IReadOnlyList<decimal> points, DateTime? last = null)
    {
        var end = (last ?? LastDay).Date;
        return points.Select((p, i) => new StockPriceData
        {
            Symbol = "VNINDEX", Date = end.AddDays(-(points.Count - 1 - i)), Open = p * 1000m, High = p * 1000m, Low = p * 1000m, Close = p * 1000m, Volume = 1, IsAdjusted = true
        }).ToList();
    }

    private static List<decimal> Flat(int n, decimal v) => Enumerable.Repeat(v, n).ToList();

    private static List<decimal> Rising(int n, decimal start = 1000m) => Enumerable.Range(0, n).Select(i => start + i).ToList();

    private static MarketContext Eval(IReadOnlyList<decimal> points, DateTime? last = null) => MarketContextEvaluator.Evaluate(Bars(points, last), Now);

    // ---------------- không dùng được (đóng, không đoán)

    [Fact]
    public void no_bars_means_no_data_and_never_a_state()
    {
        foreach (var c in new[] { MarketContextEvaluator.Evaluate(null, Now), MarketContextEvaluator.Evaluate(new List<StockPriceData>(), Now) })
        {
            c.Available.Should().BeFalse();
            c.State.Should().BeNull("không bao giờ mặc định là thuận");
            c.UnavailableReason.Should().Be("Chưa có dữ liệu VN-Index");
            c.UnavailableCode.Should().Be("no-data");
            c.Close.Should().BeNull();
        }
    }

    [Fact]
    public void fifty_five_sessions_are_enough_and_fifty_four_are_not()
    {
        Eval(Rising(55)).Available.Should().BeTrue();
        var short54 = Eval(Rising(54));
        short54.Available.Should().BeFalse();
        short54.UnavailableCode.Should().Be("short-history");
    }

    [Fact]
    public void a_last_bar_four_days_old_is_fine_and_five_days_old_is_stale()
    {
        Eval(Rising(60), new DateTime(2026, 11, 25)).Available.Should().BeTrue("29/11 trừ 25/11 là 4 ngày");
        var stale = Eval(Rising(60), new DateTime(2026, 11, 24));
        stale.Available.Should().BeFalse();
        stale.UnavailableCode.Should().Be("stale");
    }

    [Fact]
    public void the_age_counts_vietnam_calendar_days_not_utc_days()
    {
        // 20:00Z ngày 29 đã là 03:00 ngày 30 giờ VN: nến 25/11 cách 5 ngày.
        MarketContextEvaluator.Evaluate(Bars(Rising(60), new DateTime(2026, 11, 25)), new DateTime(2026, 11, 29, 20, 0, 0, DateTimeKind.Utc)).UnavailableCode.Should().Be("stale");
    }

    // ---------------- hệ số của nguồn và khoảng hợp lý

    [Fact]
    public void the_provider_scale_is_divided_out_through_a_named_constant()
    {
        MarketContextEvaluator.ProviderPriceScale.Should().Be(1000m);
        var bars = Bars(Flat(60, 1000m));
        bars[^1].Close = 1_653_900m;

        var c = MarketContextEvaluator.Evaluate(bars, Now);

        c.Available.Should().BeTrue();
        c.Close.Should().Be(1653.9m, "1.653.900 từ nguồn là 1.653,9 điểm");
    }

    [Theory]
    [InlineData(10_000)]          // 10 điểm: nguồn đã đổi hệ số (hoặc chia hai lần)
    [InlineData(10)]              // 0,01 điểm
    [InlineData(9_000_000)]       // 9000 điểm
    [InlineData(199_999)]         // ngay dưới 200
    [InlineData(5_000_001)]       // ngay trên 5000
    public void a_last_close_outside_the_plausible_range_fails_closed(long rawLastClose)
    {
        var bars = Bars(Flat(60, 1000m));
        bars[^1].Close = rawLastClose;

        var c = MarketContextEvaluator.Evaluate(bars, Now);

        c.Available.Should().BeFalse();
        c.UnavailableCode.Should().Be("scale-out-of-range");
        c.UnavailableReason.Should().Be("Chưa có dữ liệu VN-Index");
        c.State.Should().BeNull();
    }

    [Theory]
    [InlineData(200_000)]
    [InlineData(5_000_000)]
    public void the_range_edges_themselves_are_accepted(long rawLastClose)
    {
        var bars = Bars(Flat(60, 1000m));
        bars[^1].Close = rawLastClose;

        MarketContextEvaluator.Evaluate(bars, Now).Available.Should().BeTrue();
    }

    [Fact]
    public void bars_with_a_zero_close_are_ignored_and_duplicates_by_date_keep_the_last()
    {
        var bars = Bars(Rising(60));
        bars.Insert(0, new StockPriceData { Symbol = "VNINDEX", Date = bars[0].Date.AddDays(-1), Close = 0m });
        var dup = new StockPriceData { Symbol = "VNINDEX", Date = bars[^1].Date, Open = 1, High = 1, Low = 1, Close = 1_070_000m, IsAdjusted = true };
        bars.Add(dup);

        var c = MarketContextEvaluator.Evaluate(bars, Now);

        c.Sessions.Should().Be(60);
        c.Close.Should().Be(1070m);
    }

    [Fact]
    public void unsorted_input_is_ordered_by_date()
    {
        var bars = Bars(Rising(60));
        bars.Reverse();

        Eval(Rising(60)).Close.Should().Be(MarketContextEvaluator.Evaluate(bars, Now).Close);
    }

    // ---------------- ghim số

    [Fact]
    public void the_numbers_of_a_rising_series_are_pinned()
    {
        // đóng cửa 1000..1059 (60 phiên): MA20 = TB(1040..1059), MA50 = TB(1010..1059), MA20 của 5 phiên trước = TB(1035..1054)
        var c = Eval(Rising(60));

        c.Available.Should().BeTrue();
        c.Close.Should().Be(1059m);
        c.Sma20.Should().Be(1049.5m);
        c.Sma50.Should().Be(1034.5m);
        c.Sma20Prev5.Should().Be(1044.5m);
        c.VsSma50Pct.Should().Be(2.37m);          // 1059 / 1034,5 - 1
        c.Return20Pct.Should().Be(1.92m);         // 1059 / 1039 - 1
        c.DrawdownFrom50HighPct.Should().Be(0m);
        c.Sessions.Should().Be(60);
        c.AsOf.Should().Be(LastDay);
        c.State.Should().Be("thuan");
        c.StateLabel.Should().Be("Thị trường thuận");
    }

    [Fact]
    public void the_drawdown_is_taken_from_the_fifty_session_close_high()
    {
        var pts = Flat(60, 1000m);
        pts[40] = 1100m;     // đỉnh nằm trong 50 phiên gần nhất (chỉ số 10..59)
        pts[5] = 2000m;      // đỉnh cũ hơn 50 phiên: không tính
        var c = Eval(pts);

        c.DrawdownFrom50HighPct.Should().Be(-9.09m);   // 1000 / 1100 - 1
    }

    [Fact]
    public void the_fifty_session_window_includes_the_bar_exactly_fifty_back_and_excludes_the_one_before_it()
    {
        var pts = Flat(60, 1000m);
        pts[9] = 2000m;      // 51 phiên trước: ngoài cửa sổ
        pts[10] = 1100m;     // đúng 50 phiên (chỉ số n-50): vẫn trong cửa sổ
        var c = Eval(pts);

        c.DrawdownFrom50HighPct.Should().Be(-9.09m);
    }

    // ---------------- quy tắc ở biên

    private static List<decimal> Series(decimal level, int n, decimal tail20Start, decimal tail20End)
    {
        var s = Flat(n - 25, level);
        // 25 phiên cuối đi từ tail20Start tới tail20End để chủ động độ dốc MA20
        for (var i = 0; i < 25; i++) s.Add(tail20Start + (tail20End - tail20Start) * i / 24m);
        return s;
    }

    [Fact]
    public void above_the_band_with_a_rising_ma20_is_favourable()
    {
        var c = Eval(Rising(60, 1000m));
        c.State.Should().Be("thuan");
    }

    [Fact]
    public void below_the_band_with_a_falling_ma20_is_adverse_with_the_pinned_banner()
    {
        var c = Eval(Rising(60, 1000m).Select(x => 2059m - x).ToList());   // đảo chiều: giảm đều 1059 -> 1000... đóng cửa cuối = 1000

        c.State.Should().Be("nghich");
        c.StateLabel.Should().Be("Thị trường nghịch");
        c.Banner.Should().Be("VN-Index dưới MA50 hơn 1% và MA20 đang dốc xuống (số liệu tới phiên 27/11).");
        c.Rule.Should().StartWith("Nghịch = đóng cửa dưới MA50 hơn 1% và MA20 đang dốc xuống.").And.Contain("đóng cửa 1.000").And.Contain("MA50");
    }

    [Fact]
    public void inside_the_one_percent_band_it_is_sideways_even_if_ma20_slopes()
    {
        // tăng nhẹ: đóng cửa chỉ cao hơn MA50 khoảng 0,3%
        var pts = Rising(60, 10_000m).Select(x => 1000m + (x - 10_000m) * 0.1m).ToList();
        var c = Eval(pts);

        c.VsSma50Pct.Should().BeLessThan(1m);
        c.State.Should().Be("sideways");
        c.StateLabel.Should().Be("Đi ngang / chưa rõ");
    }

    /// <summary>60 phiên phẳng 1000, riêng phiên cuối = <paramref name="last"/> và một phiên cách 30 phiên bù để MA50 đúng 1000: 48 phiên 1000 + <paramref name="offset"/> + <paramref name="last"/> = 50 000.</summary>
    private static List<decimal> BandEdge(decimal last, decimal offset)
    {
        var pts = Flat(60, 1000m);
        pts[^1] = last;
        pts[^31] = offset;   // chỉ số 29: trong 50 phiên cuối (10..59) nhưng ngoài cả hai cửa sổ MA20 (34..53 và 40..59), nên chỉ làm MA50 về đúng 1000
        return pts;
    }

    [Fact]
    public void exactly_on_the_upper_band_edge_is_sideways_and_one_tick_above_is_favourable()
    {
        var onEdge = Eval(BandEdge(1010m, 990m));
        onEdge.Sma50.Should().Be(1000m);
        onEdge.Close.Should().Be(1010m);
        onEdge.Sma20.Should().BeGreaterThan(onEdge.Sma20Prev5!.Value, "MA20 đang dốc lên nên chỉ riêng biên quyết định");
        onEdge.State.Should().Be("sideways", "bất đẳng thức chặt: đóng cửa bằng đúng MA50 × 1,01 chưa phải trên biên");

        Eval(BandEdge(1010.1m, 989.9m)).State.Should().Be("thuan");
    }

    [Fact]
    public void exactly_on_the_lower_band_edge_is_sideways_and_one_tick_below_is_adverse()
    {
        var onEdge = Eval(BandEdge(990m, 1010m));
        onEdge.Sma50.Should().Be(1000m);
        onEdge.Close.Should().Be(990m);
        onEdge.Sma20.Should().BeLessThan(onEdge.Sma20Prev5!.Value, "MA20 đang dốc xuống nên chỉ riêng biên quyết định");
        onEdge.State.Should().Be("sideways");

        Eval(BandEdge(989.9m, 1010.1m)).State.Should().Be("nghich");
    }

    [Fact]
    public void a_flat_ma20_slope_is_never_favourable_or_adverse()
    {
        // MA20 hôm nay bằng MA20 của 5 phiên trước, dù đóng cửa lệch MA50 hơn 1%
        var pts = Flat(30, 1000m);
        pts.AddRange(Flat(30, 1100m));   // MA20 của hôm nay và 5 phiên trước đều 1100; MA50 thấp hơn
        var c = Eval(pts);

        c.Sma20.Should().Be(c.Sma20Prev5);
        c.VsSma50Pct.Should().BeGreaterThan(1m);
        c.State.Should().Be("sideways");
    }

    [Fact]
    public void a_flat_ma20_slope_below_the_band_is_sideways_not_adverse()
    {
        // tổng 5 phiên cuối bằng tổng 5 phiên cách đó 20 phiên -> MA20 hôm nay bằng MA20 của 5 phiên trước, dù đóng cửa thấp hơn MA50 hơn 1%
        var pts = Flat(60, 1000m);
        for (var i = 35; i <= 39; i++) pts[i] = 980m;
        pts[59] = 900m;
        var c = Eval(pts);

        c.Sma20.Should().Be(c.Sma20Prev5);
        c.VsSma50Pct.Should().BeLessThan(-1m);
        c.State.Should().Be("sideways");
    }

    [Fact]
    public void above_the_band_but_a_falling_ma20_is_sideways()
    {
        // nền 800, bình nguyên 1300, rồi 5 phiên cuối 1200: đóng cửa vẫn trên MA50 (1140) hơn 1% nhưng MA20 (1275) thấp hơn MA20 của 5 phiên trước (1300)
        var pts = Flat(25, 800m);
        pts.AddRange(Flat(30, 1300m));
        pts.AddRange(Flat(5, 1200m));
        var c = Eval(pts);

        c.VsSma50Pct.Should().BeGreaterThan(1m);
        c.Sma20.Should().BeLessThan(c.Sma20Prev5!.Value);
        c.State.Should().Be("sideways");
    }

    [Fact]
    public void below_the_band_but_a_rising_ma20_is_sideways()
    {
        var pts = Flat(25, 1300m);
        pts.AddRange(Flat(30, 800m));
        pts.AddRange(Flat(5, 900m));
        var c = Eval(pts);

        c.VsSma50Pct.Should().BeLessThan(-1m);
        c.Sma20.Should().BeGreaterThan(c.Sma20Prev5!.Value);
        c.State.Should().Be("sideways");
    }

    [Fact]
    public void the_sideways_banner_shows_the_numbers_and_the_session_date()
    {
        var c = Eval(Flat(60, 1000m));

        c.State.Should().Be("sideways");
        c.Banner.Should().StartWith("VN-Index đi ngang / chưa rõ: đóng cửa 1.000").And.EndWith("(số liệu tới phiên 27/11).");
        c.Rule.Should().Contain("cần lệch MA50 hơn 1% và MA20 cùng chiều");
    }

    [Fact]
    public void the_banner_date_comes_from_the_last_bar_not_from_today()
    {
        var c = Eval(Rising(60), new DateTime(2026, 11, 26));

        c.AsOf.Should().Be(new DateTime(2026, 11, 26));
        c.Banner.Should().Contain("phiên 26/11");
    }

    [Fact]
    public void the_banner_never_gives_an_instruction_or_a_forecast()
    {
        foreach (var c in new[] { Eval(Rising(60)), Eval(Rising(60).Select(x => 2059m - x).ToList()), Eval(Flat(60, 1000m)) })
            (c.Banner + " " + c.Rule).Should().NotContainEquivalentOf("nên").And.NotContainEquivalentOf("sẽ ").And.NotContainEquivalentOf("mua").And.NotContainEquivalentOf("bán");
    }
}
