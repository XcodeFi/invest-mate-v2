using FluentAssertions;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Patterns;
using InvestmentApp.Application.MarketData.Scenarios;
using InvestmentApp.Infrastructure.Tests.Backtest;
using Xunit;

namespace InvestmentApp.Infrastructure.Tests.Backtest;

/// <summary>
/// Back-test v2 của kịch bản: đi từng ngày của từng mã, gọi CÙNG bộ dò (<see cref="ScenarioTimeline"/>) như sản phẩm, lấy MỘT quan sát cho mỗi (tình tiết, nhóm tuổi) vào ngày đầu tiên nhóm tuổi đó đạt tới.
/// Vào ở giá mở cửa phiên sau; cắt lỗ = mức làm kịch bản sai; R tính từ giá VÀO. Kịch bản tăng đo +2R / chạm mức sai / hết hạn; kịch bản giảm đo đổi giá sau 5/10/20 phiên.
/// </summary>
public class ScenarioBacktestCoreTests
{
    private static readonly DateTime Day0 = new(2025, 1, 1);

    private static StockPriceData Bar(int i, decimal o, decimal h, decimal l, decimal c) =>
        new() { Symbol = "TST", Date = Day0.AddDays(i), Open = o, High = h, Low = l, Close = c, Volume = 1000, IsAdjusted = true };

    private static List<StockPriceData> FromCloses(params decimal[] closes) =>
        closes.Select((c, i) => Bar(i, c, c * 1.004m, c * 0.996m, c)).ToList();

    private static IEnumerable<decimal> Flat(int n, decimal v = 100m) => Enumerable.Repeat(v, n);

    /// <summary>60 phiên phẳng 100, phiên 60 đóng cửa 103 (vượt đỉnh 55 phiên; mức = cắt lỗ = 100,4), rồi các nến chỉ định.</summary>
    private static List<StockPriceData> BreakoutThen(params (decimal o, decimal h, decimal l, decimal c)[] tail)
    {
        var bars = FromCloses(Flat(60).Append(103m).ToArray());
        for (var k = 0; k < tail.Length; k++) bars.Add(Bar(61 + k, tail[k].o, tail[k].h, tail[k].l, tail[k].c));
        return bars;
    }

    private static (decimal o, decimal h, decimal l, decimal c) Q(decimal o, decimal h, decimal l, decimal c) => (o, h, l, c);
    private static (decimal o, decimal h, decimal l, decimal c)[] Quiet(int n, decimal px = 104.5m) => Enumerable.Repeat(Q(px, px + 0.5m, px - 0.5m, px), n).ToArray();

    private static ScenarioObservation Obs(List<StockPriceData> bars, string key = "breakout-55", string bucket = "0") =>
        ScenarioBacktestCore.Observations("TST", bars).Single(o => o.Key == key && o.Bucket == bucket);

    // ---------------- quan sát: một cho mỗi (tình tiết, nhóm tuổi), ngày đầu tiên nhóm tuổi đó đạt tới

    [Fact]
    public void a_breakout_that_holds_gives_an_age_zero_and_an_age_one_observation_on_consecutive_days()
    {
        var bars = BreakoutThen(Q(104m, 104.5m, 103.5m, 104m), Q(104m, 104.5m, 103.5m, 104.2m));

        var obs = ScenarioBacktestCore.Observations("TST", bars).Where(o => o.Key == "breakout-55").ToList();

        obs.Select(o => (o.Bucket, o.Index)).Should().Equal(("0", 60), ("1-5", 61));
        obs.Should().OnlyContain(o => o.Stop == 100.4m && o.Level == 100.4m);
    }

    [Fact]
    public void a_breakout_that_fails_on_day_one_has_no_age_one_observation_so_the_older_group_is_conditioned_on_surviving()
    {
        var bars = BreakoutThen(Q(100m, 100.4m, 99.6m, 100m), Q(100m, 100.4m, 99.6m, 100m));   // phiên 61 đóng cửa 100 < 100,4

        var obs = ScenarioBacktestCore.Observations("TST", bars).Where(o => o.Key == "breakout-55").ToList();

        obs.Select(o => o.Bucket).Should().Equal("0");
    }

