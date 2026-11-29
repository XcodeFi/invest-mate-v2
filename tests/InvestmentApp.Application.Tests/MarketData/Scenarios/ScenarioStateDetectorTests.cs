using FluentAssertions;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Patterns;
using InvestmentApp.Application.MarketData.Scenarios;
using Xunit;

namespace InvestmentApp.Application.Tests.MarketData.Scenarios;

/// <summary>
/// Bộ dò trạng thái kịch bản hiện tại. Mọi chuỗi dựng từ đóng cửa: mở = đóng, cao = đóng × 1,004, thấp = đóng × 0,996, ngày liên tiếp từ 01/01/2025.
/// Đỉnh 20 phiên của một chuỗi phẳng 100 là 100,4 và đáy là 99,6.
/// </summary>
public class ScenarioStateDetectorTests
{
    private static readonly DateTime Day0 = new(2025, 1, 1);

    private static List<StockPriceData> Bars(params IEnumerable<decimal>[] parts) =>
        parts.SelectMany(p => p).Select((c, i) => new StockPriceData
        {
            Symbol = "TST", Date = Day0.AddDays(i), Open = c, High = c * 1.004m, Low = c * 0.996m, Close = c, Volume = 1000, IsAdjusted = true
        }).ToList();

    private static IEnumerable<decimal> Flat(int n, decimal v = 100m) => Enumerable.Repeat(v, n);
    private static IEnumerable<decimal> C(params decimal[] v) => v;

    private static ScenarioDetection Detect(List<StockPriceData> bars, DateTimeOffset? asOf = null) => ScenarioStateDetector.Detect(bars, asOf);
    private static ScenarioState Only(ScenarioDetection d) => d.States.Should().ContainSingle().Subject;

    // ---------------- những trường hợp không có kịch bản, kèm lý do

    [Fact]
    public void fewer_than_fifty_six_bars_has_no_scenario_with_the_insufficient_history_reason()
    {
        var d = Detect(Bars(Flat(55)));

        d.States.Should().BeEmpty();
        d.Reason.Should().Be("insufficient-history");
        d.ReasonText.Should().Be("Chưa đủ lịch sử để xét kịch bản (cần ít nhất 56 phiên).");
    }

    [Fact]
    public void exactly_fifty_six_bars_is_enough_to_look()
    {
        Detect(Bars(Flat(56))).Reason.Should().Be("no-scenario");
    }

    [Fact]
    public void an_unadjusted_series_has_no_scenario_because_a_split_gap_would_fake_a_breakout()
    {
        var bars = Bars(Flat(60), C(103m));
        bars[10].IsAdjusted = false;

        var d = Detect(bars);

        d.States.Should().BeEmpty();
        d.Reason.Should().Be("unadjusted");
        d.ReasonText.Should().Be("Chuỗi giá chưa điều chỉnh theo sự kiện quyền nên không xét kịch bản.");
    }

    [Theory]
    [InlineData(3, false)]   // phiên cuối là thứ Bảy 01/03/2025; đúng 3 ngày giao dịch sau (thứ Tư 05/03) vẫn chưa cũ
    [InlineData(4, true)]
    public void a_last_bar_more_than_three_trading_days_old_is_stale(int weekdaysLater, bool stale)
    {
        var bars = Bars(Flat(60));   // phiên cuối: 01/01/2025 + 59 ngày = 01/03/2025 (thứ Bảy)
        var last = bars[^1].Date;
        var asOf = AddWeekdays(last, weekdaysLater);

        var d = Detect(bars, new DateTimeOffset(asOf, TimeSpan.Zero));

        (d.Reason == "stale").Should().Be(stale);
    }

    [Theory]
    [InlineData(3, false)]   // phiên cuối thứ Năm 27/02/2025; ba ngày giao dịch sau là thứ Ba 04/03, khoảng đó đi qua một thứ Bảy và một Chủ nhật
    [InlineData(4, true)]
    public void weekends_inside_the_gap_are_not_counted_as_trading_days(int weekdaysLater, bool stale)
    {
        var bars = Bars(Flat(58));   // 01/01/2025 là thứ Tư, phiên 57 là thứ Năm 27/02/2025
        bars[^1].Date.DayOfWeek.Should().Be(DayOfWeek.Thursday);

        var d = Detect(bars, new DateTimeOffset(AddWeekdays(bars[^1].Date, weekdaysLater), TimeSpan.Zero));

        (d.Reason == "stale").Should().Be(stale);
    }

