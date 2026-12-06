using FluentAssertions;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Patterns;
using InvestmentApp.Application.MarketData.Scenarios;
using Xunit;

namespace InvestmentApp.Application.Tests.MarketData.Scenarios;

/// <summary>Thẻ "Kịch bản hiện tại so với lịch sử": ghép trạng thái đang xảy ra với dòng số liệu lịch sử CÓ ĐIỀU KIỆN theo trạng thái và nhóm tuổi.</summary>
public class CurrentScenarioBuilderTests
{
    private static readonly DateTime Day0 = new(2025, 1, 1);
    private static readonly DateTimeOffset Now = new(2025, 3, 3, 0, 0, 0, TimeSpan.Zero);   // thứ Hai, ngay sau chuỗi mẫu (phiên cuối thứ Bảy 01/03)

    private static List<StockPriceData> Bars(params IEnumerable<decimal>[] parts) =>
        parts.SelectMany(p => p).Select((c, i) => new StockPriceData
        {
            Symbol = "TST", Date = Day0.AddDays(i), Open = c, High = c * 1.004m, Low = c * 0.996m, Close = c, Volume = 1000, IsAdjusted = true
        }).ToList();

    private static IEnumerable<decimal> Flat(int n, decimal v = 100m) => Enumerable.Repeat(v, n);
    private static IEnumerable<decimal> C(params decimal[] v) => v;

    private static BullishRaw Bullish(int success = 20, int stop = 30, int timeout = 50) =>
        new(success, stop, timeout, new ExcursionRaw(1.1, 4.4), new ExcursionRaw(2.2, 8.8));

    private static BearishRaw Bearish(int below = 40, int? trap = null) =>
        new(new[] { new ForwardRaw(5, -4.1, -0.6, 3.2), new ForwardRaw(10, -6.5, -1.2, 5.0), new ForwardRaw(20, -9.8, -2.4, 7.7) }, below, new ExcursionRaw(3.3, 9.9), trap);

    private static ScenarioRowRaw Row(string key, string bucket, int episodes = 100, int clusters = 40, BullishRaw? bu = null, BearishRaw? be = null, int skipped = 1, int censored = 2) =>
        new(key, bucket, episodes, clusters, skipped, censored, bu, be);

    private static ScenarioSnapshot Snap(params ScenarioRowRaw[] rows) =>
        new(new DateTime(2026, 11, 28), new DateTime(2023, 11, 29), new DateTime(2026, 11, 27), "30 mã VN30 hiện tại", rows);

    private static CurrentScenario Build(List<StockPriceData> bars, ScenarioSnapshot? snap, string symbol = "FPT", DateTimeOffset? now = null) =>
        CurrentScenarioBuilder.Build(symbol, bars, now ?? Now, snap);

    private static List<StockPriceData> FreshBreakout() => Bars(Flat(60), C(103m));                // breakout-55, tuổi 0
    private static List<StockPriceData> BreakoutAge2() => Bars(Flat(60), C(103m, 103.5m, 104m));   // breakout-55, tuổi 2

    // ---------------- "tính đến phiên"

    [Fact]
    public void the_as_of_date_is_the_date_of_the_last_bar_not_the_first()
    {
        var bars = FreshBreakout();

        var s = Build(bars, Snap(Row("breakout-55", "0", bu: Bullish())));

        s.AsOfDate.Should().Be(Day0.AddDays(60), "phiên cuối của chuỗi");
        s.AsOfDate.Should().NotBe(bars[0].Date);
    }

    [Fact]
    public void the_as_of_date_is_the_last_bar_even_when_the_input_arrives_newest_first()
    {
        var bars = FreshBreakout();
        bars.Reverse();

        Build(bars, null).AsOfDate.Should().Be(Day0.AddDays(60));
    }

    [Fact]
    public void an_empty_series_has_no_as_of_date()
    {
        Build(new List<StockPriceData>(), null).AsOfDate.Should().BeNull();
    }

    // ---------------- khung chung

