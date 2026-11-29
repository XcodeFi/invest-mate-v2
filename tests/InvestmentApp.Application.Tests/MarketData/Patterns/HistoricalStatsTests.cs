using FluentAssertions;
using InvestmentApp.Application.MarketData.Patterns;
using Xunit;

namespace InvestmentApp.Application.Tests.MarketData.Patterns;

public class HistoricalStatsTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 0, 0, 0, TimeSpan.Zero);

    private static BacktestKindRaw Raw(string key = "donchian-20", int n = 100, int clusters = 40, int success = 20, int stop = 30, int timeout = 50, int? failed = 10) =>
        new(key, "Tiêu đề", n, clusters, success, stop, timeout, 1, 2, failed, new ExcursionRaw(1.1, 4.4), new ExcursionRaw(2.2, 8.8));

    private static HistoricalStats Build(params BacktestKindRaw[] kinds) =>
        HistoricalStatsBuilder.Build(new BacktestSnapshot(new DateTime(2026, 11, 28), new DateTime(2023, 11, 29), new DateTime(2026, 11, 27), "VN30 hiện tại", kinds), Now);

    private static HistoricalKindStats Kind(string key) => HistoricalStatsBuilder.Current(Now).Kinds.Single(k => k.Key == key);

    // ---------------- số liệu của lần chạy thật (ghim từng con số của báo cáo)

    [Fact]
    public void the_snapshot_pins_the_live_back_test_counts()
    {
        var s = HistoricalStatsBuilder.Current(Now);

        s.Kinds.Select(k => (k.Key, k.Episodes, k.Clusters)).Should().Equal(
            ("cup-with-handle", 9, 8), ("donchian-20", 415, 65), ("donchian-55", 232, 59), ("bear-trap", 271, 57));
        s.RunDate.Should().Be(new DateTime(2026, 11, 28));
        (s.WindowStart, s.WindowEnd).Should().Be((new DateTime(2023, 11, 29), new DateTime(2026, 11, 27)));
        s.Universe.Should().Contain("VN30");
        foreach (var (key, success, stop, timeout) in new[] { ("donchian-20", 73, 87, 255), ("donchian-55", 45, 44, 143), ("bear-trap", 102, 112, 57) })
            Kind(key).Outcomes.Select(o => o.Count).Should().Equal(success, stop, timeout);
        Kind("donchian-20").FailedBreakout!.Count.Should().Be(218);
        Kind("donchian-55").FailedBreakout!.Count.Should().Be(108);
        (Kind("donchian-20").Skipped, Kind("donchian-20").Censored).Should().Be((1, 5));
        (Kind("donchian-55").Skipped, Kind("donchian-55").Censored).Should().Be((0, 2));
        (Kind("bear-trap").Skipped, Kind("bear-trap").Censored).Should().Be((10, 0));
    }

    [Fact]
    public void the_snapshot_pins_the_live_adverse_excursion()
    {
        var d20 = Kind("donchian-20").AdverseExcursion!;
        (d20.TwoSessions.P50, d20.TwoSessions.P90, d20.WholeTrade.P50, d20.WholeTrade.P90).Should().Be((1.8, 4.6, 4.8, 11.3));
        var d55 = Kind("donchian-55").AdverseExcursion!;
        (d55.TwoSessions.P50, d55.TwoSessions.P90, d55.WholeTrade.P50, d55.WholeTrade.P90).Should().Be((1.8, 4.9, 5.3, 12.4));
        var bt = Kind("bear-trap").AdverseExcursion!;
        (bt.TwoSessions.P50, bt.TwoSessions.P90, bt.WholeTrade.P50, bt.WholeTrade.P90).Should().Be((1.3, 3.9, 2.8, 8.0));
    }

    [Fact]
    public void the_live_rates_use_the_cluster_count_for_the_wilson_interval_not_the_raw_count()
    {
        // p = k / n thô; khoảng Wilson tính với n_eff = số cụm (65): đã đối chiếu với công thức độc lập
        var o = Kind("donchian-20").Outcomes;

        o.Select(x => (x.Pct, x.Low95, x.High95)).Should().Equal(
            ((decimal?)17.6m, (decimal?)10.2m, (decimal?)28.6m),
            (21.0m, 12.8m, 32.3m),
            (61.4m, 49.3m, 72.3m));
        var fb = Kind("donchian-20").FailedBreakout!;
        (fb.Pct, fb.Low95, fb.High95).Should().Be((52.5m, 40.6m, 64.2m));
        var bt = Kind("bear-trap").Outcomes;
        (bt[0].Pct, bt[0].Low95, bt[0].High95).Should().Be((37.6m, 26.2m, 50.6m));
    }

    // ---------------- khi nào được hiện %

    [Theory]
    [InlineData(30, 30, true)]
    [InlineData(29, 30, false)]
    [InlineData(30, 29, false)]
    [InlineData(415, 29, false)]
    [InlineData(29, 65, false)]
    public void rates_show_only_when_both_episodes_and_clusters_reach_thirty(int n, int clusters, bool shown)
    {
        var k = Build(Raw(n: n, clusters: clusters, success: 5, stop: 5, timeout: n - 10)).Kinds.Single();

        k.RatesShown.Should().Be(shown);
        (k.Outcomes.Count > 0).Should().Be(shown);
        (k.AdverseExcursion != null).Should().Be(shown);
    }

    [Fact]
    public void a_kind_below_the_threshold_shows_the_count_in_words_and_never_a_success_ratio()
    {
        var cup = Kind("cup-with-handle");

        cup.RatesShown.Should().BeFalse();
        cup.CountsText.Should().Be("9 lần trong 3 năm — chưa đủ mẫu để tính tỉ lệ");
        cup.Outcomes.Should().BeEmpty("2/9 thành công là con số trông như bằng chứng mà không phải");
        cup.FailedBreakout.Should().BeNull();
        cup.AdverseExcursion.Should().BeNull();
        cup.NoClearEdge.Should().BeFalse();
    }

    [Fact]
    public void a_kind_that_shows_rates_has_no_counts_sentence()
    {
        Kind("donchian-20").CountsText.Should().BeNull();
    }

    [Fact]
    public void the_window_in_years_is_rounded_from_the_window_not_hard_coded()
    {
        var k = HistoricalStatsBuilder.Build(new BacktestSnapshot(new DateTime(2026, 11, 28), new DateTime(2021, 11, 29), new DateTime(2026, 11, 27), "U",
            new[] { Raw(n: 9, clusters: 8) }), Now).Kinds.Single();

        k.CountsText.Should().Be("9 lần trong 5 năm — chưa đủ mẫu để tính tỉ lệ");
    }

    // ---------------- ba kết cục, bẫy phá vỡ, "không có lợi thế"

    [Fact]
    public void three_outcomes_are_always_listed_in_a_fixed_order_with_their_labels()
    {
        var o = Build(Raw()).Kinds.Single().Outcomes;

        o.Select(x => x.Key).Should().Equal("reached-2r", "stopped-first", "timeout");
        o.Select(x => x.Count).Should().Equal(20, 30, 50);
        o[0].LabelVi.Should().Be("đạt +2R trước khi chạm cắt lỗ");
        o[1].LabelVi.Should().Be("chạm cắt lỗ trước");
        o[2].LabelVi.Should().Be("hết hạn, không chạm cả hai");
    }

    [Fact]
    public void the_failed_breakout_field_is_hidden_for_the_bear_trap_and_worded_distinctly_from_hitting_the_stop()
    {
        Build(Raw("bear-trap", failed: null)).Kinds.Single().FailedBreakout.Should().BeNull();
        Build(Raw("bear-trap", failed: 0)).Kinds.Single().FailedBreakout.Should().BeNull("với bẫy giảm giá, trường này bằng 0 do cách dựng, không phải một phát hiện");

        var fb = Build(Raw("donchian-20", failed: 10)).Kinds.Single().FailedBreakout!;
        fb.LabelVi.Should().Contain("quay lại dưới đỉnh cũ trong 5 phiên").And.Contain("thành bẫy phá vỡ");
        fb.LabelVi.Should().NotContain("chạm cắt lỗ");
        fb.Pct.Should().Be(10m);
    }

    [Fact]
    public void overlapping_success_and_stop_intervals_print_the_no_edge_line()
    {
        // 20/100 vs 30/100 với n_eff 40: hai khoảng chồng lên nhau
        var k = Build(Raw()).Kinds.Single();

        k.NoClearEdge.Should().BeTrue();
        k.NoClearEdgeText.Should().Be("Đạt +2R không nhiều hơn chạm cắt lỗ — không có lợi thế rõ ràng.");
    }

    [Fact]
    public void clearly_separated_intervals_do_not_print_the_no_edge_line()
    {
        // 70/100 vs 5/100 với n_eff 40: khoảng cách xa
        var k = Build(Raw(n: 100, clusters: 40, success: 70, stop: 5, timeout: 25)).Kinds.Single();

        k.NoClearEdge.Should().BeFalse();
        k.NoClearEdgeText.Should().BeNull();
    }

    [Fact]
    public void the_no_edge_line_is_about_overlap_only_so_a_clearly_higher_stop_rate_does_not_print_it()
    {
        var k = Build(Raw(n: 100, clusters: 40, success: 5, stop: 70, timeout: 25)).Kinds.Single();

        k.NoClearEdge.Should().BeFalse("khoảng không chồng nhau; câu 'không có lợi thế' chỉ in khi hai khoảng chồng nhau");
    }

    [Fact]
    public void the_interval_uses_the_clusters_so_fewer_clusters_widen_it()
    {
        var wide = Build(Raw(n: 100, clusters: 30, success: 50, stop: 25, timeout: 25)).Kinds.Single().Outcomes[0];
        var narrow = Build(Raw(n: 100, clusters: 100, success: 50, stop: 25, timeout: 25)).Kinds.Single().Outcomes[0];

        (wide.High95!.Value - wide.Low95!.Value).Should().BeGreaterThan(narrow.High95!.Value - narrow.Low95!.Value);
        wide.Pct.Should().Be(50m);
        narrow.Pct.Should().Be(50m);
    }

    // ---------------- cũ, giới hạn, lời cảnh báo

    [Theory]
    [InlineData(180, false)]
    [InlineData(181, true)]
    public void the_snapshot_is_stale_only_after_one_hundred_eighty_days(int daysOld, bool stale)
    {
        var run = new DateTime(2026, 11, 28);
        var s = HistoricalStatsBuilder.Build(new BacktestSnapshot(run, new DateTime(2023, 11, 29), new DateTime(2026, 11, 27), "U", new[] { Raw() }),
            new DateTimeOffset(run.AddDays(daysOld), TimeSpan.Zero));

        s.IsStale.Should().Be(stale);
        (s.StaleWarning != null).Should().Be(stale);
        if (stale) s.StaleWarning.Should().Contain("180 ngày").And.Contain("28/11/2026");
    }

    [Fact]
    public void the_label_the_method_and_the_caveats_never_call_it_a_probability()
    {
        var s = HistoricalStatsBuilder.Current(Now);

        s.Label.Should().Be("Tần suất lịch sử của mẫu này (không phải xác suất)");
        s.Caveats.Should().Contain(c => c.Contains("một chu kỳ thị trường"))
            .And.Contain(c => c.Contains("sống sót"))
            .And.Contain(c => c.Contains("dồn cụm"))
            .And.Contain(c => c.Contains("±7%"));
        s.Method.Should().Contain("giá mở cửa phiên sau").And.Contain("0,99").And.Contain("+2R").And.Contain("20 phiên");
    }

    [Fact]
    public void every_user_facing_text_is_vietnamese_with_diacritics()
    {
        var s = HistoricalStatsBuilder.Current(Now);
        var texts = s.Kinds.SelectMany(k => new[] { k.TitleVi, k.CountsText, k.NoClearEdgeText, k.AdverseExcursion?.LabelVi, k.FailedBreakout?.LabelVi }.Concat(k.Outcomes.Select(o => o.LabelVi)))
            .Concat(s.Caveats).Concat(new[] { s.Label, s.Method }).Where(t => t != null).ToList();

        texts.Should().OnlyContain(t => t!.Any(ch => ch > 0x7f), "mọi chữ hiển thị phải có dấu");
        Kind("donchian-20").AdverseExcursion!.LabelVi.Should().Be("ngoài lãi, thường giảm bao nhiêu");
    }

    [Theory]
    [InlineData(1, 5, 5, 9, true)]    // chạm đúng một đầu mút: vẫn chồng
    [InlineData(5, 9, 1, 5, true)]
    [InlineData(1, 4.9, 5, 9, false)]
    [InlineData(5.1, 9, 1, 5, false)]
    [InlineData(1, 9, 3, 4, true)]    // một khoảng nằm trọn trong khoảng kia
    public void interval_overlap_is_closed_at_both_ends(double la, double ha, double lb, double hb, bool expected)
    {
        HistoricalStatsBuilder.IntervalsOverlap((decimal)la, (decimal)ha, (decimal)lb, (decimal)hb).Should().Be(expected);
    }

    [Fact]
    public void a_snapshot_taken_late_on_day_180_is_not_yet_stale_because_only_whole_days_count()
    {
        var run = new DateTime(2026, 11, 28);
        var s = HistoricalStatsBuilder.Build(new BacktestSnapshot(run, new DateTime(2023, 11, 29), new DateTime(2026, 11, 27), "U", new[] { Raw() }),
            new DateTimeOffset(run.AddDays(180).AddHours(23), TimeSpan.Zero));

        s.IsStale.Should().BeFalse();
    }

    [Theory]
    [InlineData(913, 2)]    // 913 / 365,25 = 2,4997 → làm tròn xuống 2 (chia 365,2 sẽ ra 2,5003 → 3)
    [InlineData(914, 3)]    // 914 / 365,25 = 2,5024 → 3 (chia 366 sẽ ra 2,4973 → 2)
    [InlineData(1278, 3)]   // 1278 / 365,25 = 3,4989 → 3
    [InlineData(1279, 4)]   // 1279 / 365,25 = 3,5017 → 4
    public void the_window_years_use_a_365_25_day_year(int days, int years)
    {
        var k = HistoricalStatsBuilder.Build(new BacktestSnapshot(new DateTime(2026, 11, 28), new DateTime(2023, 1, 1), new DateTime(2023, 1, 1).AddDays(days), "U",
            new[] { Raw(n: 9, clusters: 8) }), Now).Kinds.Single();

        k.CountsText.Should().Be($"9 lần trong {years} năm — chưa đủ mẫu để tính tỉ lệ");
    }

    [Fact]
    public void a_non_bear_trap_kind_without_a_failed_breakout_count_hides_the_field_instead_of_failing()
    {
        Build(Raw("donchian-20", failed: null)).Kinds.Single().FailedBreakout.Should().BeNull();
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(10, 10)]
    [InlineData(0, 1)]
    public void the_wilson_interval_stays_inside_zero_and_one_at_the_extremes(int successes, int n)
    {
        var (low, high) = InvestmentApp.Domain.Services.ExpectancyCalculator.WilsonInterval(successes, n);

        low.Should().BeInRange(0m, 1m);
        high.Should().BeInRange(0m, 1m);
        if (successes == 0) low.Should().Be(0m);
        if (successes == n) high.Should().Be(1m);
    }

    [Fact]
    public void the_double_overload_matches_the_integer_overload_for_the_same_proportion()
    {
        InvestmentApp.Domain.Services.ExpectancyCalculator.WilsonInterval(0.25, 40.0).Should().Be(InvestmentApp.Domain.Services.ExpectancyCalculator.WilsonInterval(10, 40));
    }

    // ---------------- danh sách cho phép tuyệt đối (không điểm số, xác suất, phán quyết)

    [Fact]
    public void the_stats_types_expose_exactly_the_allow_listed_members()
    {
        Names<HistoricalStats>().Should().BeEquivalentTo("Label", "RunDate", "WindowStart", "WindowEnd", "Universe", "Method", "Caveats", "IsStale", "StaleWarning", "Kinds");
        Names<HistoricalKindStats>().Should().BeEquivalentTo("Key", "TitleVi", "Episodes", "Clusters", "Skipped", "Censored", "RatesShown", "CountsText", "Outcomes",
            "NoClearEdge", "NoClearEdgeText", "FailedBreakout", "AdverseExcursion");
        Names<OutcomeStat>().Should().BeEquivalentTo("Key", "LabelVi", "Count", "Pct", "Low95", "High95");
        Names<AdverseExcursionStat>().Should().BeEquivalentTo("LabelVi", "TwoSessions", "WholeTrade");
        Names<ExcursionPair>().Should().BeEquivalentTo("P50", "P90");
    }

    private static IEnumerable<string> Names<T>() => typeof(T).GetProperties().Select(p => p.Name);
}