    [Fact]
    public void the_failed_breakout_state_gets_its_own_observations_from_the_return_day()
    {
        var bars = BreakoutThen(Q(104m, 104.5m, 103.5m, 104m), Q(100m, 100.4m, 99.6m, 100m), Q(100m, 100.4m, 99.6m, 100m));

        var obs = ScenarioBacktestCore.Observations("TST", bars).Where(o => o.Key == "failed-breakout").ToList();

        obs.Select(o => (o.Bucket, o.Index)).Should().Equal(("0", 62), ("1-5", 63));
    }

    [Fact]
    public void a_breakdown_observation_knows_whether_it_became_a_bear_trap()
    {
        var recovered = FromCloses(Flat(60).Concat(new[] { 97m, 98m, 100m }).Concat(Flat(30)).ToArray());
        var fell = FromCloses(Flat(60).Concat(new[] { 97m, 96m, 95m, 94m, 93m, 92m, 91m }).Concat(Flat(30, 91m)).ToArray());

        ScenarioBacktestCore.Observations("TST", recovered).Single(o => o.Key == "breakdown-20" && o.Bucket == "0").BecameBearTrap.Should().BeTrue();
        ScenarioBacktestCore.Observations("TST", fell).Single(o => o.Key == "breakdown-20" && o.Bucket == "0").BecameBearTrap.Should().BeFalse();
    }

    [Fact]
    public void the_stop_of_every_observation_is_the_invalidation_level_the_card_prints()
    {
        var bars = FromCloses(Flat(60).Concat(new[] { 97m, 98m, 100m }).Concat(Flat(10)).ToArray());
        var timeline = ScenarioTimeline.Build(bars);

        var o = ScenarioBacktestCore.Observations("TST", bars).Single(x => x.Key == "bear-trap" && x.Bucket == "0");

        o.Stop.Should().Be(timeline.EpisodesOf("bear-trap").Single().InvalidationLevel).And.Be(95.64588m);
        o.Level.Should().Be(99.6m);
    }

    // ---------------- kịch bản tăng: vào mở cửa phiên sau, cắt lỗ = mức sai, R từ giá vào

    [Fact]
    public void a_target_of_plus_two_r_from_the_entry_is_a_success()
    {
        // vào 104 (mở cửa phiên 61), cắt lỗ 100,4 → R = 3,6, mục tiêu = 111,2; phiên 62 cao 112, thấp 104 (không chạm cắt lỗ)
        var bars = BreakoutThen(Q(104m, 104.5m, 103.5m, 104m), Q(104m, 112m, 104m, 111m), Q(111m, 112m, 110m, 111m));

        var t = ScenarioBacktestCore.Bullish(Obs(bars), bars);

        (t.Outcome, t.Entry).Should().Be((TradeOutcome.Success, 104m));
    }

    [Fact]
    public void touching_the_invalidation_level_is_a_stop()
    {
        var bars = BreakoutThen(Q(104m, 104.5m, 103.5m, 104m), Q(104m, 105m, 100.4m, 102m), Q(102m, 103m, 101m, 102m));

        ScenarioBacktestCore.Bullish(Obs(bars), bars).Outcome.Should().Be(TradeOutcome.Trap);
    }

    [Fact]
    public void a_candle_touching_both_the_stop_and_the_target_counts_as_the_stop()
    {
        var bars = BreakoutThen(Q(104m, 104.5m, 103.5m, 104m), Q(104m, 112m, 100m, 105m), Q(105m, 106m, 104m, 105m));

        ScenarioBacktestCore.Bullish(Obs(bars), bars).Outcome.Should().Be(TradeOutcome.Trap);
    }

    [Fact]
    public void the_entry_candle_itself_can_hit_the_stop()
    {
        var bars = BreakoutThen(Q(104m, 104.5m, 100m, 101m), Q(101m, 102m, 100.5m, 101m));

        ScenarioBacktestCore.Bullish(Obs(bars), bars).Outcome.Should().Be(TradeOutcome.Trap);
    }