    [Fact]
    public void the_card_has_its_title_caveats_and_disclaimer_and_never_the_words_probability_or_prediction()
    {
        var s = Build(FreshBreakout(), Snap(Row("breakout-55", "0", bu: Bullish())));

        s.Label.Should().Be("Kịch bản hiện tại so với lịch sử");
        s.Disclaimer.Should().Be("Đây là tần suất lịch sử của những lần trước, không phải xác suất hay dự đoán, và không phải tín hiệu mua hay bán.");
        s.Caveats.Should().Contain(c => c.Contains("một chu kỳ thị trường"))
            .And.Contain(c => c.Contains("sống sót"))
            .And.Contain(c => c.Contains("dồn cụm"))
            .And.Contain(c => c.Contains("±7%"))
            .And.Contain(c => c.Contains("nhóm tuổi"));
        var text = string.Join(" ", s.Caveats.Append(s.Label).Append(s.Disclaimer));
        text.Replace("không phải xác suất hay dự đoán", "").Should().NotMatchRegex("(?i)xác suất|dự đoán");
    }

    [Fact]
    public void no_scenario_carries_the_reason_and_no_states()
    {
        var s = Build(Bars(Flat(70)), Snap());

        s.States.Should().BeEmpty();
        (s.Reason, s.ReasonText).Should().Be(("no-scenario", "Hiện không ở kịch bản nào có thống kê."));
    }

    [Fact]
    public void an_unadjusted_series_explains_why_there_is_no_scenario()
    {
        var bars = FreshBreakout();
        bars[3].IsAdjusted = false;

        var s = Build(bars, Snap());

        s.States.Should().BeEmpty();
        s.Reason.Should().Be("unadjusted");
    }

    [Fact]
    public void a_stale_last_bar_explains_why_there_is_no_scenario()
    {
        var s = Build(FreshBreakout(), Snap(), now: Now.AddDays(10));

        s.Reason.Should().Be("stale");
    }

    [Theory]
    [InlineData("FPT", true)]
    [InlineData("fpt", true)]
    [InlineData("XYZ", false)]
    public void the_card_says_whether_the_symbol_is_in_vn30_and_notes_it_when_it_is_not(string symbol, bool vn30)
    {
        var s = Build(FreshBreakout(), Snap(Row("breakout-55", "0", bu: Bullish())), symbol);

        s.IsVn30.Should().Be(vn30);
        s.Vn30Note.Should().Be(vn30 ? null : "Số liệu từ rổ VN30; mã này không thuộc VN30.");
    }

    // ---------------- ghép đúng dòng số liệu theo trạng thái và nhóm tuổi

    [Fact]
    public void a_fresh_breakout_uses_the_age_zero_row_and_an_older_one_uses_the_one_to_five_row()
    {
        var snap = Snap(Row("breakout-55", "0", episodes: 100, bu: Bullish(10, 20, 70)), Row("breakout-55", "1-5", episodes: 120, bu: Bullish(30, 40, 50)));

        var fresh = Build(FreshBreakout(), snap).States.Single();
        var older = Build(BreakoutAge2(), snap).States.Single();

        (fresh.HistoricalMatch!.Bucket, fresh.HistoricalMatch.Episodes).Should().Be(("0", 100));
        (older.HistoricalMatch!.Bucket, older.HistoricalMatch.Episodes).Should().Be(("1-5", 120));
        fresh.HistoricalMatch.Outcomes.Select(o => o.Count).Should().Equal(10, 20, 70);
        older.HistoricalMatch.Outcomes.Select(o => o.Count).Should().Equal(30, 40, 50);
    }

    [Fact]
    public void a_state_with_no_row_in_the_snapshot_has_no_match_and_says_so()
    {
        var s = Build(FreshBreakout(), Snap(Row("breakout-20", "0", bu: Bullish())));

        var st = s.States.Single();
        st.HistoricalMatch.Should().BeNull();
        st.HistoricalMatchNote.Should().Be("Chưa có số liệu lịch sử cho kịch bản này.");
    }

    [Fact]
    public void without_any_snapshot_the_state_is_shown_with_the_note_and_no_numbers()
    {
        var st = Build(FreshBreakout(), null).States.Single();

        (st.Key, st.HistoricalMatch).Should().Be(("breakout-55", null));
        st.HistoricalMatchNote.Should().Be("Chưa có số liệu lịch sử cho kịch bản này.");
    }

    // ---------------- dòng số liệu của kịch bản tăng (+2R / chạm mức sai / hết hạn)