    private static DateTime AddWeekdays(DateTime from, int n)
    {
        var d = from;
        while (n > 0) { d = d.AddDays(1); if (d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)) n--; }
        return d;
    }

    [Fact]
    public void without_a_clock_the_staleness_check_is_skipped()
    {
        Detect(Bars(Flat(60))).Reason.Should().Be("no-scenario");
    }

    [Fact]
    public void a_flat_series_has_no_scenario()
    {
        var d = Detect(Bars(Flat(70)));

        d.States.Should().BeEmpty();
        d.Reason.Should().Be("no-scenario");
        d.ReasonText.Should().Be("Hiện không ở kịch bản nào có thống kê.");
    }

    // ---------------- vượt đỉnh

    [Fact]
    public void a_breakout_above_both_the_twenty_and_fifty_five_session_highs_is_labelled_fifty_five_only()
    {
        var s = Only(Detect(Bars(Flat(60), C(103m))));

        s.Key.Should().Be("breakout-55");
        (s.AgeSessions, s.Bucket, s.SessionsLeftInWindow).Should().Be((0, "0", 5));
        (s.Level, s.InvalidationLevel).Should().Be((100.4m, 100.4m));
        s.SignalDate.Should().Be(Day0.AddDays(60));
        s.TitleVi.Should().Be("Vừa vượt đỉnh 55 phiên");
        s.Definition.Should().Be("Giá đóng cửa vượt đỉnh cao nhất của 55 phiên trước (nến phá vỡ đầu tiên) và chưa có phiên nào đóng cửa trở lại dưới đỉnh đó.");
        s.InvalidationRule.Should().Be("Kịch bản sai (thành bẫy tăng giá) nếu đóng cửa dưới 100,4; còn 5 phiên theo dõi.");
    }

    [Fact]
    public void a_breakout_above_only_the_twenty_session_high_is_labelled_twenty()
    {
        // đỉnh 108 ở phiên 25 nằm trong 55 phiên trước nhưng ngoài 20 phiên trước của phiên 62
        var s = Only(Detect(Bars(Flat(25), C(108m), Flat(36), C(103m))));

        s.Key.Should().Be("breakout-20");
        s.Level.Should().Be(100.4m);
        s.TitleVi.Should().Be("Vừa vượt đỉnh 20 phiên");
        s.Definition.Should().Be("Giá đóng cửa vượt đỉnh cao nhất của 20 phiên trước (nến phá vỡ đầu tiên) và chưa có phiên nào đóng cửa trở lại dưới đỉnh đó.");
    }

    [Fact]
    public void both_breakouts_are_listed_when_they_happen_on_different_days_most_recent_first()
    {
        // phiên 62 vượt đỉnh 20 phiên (103), phiên 64 vượt đỉnh 55 phiên (109 > 108,43 của phiên 25)
        var d = Detect(Bars(Flat(25), C(108m), Flat(36), C(103m, 103.5m, 109m)));

        d.States.Select(s => (s.Key, s.AgeSessions)).Should().Equal(("breakout-55", 0), ("breakout-20", 2));
    }

    [Theory]
    [InlineData(1, 1, "1-5", 4)]
    [InlineData(3, 3, "1-5", 2)]
    [InlineData(5, 5, "1-5", 0)]
    public void a_breakout_that_holds_above_the_pivot_ages_and_counts_down_the_window(int extraBars, int age, string bucket, int left)
    {
        var closes = new[] { 103.5m, 104m, 104.2m, 104.4m, 104.6m }.Take(extraBars);
        var s = Only(Detect(Bars(Flat(60), C(103m), closes)));

        (s.Key, s.AgeSessions, s.Bucket, s.SessionsLeftInWindow).Should().Be(("breakout-55", age, bucket, left));
        s.SignalDate.Should().Be(Day0.AddDays(60));
    }

    [Fact]
    public void a_breakout_older_than_five_sessions_is_no_longer_a_current_scenario()
    {
        var d = Detect(Bars(Flat(60), C(103m, 103.5m, 104m, 104.2m, 104.4m, 104.6m, 104.8m)));

        d.States.Should().BeEmpty();
        d.Reason.Should().Be("no-scenario");
    }

    [Fact]
    public void the_age_zero_note_says_five_sessions_remain_and_zero_remaining_drops_the_countdown_phrase()
    {
        var fresh = Only(Detect(Bars(Flat(60), C(103m))));
        var old = Only(Detect(Bars(Flat(60), C(103m, 103.5m, 104m, 104.2m, 104.4m, 104.6m))));

        fresh.InvalidationRule.Should().EndWith("còn 5 phiên theo dõi.");
        old.InvalidationRule.Should().Be("Kịch bản sai (thành bẫy tăng giá) nếu đóng cửa dưới 100,4; hết cửa sổ 5 phiên theo dõi.");
    }

    // ---------------- cooldown của lần vượt đỉnh

    [Fact]
    public void a_second_breakout_less_than_twenty_sessions_after_the_first_is_not_a_new_signal()
    {
        var d = Detect(Bars(Flat(60), C(103m), Flat(9), C(106m)));   // phiên 60 và phiên 70

        d.States.Should().BeEmpty();
    }

    [Fact]
    public void a_second_breakout_exactly_twenty_sessions_after_the_first_is_a_new_signal()
    {
        var s = Only(Detect(Bars(Flat(60), C(103m), Flat(19), C(106m))));   // phiên 60 và phiên 80

        (s.Key, s.AgeSessions).Should().Be(("breakout-55", 0));
        s.SignalDate.Should().Be(Day0.AddDays(80));
    }

    // ---------------- bẫy tăng giá (phá vỡ thất bại)

    [Fact]
    public void a_close_back_below_the_pivot_turns_the_breakout_into_a_failed_breakout_aged_from_the_return_day()
    {
        var s = Only(Detect(Bars(Flat(60), C(103m, 104m, 100m))));

        s.Key.Should().Be("failed-breakout");
        (s.AgeSessions, s.Bucket, s.SessionsLeftInWindow).Should().Be((0, "0", null));
        (s.Level, s.InvalidationLevel).Should().Be((100.4m, 100.4m));
        s.SignalDate.Should().Be(Day0.AddDays(62));
        s.TitleVi.Should().Be("Bẫy tăng giá (phá vỡ thất bại)");
        s.Definition.Should().Be("Giá đóng cửa vượt đỉnh 20 phiên rồi đóng cửa trở lại dưới đỉnh đó trong 5 phiên.");
        s.InvalidationRule.Should().Be("Kịch bản sai nếu đóng cửa lại trên 100,4.");
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(6, false)]
    public void a_failed_breakout_is_current_for_five_sessions_after_the_return_day(int sessionsAfter, bool current)
    {
        var d = Detect(Bars(Flat(60), C(103m, 104m, 100m), Flat(sessionsAfter)));

        (d.States.Count == 1).Should().Be(current);
        if (current) d.States[0].AgeSessions.Should().Be(5);
    }

    [Fact]
    public void a_failed_breakout_ends_when_the_price_closes_back_above_the_pivot()
    {
        var d = Detect(Bars(Flat(60), C(103m, 104m, 100m, 101m)));

        d.States.Should().NotContain(s => s.Key == "failed-breakout");
    }

    [Fact]
    public void a_return_more_than_five_sessions_after_the_breakout_is_not_a_failed_breakout()
    {
        // vượt đỉnh ở phiên 60, giữ trên pivot 100,4 suốt 5 phiên sau, đóng cửa lại dưới ở phiên 66: quá cửa sổ
        var d = Detect(Bars(Flat(60), C(103m, 103.5m, 104m, 104.2m, 104.4m, 104.6m, 100m)));

        d.States.Should().NotContain(s => s.Key == "failed-breakout");
    }

    // ---------------- thủng đáy và bẫy giảm giá

    [Fact]
    public void a_close_below_the_twenty_session_low_is_a_breakdown_until_it_recovers()
    {
        var s = Only(Detect(Bars(Flat(60), C(97m))));

        s.Key.Should().Be("breakdown-20");
        (s.AgeSessions, s.Bucket, s.SessionsLeftInWindow).Should().Be((0, "0", 5));
        (s.Level, s.InvalidationLevel).Should().Be((99.6m, 99.6m));
        s.TitleVi.Should().Be("Vừa thủng đáy 20 phiên");
        s.Definition.Should().Be("Giá đóng cửa thủng đáy thấp nhất của 20 phiên trước (nến thủng đầu tiên) và chưa đóng cửa lại trên đáy đó.");
        s.InvalidationRule.Should().Be("Kịch bản sai nếu đóng cửa lại trên 99,6 (khi đó thành bẫy giảm giá); còn 5 phiên theo dõi.");
    }

    [Fact]
    public void a_breakdown_that_stays_below_ages_in_the_one_to_five_bucket()
    {
        var s = Only(Detect(Bars(Flat(60), C(97m, 96m, 95m))));

        (s.Key, s.AgeSessions, s.Bucket, s.SessionsLeftInWindow).Should().Be(("breakdown-20", 2, "1-5", 3));
    }

    [Fact]
    public void a_breakdown_older_than_five_sessions_is_not_current()
    {
        var d = Detect(Bars(Flat(60), C(97m, 96m, 95m, 94m, 93m, 92m, 91m)));

        d.States.Should().NotContain(s => s.Key == "breakdown-20");
    }

    [Fact]
    public void a_close_back_above_the_support_within_five_sessions_turns_it_into_a_bear_trap_with_the_false_break_low_as_the_stop()
    {
        var s = Only(Detect(Bars(Flat(60), C(97m, 98m, 100m))));

        s.Key.Should().Be("bear-trap");
        (s.AgeSessions, s.Bucket, s.SessionsLeftInWindow).Should().Be((0, "0", null));
        s.Level.Should().Be(99.6m);
        s.InvalidationLevel.Should().Be(95.64588m, "đáy thấp nhất của đợt thủng giả 96,612 (97 × 0,996) × 0,99");
        s.SignalDate.Should().Be(Day0.AddDays(62));
        s.TitleVi.Should().Be("Bẫy giảm giá (thủng đáy rồi lấy lại)");
        s.Definition.Should().Be("Giá đóng cửa thủng đáy 20 phiên rồi đóng cửa lại trên đáy đó trong 5 phiên; tín hiệu là phiên lấy lại, biết ngay ở phiên đó.");
        s.InvalidationRule.Should().Be("Kịch bản sai nếu giá chạm 95,65.");
    }

    [Fact]
    public void a_bear_trap_ends_when_the_low_touches_its_stop()
    {
        var d = Detect(Bars(Flat(60), C(97m, 98m, 100m, 96m)));   // thấp của 96 là 95,616 ≤ 95,64588

        d.States.Should().BeEmpty();
    }

    [Fact]
    public void a_bear_trap_survives_a_low_just_above_its_stop()
    {
        var d = Detect(Bars(Flat(60), C(97m, 98m, 100m, 96.1m)));   // thấp 95,7156 > 95,64588

        d.States.Should().ContainSingle(s => s.Key == "bear-trap").Which.AgeSessions.Should().Be(1);
    }

    [Fact]
    public void a_recovery_after_the_fifth_session_is_not_a_bear_trap()
    {
        // thủng ở phiên 60, các phiên 61..65 vẫn dưới đáy, lấy lại ở phiên 66: quá cửa sổ 5 phiên
        var d = Detect(Bars(Flat(60), C(97m, 96m, 95m, 94m, 93m, 92m, 100m)));

        d.States.Should().NotContain(s => s.Key == "bear-trap");
    }

    // ---------------- nhiều kịch bản cùng lúc

    [Fact]
    public void a_failed_breakout_and_a_fresh_breakdown_are_both_listed_most_recent_first()
    {
        var d = Detect(Bars(Flat(60), C(103m, 100m, 100m, 97m)));   // trở lại ở phiên 61, thủng ở phiên 63

        d.States.Select(s => (s.Key, s.AgeSessions)).Should().Equal(("breakdown-20", 0), ("failed-breakout", 2));
    }

    [Fact]
    public void at_most_two_states_are_kept_and_the_most_recent_come_first()
    {
        ScenarioState S(string key, int age) => new() { Key = key, AgeSessions = age };

        var kept = ScenarioStateDetector.Order(new[] { S("breakout-20", 4), S("bear-trap", 3), S("breakdown-20", 0), S("failed-breakout", 3) });

        kept.Select(s => s.Key).Should().Equal("breakdown-20", "bear-trap");
        ScenarioStateDetector.MaxStates.Should().Be(2);
    }

    [Fact]
    public void states_with_equal_age_have_a_fixed_order()
    {
        ScenarioState S(string key, int age) => new() { Key = key, AgeSessions = age };

        var a = ScenarioStateDetector.Order(new[] { S("breakout-20", 1), S("bear-trap", 1) });
        var b = ScenarioStateDetector.Order(new[] { S("bear-trap", 1), S("breakout-20", 1) });

        a.Select(s => s.Key).Should().Equal(b.Select(s => s.Key));
    }

    // ---------------- không nhìn trước, thuần, không phụ thuộc thứ tự

    private static List<StockPriceData> RichSeries() =>
        Bars(Flat(60), C(103m, 104m, 100m), Flat(30), C(97m, 98m, 100m), Flat(25), C(106m, 107m, 108m), Flat(5), C(95m, 94m, 93m, 92m, 91m, 90m, 89m, 88m));

    [Fact]
    public void the_state_at_every_day_equals_the_state_computed_from_the_prefix_ending_that_day()
    {
        var bars = RichSeries();
        var timeline = ScenarioTimeline.Build(bars);
        var seenStates = 0;

        for (var t = ScenarioStateDetector.MinBars - 1; t < bars.Count; t++)
        {
            var fromPrefix = ScenarioStateDetector.Detect(bars.Take(t + 1).ToList()).States;
            var fromFull = ScenarioStateDetector.Order(timeline.ActiveAt(t));

            fromPrefix.Select(Sig).Should().Equal(fromFull.Select(Sig), $"ngày {t}");
            seenStates += fromPrefix.Count;
        }
        seenStates.Should().BeGreaterThan(10, "chuỗi mẫu phải thật sự có kịch bản để so");
    }

    private static string Sig(ScenarioState s) => $"{s.Key}|{s.AgeSessions}|{s.SignalDate:yyyy-MM-dd}|{s.Level}|{s.InvalidationLevel}";

    [Fact]
    public void input_order_does_not_matter_and_the_input_is_not_changed()
    {
        var bars = RichSeries();
        var shuffled = bars.OrderBy(b => b.Date.DayOfYear * 7 % 13).ThenBy(b => b.Date).Reverse().ToList();
        var copy = bars.Select(b => b.Close).ToList();

        var a = ScenarioStateDetector.Detect(bars).States.Select(Sig);
        var b = ScenarioStateDetector.Detect(shuffled).States.Select(Sig);

        a.Should().Equal(b);
        bars.Select(x => x.Close).Should().Equal(copy);
    }

    // ---------------- khớp mốc bẫy trên biểu đồ khi cửa sổ đã trọn

    [Fact]
    public void return_days_and_stops_match_the_chart_trap_markers_when_every_window_is_complete()
    {
        var bars = Bars(Flat(60), C(103m, 104m, 100m), Flat(30), C(97m, 98m, 100m), Flat(10));
        var timeline = ScenarioTimeline.Build(bars);
        var traps = TrapDetector.Detect(bars, new TrapOptions { MaxEvents = int.MaxValue });

        var fb = traps.Single(e => e.Type == "failed-breakout");
        var failed = timeline.EpisodesOf("failed-breakout").Single();
        (bars[failed.SignalIndex].Date, failed.Level).Should().Be((fb.ReturnDate, fb.LevelPrice));

        var bt = traps.Single(e => e.Type == "bear-trap");
        var bear = timeline.EpisodesOf("bear-trap").Single();
        (bars[bear.SignalIndex].Date, bear.Level, bear.InvalidationLevel).Should().Be((bt.ReturnDate, bt.LevelPrice, bt.StopPrice));
    }

    // ---------------- lịch sử của chính mã

    [Fact]
    public void the_timeline_lists_every_episode_of_a_kind_oldest_first_with_its_origin_day()
    {
        var timeline = ScenarioTimeline.Build(RichSeries());

        var bear = timeline.EpisodesOf("bear-trap");

        bear.Should().HaveCount(1);
        bear[0].OriginIndex.Should().Be(93);   // phiên thủng đáy
        bear[0].SignalIndex.Should().Be(95);   // phiên lấy lại
        timeline.EpisodesOf("breakout-55").Select(e => e.SignalIndex).Should().BeInAscendingOrder();
        timeline.EpisodesOf("không-có-loại-này").Should().BeEmpty();
    }

    [Fact]
    public void a_breakdown_knows_whether_it_became_a_bear_trap()
    {
        var timeline = ScenarioTimeline.Build(RichSeries());

        var breakdown = timeline.EpisodesOf("breakdown-20").First();

        timeline.BecameBearTrap(breakdown).Should().BeTrue();
        var fell = timeline.EpisodesOf("breakdown-20").Last();
        timeline.BecameBearTrap(fell).Should().BeFalse("phiên thủng cuối cùng chưa lấy lại hoặc không lấy lại trong 5 phiên");
    }

    // ---------------- danh sách thành viên tuyệt đối của mô hình trạng thái (không điểm số, xác suất, dự đoán, phán quyết)

    [Fact]
    public void the_state_type_exposes_exactly_the_allow_listed_members()
    {
        typeof(ScenarioState).GetProperties().Select(p => p.Name).Should().BeEquivalentTo(
            "Key", "TitleVi", "AgeSessions", "Bucket", "SignalDate", "Level", "InvalidationLevel", "InvalidationRule", "Definition", "SessionsLeftInWindow");
        typeof(ScenarioDetection).GetProperties().Select(p => p.Name).Should().BeEquivalentTo("States", "Reason", "ReasonText");
    }
}