    [Fact]
    public void twenty_quiet_sessions_from_the_entry_is_a_timeout_and_nineteen_is_not_yet_observed()
    {
        var twenty = BreakoutThen(Quiet(20));
        var nineteen = BreakoutThen(Quiet(19));

        ScenarioBacktestCore.Bullish(Obs(twenty), twenty).Outcome.Should().Be(TradeOutcome.Timeout);
        ScenarioBacktestCore.Bullish(Obs(nineteen), nineteen).Outcome.Should().Be(TradeOutcome.NotObserved);
    }

    [Fact]
    public void a_signal_on_the_last_bar_has_no_entry_candle_yet_and_is_not_observed()
    {
        var bars = BreakoutThen();

        ScenarioBacktestCore.Bullish(Obs(bars), bars).Outcome.Should().Be(TradeOutcome.NotObserved);
    }

    [Fact]
    public void an_open_at_or_below_the_stop_is_skipped_because_the_risk_would_be_zero_or_negative()
    {
        var bars = BreakoutThen(Q(100.4m, 101m, 99m, 100m), Q(100m, 101m, 99m, 100m));

        ScenarioBacktestCore.Bullish(Obs(bars), bars).Outcome.Should().Be(TradeOutcome.Skipped);
    }

    [Fact]
    public void an_open_locked_at_the_limit_up_is_skipped()
    {
        // đóng cửa tín hiệu 103 → trần 110,2; mở cửa 110,2 không mua được
        var bars = BreakoutThen(Q(110.2m, 110.2m, 110.2m, 110.2m), Q(110m, 111m, 109m, 110m));

        ScenarioBacktestCore.Bullish(Obs(bars), bars).Outcome.Should().Be(TradeOutcome.Skipped);
    }

    [Fact]
    public void an_open_just_below_the_limit_up_is_filled()
    {
        var bars = BreakoutThen(Q(110.1m, 110.5m, 109m, 110m), Q(110m, 111m, 109m, 110m), Q(110m, 111m, 109m, 110m));

        ScenarioBacktestCore.Bullish(Obs(bars), bars).Outcome.Should().NotBe(TradeOutcome.Skipped);
    }

    [Fact]
    public void the_risk_is_measured_from_the_entry_not_from_the_old_level()
    {
        // vào 104: R = 3,6 → mục tiêu 111,2. Nếu tính R từ mức 100,4 − 100,4 = 0 thì mục tiêu sai. Cao 111,0 chưa tới mục tiêu: không thành công.
        var bars = BreakoutThen(Q(104m, 104.5m, 103.5m, 104m), Q(104m, 111m, 104m, 110m), Q(110m, 111m, 109m, 110m));

        ScenarioBacktestCore.Bullish(Obs(bars), bars).Outcome.Should().NotBe(TradeOutcome.Success);
    }

    [Fact]
    public void adverse_excursion_is_the_drop_of_the_lowest_low_from_the_entry_over_two_sessions_and_the_whole_trade()
    {
        // vào 104; thấp nhất 2 phiên đầu 102 (phiên 62); thấp nhất cả lệnh 101 (phiên 64) trước khi hết hạn
        var tail = new List<(decimal o, decimal h, decimal l, decimal c)> { Q(104m, 104.5m, 103.5m, 104m), Q(104m, 105m, 102m, 104m), Q(104m, 105m, 103m, 104m), Q(104m, 105m, 101m, 104m) };
        tail.AddRange(Quiet(17, 104m));
        var bars = BreakoutThen(tail.ToArray());

        var t = ScenarioBacktestCore.Bullish(Obs(bars), bars);

        t.Adverse2.Should().BeApproximately((104m - 102m) / 104m, 1e-9m);
        t.AdverseFull.Should().BeApproximately((104m - 101m) / 104m, 1e-9m);
    }

    // ---------------- kịch bản giảm: đổi giá sau 5/10/20 phiên từ giá mở cửa phiên vào