    [Fact]
    public void a_bullish_row_shows_three_outcomes_with_wilson_by_cluster_exactly_like_the_static_stats_card()
    {
        var snap = Snap(Row("breakout-55", "0", episodes: 415, clusters: 65, bu: Bullish(73, 87, 255)));

        var m = Build(FreshBreakout(), snap).States.Single().HistoricalMatch!;

        m.RatesShown.Should().BeTrue();
        m.Outcomes.Select(o => (o.Key, o.Count, o.Pct, o.Low95, o.High95)).Should().Equal(
            ("reached-2r", 73, (decimal?)17.6m, (decimal?)10.2m, (decimal?)28.6m),
            ("stopped-first", 87, 21.0m, 12.8m, 32.3m),
            ("timeout", 255, 61.4m, 49.3m, 72.3m));
        m.Outcomes[0].LabelVi.Should().Be("đạt +2R (tính từ giá vào) trước khi chạm mức làm kịch bản sai");
        m.Outcomes[1].LabelVi.Should().Be("chạm mức làm kịch bản sai trước");
        m.Outcomes[2].LabelVi.Should().Be("hết hạn 20 phiên, không chạm cả hai");
        m.NoClearEdge.Should().BeTrue();
        m.NoClearEdgeText.Should().Be("Đạt +2R không nhiều hơn chạm mức sai — không có lợi thế rõ ràng.");
    }

    [Fact]
    public void clearly_separated_intervals_do_not_print_the_no_edge_line()
    {
        var snap = Snap(Row("breakout-55", "0", episodes: 100, clusters: 40, bu: Bullish(70, 5, 25)));

        var m = Build(FreshBreakout(), snap).States.Single().HistoricalMatch!;

        m.NoClearEdge.Should().BeFalse();
        m.NoClearEdgeText.Should().BeNull();
    }

    [Fact]
    public void a_bullish_row_carries_adverse_excursion_p50_and_p90_and_the_run_window()
    {
        var m = Build(FreshBreakout(), Snap(Row("breakout-55", "0", bu: Bullish()))).States.Single().HistoricalMatch!;

        (m.AdverseExcursion!.TwoSessions.P50, m.AdverseExcursion.TwoSessions.P90, m.AdverseExcursion.WholeTrade.P50, m.AdverseExcursion.WholeTrade.P90).Should().Be((1.1, 4.4, 2.2, 8.8));
        m.AdverseExcursion.LabelVi.Should().Be("ngoài lãi, thường giảm bao nhiêu");
        (m.RunDate, m.WindowStart, m.WindowEnd, m.Universe).Should().Be((new DateTime(2026, 11, 28), new DateTime(2023, 11, 29), new DateTime(2026, 11, 27), "30 mã VN30 hiện tại"));
        m.Label.Should().Be("Tần suất lịch sử của những lần cùng trạng thái và cùng nhóm tuổi (không phải xác suất)");
    }

    [Theory]
    [InlineData(30, 30, true)]
    [InlineData(29, 30, false)]
    [InlineData(30, 29, false)]
    public void rates_show_only_when_both_episodes_and_clusters_reach_thirty(int episodes, int clusters, bool shown)
    {
        var m = Build(FreshBreakout(), Snap(Row("breakout-55", "0", episodes: episodes, clusters: clusters, bu: Bullish(5, 5, episodes - 10)))).States.Single().HistoricalMatch!;

        m.RatesShown.Should().Be(shown);
        (m.Outcomes.Count > 0).Should().Be(shown);
        (m.AdverseExcursion != null).Should().Be(shown);
    }

    [Fact]
    public void below_the_threshold_only_the_count_in_words_is_shown_and_never_a_success_ratio()
    {
        var m = Build(FreshBreakout(), Snap(Row("breakout-55", "0", episodes: 9, clusters: 8, bu: Bullish(2, 1, 6)))).States.Single().HistoricalMatch!;

        m.RatesShown.Should().BeFalse();
        m.CountsText.Should().Be("9 lần trong 3 năm — chưa đủ mẫu để tính tỉ lệ");
        m.Outcomes.Should().BeEmpty();
        m.ForwardChanges.Should().BeEmpty();
        (m.AdverseExcursion, m.ClosedBelowEntryAt10, m.MaxFurtherDrop, m.BecameBearTrap).Should().Be((null, null, null, null));
    }

    // ---------------- dòng số liệu của kịch bản giảm (đổi giá sau 5/10/20 phiên)

    private static List<StockPriceData> FreshFailedBreakout() => Bars(Flat(60), C(103m, 104m, 100m));    // bẫy tăng, tuổi 0
    private static List<StockPriceData> FreshBreakdown() => Bars(Flat(60), C(97m));                      // thủng đáy, tuổi 0