    private static List<StockPriceData> FailedBreakoutThenForward(int forwardBars, Action<List<StockPriceData>, int>? tweak = null)
    {
        // bẫy tăng: phiên 60 vượt (103), 61 giữ (104), 62 quay lại (100); phiên vào lệnh = 63 (mở 100)
        var bars = FromCloses(Flat(60).Concat(new[] { 103m, 104m, 100m }).ToArray());
        for (var k = 0; k < forwardBars; k++) bars.Add(Bar(63 + k, 100m, 100.4m, 99.6m, 100m));
        tweak?.Invoke(bars, 63);
        return bars;
    }

    [Fact]
    public void forward_changes_are_measured_from_the_entry_open_at_five_ten_and_twenty_sessions_after_it()
    {
        var bars = FailedBreakoutThenForward(22, (b, e) =>
        {
            b[e + 5] = Bar(e + 5, 95m, 95.4m, 94.6m, 95m);        // −5%
            b[e + 10] = Bar(e + 10, 105m, 105.4m, 104.6m, 105m);  // +5%
            b[e + 20] = Bar(e + 20, 90m, 90.4m, 89.6m, 90m);      // −10%
            b[e + 7] = Bar(e + 7, 100m, 100.4m, 88m, 100m);       // đáy thấp nhất 88 → giảm thêm tối đa 12%
        });

        var t = ScenarioBacktestCore.Bearish(Obs(bars, "failed-breakout"), bars);

        t.Observed.Should().BeTrue();
        (t.Chg5, t.Chg10, t.Chg20).Should().Be((-5.0, 5.0, -10.0));
        t.BelowEntry10.Should().BeFalse("đóng cửa phiên +10 là 105 > 100");
        t.MaxDrop.Should().BeApproximately(12.0, 1e-9);
    }

    [Fact]
    public void closing_below_the_entry_after_ten_sessions_is_flagged()
    {
        var bars = FailedBreakoutThenForward(22, (b, e) => b[e + 10] = Bar(e + 10, 99m, 99.4m, 98.6m, 99m));

        ScenarioBacktestCore.Bearish(Obs(bars, "failed-breakout"), bars).BelowEntry10.Should().BeTrue();
    }

    [Fact]
    public void closing_exactly_at_the_entry_after_ten_sessions_is_not_below_it()
    {
        var bars = FailedBreakoutThenForward(22, (b, e) => b[e + 10] = Bar(e + 10, 100m, 100.4m, 99.6m, 100m));

        ScenarioBacktestCore.Bearish(Obs(bars, "failed-breakout"), bars).BelowEntry10.Should().BeFalse();
    }

    [Fact]
    public void a_bearish_observation_without_twenty_forward_sessions_is_not_observed()
    {
        var enough = FailedBreakoutThenForward(21);
        var short20 = FailedBreakoutThenForward(20);

        ScenarioBacktestCore.Bearish(Obs(enough, "failed-breakout"), enough).Observed.Should().BeTrue();
        ScenarioBacktestCore.Bearish(Obs(short20, "failed-breakout"), short20).Observed.Should().BeFalse();
    }

    // ---------------- tổng hợp: đếm, cụm ngày, phân vị, thứ tự dòng

    private static ScenarioObservation O(string key, string bucket, int dayOffset, bool trap = false) =>
        new("TST", key, bucket, 100 + dayOffset, Day0.AddDays(dayOffset), 100.4m, 100.4m, trap);

    private static BullishTrade B(ScenarioObservation o, TradeOutcome outcome, decimal a2 = 0.01m, decimal af = 0.02m) => new(o, outcome, 100m, a2, af);

    [Fact]
    public void episodes_count_only_finished_trades_and_skipped_and_censored_are_reported_separately()
    {
        var trades = new[]
        {
            B(O("breakout-55", "0", 0), TradeOutcome.Success), B(O("breakout-55", "0", 10), TradeOutcome.Trap), B(O("breakout-55", "0", 20), TradeOutcome.Timeout),
            B(O("breakout-55", "0", 30), TradeOutcome.Timeout), B(O("breakout-55", "0", 40), TradeOutcome.Skipped), B(O("breakout-55", "0", 50), TradeOutcome.NotObserved)
        };

        var row = ScenarioBacktestCore.Summarise(trades, Array.Empty<BearishTrade>()).Single();

        (row.Key, row.Bucket, row.Episodes, row.Skipped, row.Censored).Should().Be(("breakout-55", "0", 4, 1, 1));
        (row.Bullish!.Success, row.Bullish.StopFirst, row.Bullish.Timeout).Should().Be((1, 1, 2));
        row.Bearish.Should().BeNull();
    }

    [Theory]
    [InlineData(5, 1)]
    [InlineData(6, 2)]
    public void two_observation_dates_merge_into_one_cluster_only_when_at_most_five_days_apart(int gap, int clusters)
    {
        var trades = new[] { B(O("breakout-55", "0", 0), TradeOutcome.Success), B(O("breakout-55", "0", gap), TradeOutcome.Trap) };

        ScenarioBacktestCore.Summarise(trades, Array.Empty<BearishTrade>()).Single().Clusters.Should().Be(clusters);
    }

    [Fact]
    public void bullish_adverse_excursion_percentiles_are_in_percent_with_one_decimal()
    {
        // 5 lệnh; p50 theo hạng gần nhất (ceil) = giá trị thứ 3, p90 = thứ 5
        var trades = new[] { 0.010m, 0.020m, 0.030m, 0.040m, 0.055m }.Select((a, i) => B(O("breakout-55", "0", i * 10), TradeOutcome.Timeout, a, a * 2)).ToArray();

        var b = ScenarioBacktestCore.Summarise(trades, Array.Empty<BearishTrade>()).Single().Bullish!;

        (b.TwoSessions.P50, b.TwoSessions.P90, b.WholeTrade.P50, b.WholeTrade.P90).Should().Be((3.0, 5.5, 6.0, 11.0));
    }

    private static BearishTrade Be(ScenarioObservation o, double c5, double c10, double c20, bool below, double maxDrop, bool observed = true) => new(o, observed, c5, c10, c20, below, maxDrop);

    [Fact]
    public void bearish_rows_carry_forward_percentiles_the_below_entry_count_and_the_max_drop()
    {
        var trades = new[] { 1, 2, 3, 4, 5 }.Select(i => Be(O("failed-breakout", "0", i * 10), -i, -2.0 * i, -3.0 * i, i <= 3, 2.0 * i)).ToArray();

        var row = ScenarioBacktestCore.Summarise(Array.Empty<BullishTrade>(), trades).Single();

        row.Episodes.Should().Be(5);
        row.Bearish!.Forward.Select(f => (f.Sessions, f.P10, f.P50, f.P90)).Should().Equal((5, -5.0, -3.0, -1.0), (10, -10.0, -6.0, -2.0), (20, -15.0, -9.0, -3.0));
        row.Bearish.ClosedBelowEntryAt10.Should().Be(3);
        (row.Bearish.MaxFurtherDrop.P50, row.Bearish.MaxFurtherDrop.P90).Should().Be((6.0, 10.0));
        row.Bearish.BecameBearTrap.Should().BeNull("chỉ thủng đáy mới có số lần thành bẫy giảm");
        row.Bullish.Should().BeNull();
    }

    [Fact]
    public void a_breakdown_row_counts_how_many_became_a_bear_trap()
    {
        var trades = new[]
        {
            Be(O("breakdown-20", "0", 0, trap: true), -1, -1, -1, true, 1), Be(O("breakdown-20", "0", 10, trap: false), -1, -1, -1, true, 1), Be(O("breakdown-20", "0", 20, trap: true), -1, -1, -1, true, 1)
        };

        ScenarioBacktestCore.Summarise(Array.Empty<BullishTrade>(), trades).Single().Bearish!.BecameBearTrap.Should().Be(2);
    }

    [Fact]
    public void unobserved_bearish_observations_are_censored_not_counted()
    {
        var trades = new[] { Be(O("failed-breakout", "0", 0), -1, -1, -1, true, 1), Be(O("failed-breakout", "0", 10), 0, 0, 0, false, 0, observed: false) };

        var row = ScenarioBacktestCore.Summarise(Array.Empty<BullishTrade>(), trades).Single();

        (row.Episodes, row.Censored).Should().Be((1, 1));
    }