    [Fact]
    public void a_bearish_row_shows_forward_changes_at_five_ten_and_twenty_sessions_with_p10_p50_p90()
    {
        var m = Build(FreshFailedBreakout(), Snap(Row("failed-breakout", "0", be: Bearish()))).States.Single().HistoricalMatch!;

        m.ForwardChanges.Select(f => (f.Sessions, f.P10, f.P50, f.P90)).Should().Equal((5, -4.1, -0.6, 3.2), (10, -6.5, -1.2, 5.0), (20, -9.8, -2.4, 7.7));
        m.ForwardChanges.Select(f => f.LabelVi).Should().Equal("Sau 5 phiên", "Sau 10 phiên", "Sau 20 phiên");
        (m.MaxFurtherDrop!.P50, m.MaxFurtherDrop.P90).Should().Be((3.3, 9.9));
        m.Outcomes.Should().BeEmpty("kịch bản giảm không có kết cục +2R của lệnh mua");
        m.AdverseExcursion.Should().BeNull();
    }

    [Fact]
    public void the_share_closing_below_the_entry_after_ten_sessions_uses_wilson_by_cluster()
    {
        var m = Build(FreshFailedBreakout(), Snap(Row("failed-breakout", "0", episodes: 100, clusters: 40, be: Bearish(below: 55)))).States.Single().HistoricalMatch!;

        var c = m.ClosedBelowEntryAt10!;
        (c.Key, c.Count, c.Pct).Should().Be(("closed-below-entry-at-10", 55, 55.0m));
        c.LabelVi.Should().Be("đóng cửa dưới giá vào sau 10 phiên");
        (c.Low95!.Value < 55m && c.High95!.Value > 55m).Should().BeTrue();
    }

    [Fact]
    public void a_breakdown_row_also_shows_how_often_it_became_a_bear_trap_and_other_bearish_states_do_not()
    {
        var snap = Snap(Row("breakdown-20", "0", episodes: 100, clusters: 40, be: Bearish(trap: 30)), Row("failed-breakout", "0", be: Bearish(trap: null)));

        var bd = Build(FreshBreakdown(), snap).States.Single().HistoricalMatch!;
        var fb = Build(FreshFailedBreakout(), snap).States.Single().HistoricalMatch!;

        bd.BecameBearTrap!.Key.Should().Be("became-bear-trap");
        (bd.BecameBearTrap.Count, bd.BecameBearTrap.Pct).Should().Be((30, 30.0m));
        bd.BecameBearTrap.LabelVi.Should().Be("đóng cửa lại trên đáy trong 5 phiên (thành bẫy giảm giá)");
        fb.BecameBearTrap.Should().BeNull();
    }

    // ---------------- cũ

    [Theory]
    [InlineData(180, false)]
    [InlineData(181, true)]
    public void the_snapshot_is_stale_only_after_one_hundred_eighty_days(int daysOld, bool stale)
    {
        var run = new DateTime(2026, 11, 28);
        var now = new DateTimeOffset(run.AddDays(daysOld), TimeSpan.Zero);
        var bars = Bars(Flat(60), C(103m));
        // đưa mốc hiện tại tới ngày kiểm: chuỗi giá có phiên cuối đúng ngày hôm đó để không bị coi là cũ
        var shifted = bars.Select((b, i) => { b.Date = now.UtcDateTime.Date.AddDays(i - (bars.Count - 1)); return b; }).ToList();

        var m = Build(shifted, Snap(Row("breakout-55", "0", bu: Bullish())), now: now).States.Single().HistoricalMatch!;

        m.IsStale.Should().Be(stale);
        (m.StaleWarning != null).Should().Be(stale);
        if (stale) m.StaleWarning.Should().Be("Số liệu chạy ngày 28/11/2026, đã quá 180 ngày: cần chạy lại back-test.");
    }

    // ---------------- các lần trước của CHÍNH mã: chỉ đếm và liệt kê ngày

    [Fact]
    public void own_episodes_count_the_earlier_ones_of_the_same_state_most_recent_first_and_exclude_the_current_one()
    {
        // breakout-55 ở phiên 60 và phiên 121; hiện tại đang ở phiên 121 (tuổi 0)
        var bars = Bars(Flat(60), C(103m, 104m, 100m), Flat(30), C(97m, 98m, 100m), Flat(25), C(106m));

        var st = Build(bars, Snap(Row("breakout-55", "0", bu: Bullish()))).States.Single();

        st.OwnEpisodes.Count.Should().Be(1);
        st.OwnEpisodes.Dates.Should().Equal(Day0.AddDays(60));
        st.OwnEpisodes.Note.Should().Be("Số lần trong chuỗi giá đã lưu (khoảng 3 năm; dài hơn chỉ khi API xin months trên 36): quá ít để tính tỉ lệ nên chỉ đếm.");
    }