    [Fact]
    public void rows_come_in_the_fixed_key_order_then_bucket_zero_before_one_to_five()
    {
        var trades = new[]
        {
            B(O("breakout-20", "1-5", 0), TradeOutcome.Success), B(O("bear-trap", "0", 10), TradeOutcome.Success), B(O("breakout-20", "0", 20), TradeOutcome.Success),
            B(O("breakout-55", "0", 30), TradeOutcome.Success)
        };
        var bearish = new[] { Be(O("breakdown-20", "0", 40), -1, -1, -1, true, 1), Be(O("failed-breakout", "1-5", 50), -1, -1, -1, true, 1) };

        var rows = ScenarioBacktestCore.Summarise(trades, bearish);

        rows.Select(r => (r.Key, r.Bucket)).Should().Equal(("bear-trap", "0"), ("failed-breakout", "1-5"), ("breakout-55", "0"), ("breakout-20", "0"), ("breakout-20", "1-5"), ("breakdown-20", "0"));
    }

    // ---------------- toàn bộ đường chạy trên một chuỗi và đoạn mã dán vào hằng số

    [Fact]
    public void running_a_whole_series_walks_every_day_with_the_production_detector_and_returns_rows()
    {
        var bars = BreakoutThen(Quiet(25));

        var rows = ScenarioBacktestCore.Run(new[] { ("TST", (IReadOnlyList<StockPriceData>)bars) });

        rows.Select(r => (r.Key, r.Bucket)).Should().Contain(("breakout-55", "0")).And.Contain(("breakout-55", "1-5"));
        rows.Single(r => r.Key == "breakout-55" && r.Bucket == "0").Episodes.Should().Be(1);
    }

    [Fact]
    public void the_snapshot_code_is_a_pasteable_constant_with_invariant_numbers_and_the_run_window()
    {
        var rows = new List<ScenarioRowRaw>
        {
            new("breakout-55", "0", 100, 40, 1, 2, new BullishRaw(20, 30, 50, new ExcursionRaw(1.8, 4.6), new ExcursionRaw(4.8, 11.3)), null),
            new("failed-breakout", "0", 90, 35, 0, 1, null, new BearishRaw(new[] { new ForwardRaw(5, -4.1, -0.6, 3.2) }, 40, new ExcursionRaw(3.3, 9.9), null)),
        };

        var code = ScenarioBacktestCore.ToSnapshotCode(rows, new DateTime(2026, 11, 29), new DateTime(2023, 11, 29), new DateTime(2026, 11, 27), "30 mã VN30 hiện tại");

        code.Should().Contain("new ScenarioSnapshot(new DateTime(2026, 11, 29), new DateTime(2023, 11, 29), new DateTime(2026, 11, 27), \"30 mã VN30 hiện tại\"");
        code.Should().Contain("new ScenarioRowRaw(\"breakout-55\", \"0\", 100, 40, 1, 2, new BullishRaw(20, 30, 50, new ExcursionRaw(1.8, 4.6), new ExcursionRaw(4.8, 11.3)), null)");
        code.Should().Contain("new ScenarioRowRaw(\"failed-breakout\", \"0\", 90, 35, 0, 1, null, new BearishRaw(new[] { new ForwardRaw(5, -4.1, -0.6, 3.2) }, 40, new ExcursionRaw(3.3, 9.9), null))");
    }

    [Fact]
    public void the_text_report_lists_every_row_with_its_counts_and_never_prints_a_success_ratio_below_the_gate()
    {
        var rows = new List<ScenarioRowRaw>
        {
            new("breakout-55", "0", 9, 8, 0, 0, new BullishRaw(2, 1, 6, new ExcursionRaw(1, 2), new ExcursionRaw(3, 4)), null)
        };

        var text = ScenarioBacktestCore.Format(rows, 30, new DateTime(2023, 11, 29), new DateTime(2026, 11, 27));

        text.Should().Contain("breakout-55").And.Contain("n=9").And.Contain("cụm=8").And.Contain("30 mã");
        text.Should().NotContain("%");
    }
}