    [Fact]
    public void own_episodes_are_zero_when_this_is_the_first_time()
    {
        var st = Build(FreshBreakout(), Snap(Row("breakout-55", "0", bu: Bullish()))).States.Single();

        st.OwnEpisodes.Count.Should().Be(0);
        st.OwnEpisodes.Dates.Should().BeEmpty();
    }

    [Fact]
    public void own_episode_dates_are_capped_at_ten_most_recent()
    {
        // lần đầu (phiên 60) vượt cả đỉnh 55 phiên; 12 lần sau cách nhau 25 phiên chỉ vượt đỉnh 20 phiên (đỉnh 103,4 của lần đầu vẫn nằm trong 55 phiên)
        var parts = new List<IEnumerable<decimal>> { Flat(60) };
        for (var k = 0; k < 13; k++) { parts.Add(C(103m)); parts.Add(Flat(24)); }
        parts.Add(C(103m));
        var bars = Bars(parts.ToArray());

        var st = Build(bars, Snap(Row("breakout-20", "0", bu: Bullish()))).States.Single();

        st.Key.Should().Be("breakout-20");
        st.OwnEpisodes.Count.Should().Be(12);
        st.OwnEpisodes.Dates.Should().HaveCount(10);
        st.OwnEpisodes.Dates.Should().BeInDescendingOrder();
    }

    // ---------------- thuần, và danh sách thành viên tuyệt đối

    [Fact]
    public void building_the_card_never_changes_the_input_series()
    {
        var bars = FreshBreakout();
        var before = bars.Select(b => (b.Date, b.Close)).ToList();

        Build(bars, Snap(Row("breakout-55", "0", bu: Bullish())));

        bars.Select(b => (b.Date, b.Close)).Should().Equal(before);
    }

    [Fact]
    public void the_card_types_expose_exactly_the_allow_listed_members_with_no_score_probability_verdict_or_prediction_field()
    {
        Names<CurrentScenario>().Should().BeEquivalentTo("Label", "AsOfDate", "IsVn30", "Vn30Note", "Reason", "ReasonText", "States", "Caveats", "Disclaimer");
        Names<CurrentScenarioState>().Should().BeEquivalentTo("Key", "TitleVi", "Definition", "SignalDate", "AgeSessions", "Bucket", "Level", "InvalidationLevel",
            "InvalidationRule", "SessionsLeftInWindow", "HistoricalMatch", "HistoricalMatchNote", "OwnEpisodes");
        Names<ScenarioHistoricalMatch>().Should().BeEquivalentTo("Label", "Bucket", "Universe", "RunDate", "WindowStart", "WindowEnd", "IsStale", "StaleWarning", "Episodes",
            "Clusters", "RatesShown", "CountsText", "Outcomes", "NoClearEdge", "NoClearEdgeText", "AdverseExcursion", "ForwardChanges", "ClosedBelowEntryAt10", "MaxFurtherDrop", "BecameBearTrap");
        Names<ForwardChangeStat>().Should().BeEquivalentTo("Sessions", "LabelVi", "P10", "P50", "P90");
        Names<OwnEpisodes>().Should().BeEquivalentTo("Count", "Dates", "Note");

        var all = new[] { typeof(CurrentScenario), typeof(CurrentScenarioState), typeof(ScenarioHistoricalMatch), typeof(ForwardChangeStat), typeof(OwnEpisodes), typeof(ScenarioState) }
            .SelectMany(t => t.GetProperties().Select(p => p.Name));
        all.Should().NotContain(n => n.Contains("Score", StringComparison.OrdinalIgnoreCase) || n.Contains("Probab", StringComparison.OrdinalIgnoreCase)
            || n.Contains("Predict", StringComparison.OrdinalIgnoreCase) || n.Contains("Verdict", StringComparison.OrdinalIgnoreCase) || n.Contains("Forecast", StringComparison.OrdinalIgnoreCase)
            || n.Contains("Confidence", StringComparison.OrdinalIgnoreCase) || n.Contains("Recommend", StringComparison.OrdinalIgnoreCase));
    }

    private static IEnumerable<string> Names<T>() => typeof(T).GetProperties().Select(p => p.Name);
}
