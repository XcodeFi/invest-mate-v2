using FluentAssertions;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Infrastructure.Services;
using Moq;

namespace InvestmentApp.Infrastructure.Tests.Services;

/// <summary>Phân tích kỹ thuật kèm ứng viên mô hình Cốc tay cầm: chỉ khi chuỗi đã điều chỉnh, và chỉ là danh sách (0 hoặc 1 ứng viên).</summary>
public class TechnicalIndicatorServicePatternTests
{
    private readonly Mock<IMarketDataProvider> _market = new();
    private TechnicalIndicatorService Sut() => new(_market.Object);
    private TechnicalIndicatorService Sut(DateTimeOffset nowUtc) => new(_market.Object, new FixedClock(nowUtc));

    private sealed class FixedClock : TimeProvider
    {
        private readonly DateTimeOffset _now;
        public FixedClock(DateTimeOffset now) => _now = now;
        public override DateTimeOffset GetUtcNow() => _now;
    }

    private static List<StockPriceData> CupBars(bool adjusted)
    {
        var bars = new List<StockPriceData>();
        var price = 60m;
        var start = new DateTime(2025, 1, 1);
        foreach (var (sessions, end) in new[] { (70, 100m), (25, 72m), (40, 98m), (7, 90m), (3, 96m) })
        {
            for (var k = 1; k <= sessions; k++)
            {
                var close = price + (end - price) * k / sessions;
                bars.Add(new StockPriceData
                {
                    Symbol = "TST", Date = start.AddDays(bars.Count), Open = close, High = close * 1.004m, Low = close * 0.996m,
                    Close = close, Volume = 1_000_000, IsAdjusted = adjusted
                });
            }
            price = end;
        }
        return bars;
    }

    private void Prices(List<StockPriceData> bars) =>
        _market.Setup(m => m.GetHistoricalPricesAsync(It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>())).ReturnsAsync(bars);

    [Fact]
    public async Task an_adjusted_series_with_a_cup_returns_one_candidate()
    {
        Prices(CupBars(adjusted: true));

        var result = await Sut().AnalyzeAsync("TST");

        result.PatternCandidates.Should().ContainSingle();
        result.PatternCandidates[0].Type.Should().Be("cup-with-handle");
        result.PatternCandidates[0].State.Should().Be("near-pivot");
    }

    [Fact]
    public async Task an_unadjusted_fallback_series_gets_no_candidate_because_splits_would_fake_a_cup()
    {
        Prices(CupBars(adjusted: false));

        var result = await Sut().AnalyzeAsync("TST");

        result.PatternCandidates.Should().BeEmpty();
    }

    [Fact]
    public async Task a_series_with_no_cup_returns_an_empty_list_not_null()
    {
        Prices(Enumerable.Range(0, 80).Select(i => new StockPriceData
        {
            Symbol = "TST", Date = new DateTime(2025, 1, 1).AddDays(i), Open = 50, High = 51, Low = 49, Close = 50 + i * 0.1m, Volume = 1_000_000, IsAdjusted = true
        }).ToList());

        var result = await Sut().AnalyzeAsync("TST");

        result.PatternCandidates.Should().NotBeNull().And.BeEmpty();
    }

    [Fact]
    public async Task too_little_data_still_returns_an_empty_candidate_list()
    {
        Prices(CupBars(adjusted: true).Take(10).ToList());

        var result = await Sut().AnalyzeAsync("TST");

        result.PatternCandidates.Should().BeEmpty();
    }

    /// <summary>Chuỗi cốc (kết thúc ngày 2025-05-25) cộng một nến "hôm nay" 2026-11-28 đóng 130 (vọt xa trên pivot).</summary>
    private static List<StockPriceData> CupPlusTodayBar()
    {
        var bars = CupBars(adjusted: true);
        bars.Add(new StockPriceData { Symbol = "TST", Date = new DateTime(2026, 11, 28), Open = 130, High = 131, Low = 129, Close = 130, Volume = 5_000_000, IsAdjusted = true });
        return bars;
    }

    [Fact]
    public async Task todays_bar_is_dropped_before_the_vietnam_close_so_the_candidate_is_computed_on_closed_sessions_only()
    {
        Prices(CupPlusTodayBar());

        // 03:00 UTC = 10:00 giờ Việt Nam: nến hôm nay còn đang hình thành → bỏ → ứng viên tính trên chuỗi tới 96
        var result = await Sut(new DateTimeOffset(2026, 11, 28, 3, 0, 0, TimeSpan.Zero)).AnalyzeAsync("TST");

        result.PatternCandidates.Should().ContainSingle().Which.State.Should().Be("near-pivot");
    }

    [Fact]
    public async Task todays_bar_is_kept_after_the_vietnam_close_and_a_candidate_that_has_run_far_above_the_pivot_disappears()
    {
        Prices(CupPlusTodayBar());

        // 09:00 UTC = 16:00 giờ Việt Nam: phiên đã đóng → nến 130 được giữ → đã chạy xa trên pivot → không còn ứng viên
        var result = await Sut(new DateTimeOffset(2026, 11, 28, 9, 0, 0, TimeSpan.Zero)).AnalyzeAsync("TST");

        result.PatternCandidates.Should().BeEmpty();
    }

    private static List<StockPriceData> RangeThenFailedBreakout(bool adjusted)
    {
        var closes = Enumerable.Repeat(100m, 30).Concat(new[] { 103m, 102m, 100m, 100m, 100m, 100m, 100.2m }).ToList();
        return closes.Select((c, i) => new StockPriceData
        {
            Symbol = "TST", Date = new DateTime(2025, 1, 1).AddDays(i), Open = c, High = c * 1.004m, Low = c * 0.996m, Close = c, Volume = 1_000_000, IsAdjusted = adjusted
        }).ToList();
    }

    [Fact]
    public async Task an_adjusted_series_with_a_failed_breakout_returns_the_trap_event()
    {
        Prices(RangeThenFailedBreakout(adjusted: true));

        var result = await Sut().AnalyzeAsync("TST");

        result.TrapEvents.Should().ContainSingle().Which.Type.Should().Be("failed-breakout");
    }

    [Fact]
    public async Task the_service_hands_the_builder_the_real_snapshot_so_the_card_carries_the_matching_historical_row()
    {
        Prices(ScenarioBars(new DateTime(2026, 11, 27), true, FlatThen(103m)));

        var result = await Sut(new DateTimeOffset(2026, 11, 28, 2, 0, 0, TimeSpan.Zero)).AnalyzeAsync("FPT");

        var state = result.CurrentScenario!.States.Should().ContainSingle().Subject;
        state.HistoricalMatch.Should().NotBeNull("snapshot null thì thẻ luôn ghi 'Chưa có số liệu lịch sử'");
        state.HistoricalMatchNote.Should().BeNull();
        (state.HistoricalMatch!.Episodes, state.HistoricalMatch.Clusters).Should().Be((226, 60), "đúng dòng breakout-55 nhóm tuổi 0 của lần chạy 29/11/2026");
    }

    [Fact]
    public async Task an_unadjusted_series_gets_no_trap_events_because_a_split_gap_would_fake_a_breakout()
    {
        Prices(RangeThenFailedBreakout(adjusted: false));

        var result = await Sut().AnalyzeAsync("TST");

        result.TrapEvents.Should().BeEmpty();
    }

    [Fact]
    public async Task a_quiet_series_returns_an_empty_trap_list_not_null()
    {
        Prices(Enumerable.Range(0, 80).Select(i => new StockPriceData
        {
            Symbol = "TST", Date = new DateTime(2025, 1, 1).AddDays(i), Open = 100, High = 100.4m, Low = 99.6m, Close = 100, Volume = 1_000_000, IsAdjusted = true
        }).ToList());

        var result = await Sut().AnalyzeAsync("TST");

        result.TrapEvents.Should().NotBeNull().And.BeEmpty();
    }

    /// <summary>Phá vỡ thất bại có phiên xác nhận t+5 chính là nến "hôm nay" 2026-11-28 (nến cuối của chuỗi).</summary>
    private static List<StockPriceData> TrapConfirmedByTodaysBar()
    {
        var closes = Enumerable.Repeat(100m, 30).Concat(new[] { 103m, 100m, 100m, 100m, 100m, 100m }).ToList();   // t = 30, t+5 = 35 = nến cuối
        var today = new DateTime(2026, 11, 28);
        return closes.Select((c, i) => new StockPriceData
        {
            Symbol = "TST", Date = today.AddDays(i - (closes.Count - 1)), Open = c, High = c * 1.004m, Low = c * 0.996m, Close = c, Volume = 1_000_000, IsAdjusted = true
        }).ToList();
    }

    [Fact]
    public async Task a_trap_whose_confirmation_session_is_todays_unfinished_bar_is_not_reported_before_the_vietnam_close()
    {
        Prices(TrapConfirmedByTodaysBar());

        // 10:00 giờ Việt Nam: nến hôm nay còn đang hình thành → bỏ → cửa sổ t+5 chưa trọn → chưa có mốc
        var result = await Sut(new DateTimeOffset(2026, 11, 28, 3, 0, 0, TimeSpan.Zero)).AnalyzeAsync("TST");

        result.TrapEvents.Should().BeEmpty();
    }

    [Fact]
    public async Task the_same_trap_is_reported_after_the_vietnam_close_when_todays_bar_is_final()
    {
        Prices(TrapConfirmedByTodaysBar());

        var result = await Sut(new DateTimeOffset(2026, 11, 28, 9, 0, 0, TimeSpan.Zero)).AnalyzeAsync("TST");

        result.TrapEvents.Should().ContainSingle().Which.Type.Should().Be("failed-breakout");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task historical_stats_ride_along_on_every_analysis_adjusted_or_not(bool adjusted)
    {
        Prices(CupBars(adjusted));

        var result = await Sut(new DateTimeOffset(2026, 11, 29, 0, 0, 0, TimeSpan.Zero)).AnalyzeAsync("TST");

        result.HistoricalStats.Should().NotBeNull();
        result.HistoricalStats!.Kinds.Select(k => k.Key).Should().Equal("cup-with-handle", "donchian-20", "donchian-55", "bear-trap");
        result.HistoricalStats.IsStale.Should().BeFalse();
    }

    [Fact]
    public async Task historical_stats_are_also_present_when_there_is_too_little_data_for_an_analysis()
    {
        Prices(new List<StockPriceData>());

        var result = await Sut().AnalyzeAsync("TST");

        result.HistoricalStats.Should().NotBeNull("thống kê là của rổ VN30, không phụ thuộc chuỗi của mã đang xem");
    }

    [Fact]
    public async Task the_stats_are_flagged_stale_by_the_injected_clock_not_the_wall_clock()
    {
        Prices(CupBars(adjusted: true));

        var result = await Sut(new DateTimeOffset(2027, 6, 1, 0, 0, 0, TimeSpan.Zero)).AnalyzeAsync("TST");

        result.HistoricalStats!.IsStale.Should().BeTrue();
        result.HistoricalStats.StaleWarning.Should().Contain("28/11/2026");
    }

    // ---------------- kịch bản hiện tại

    private static List<StockPriceData> ScenarioBars(DateTime lastDate, bool adjusted, params decimal[] closes)
        => closes.Select((c, i) => new StockPriceData
        {
            Symbol = "TST", Date = lastDate.AddDays(i - (closes.Length - 1)), Open = c, High = c * 1.004m, Low = c * 0.996m, Close = c, Volume = 1_000_000, IsAdjusted = adjusted
        }).ToList();

    private static decimal[] FlatThen(params decimal[] tail) => Enumerable.Repeat(100m, 60).Concat(tail).ToArray();

    [Fact]
    public async Task an_adjusted_series_that_just_broke_out_returns_the_current_scenario_with_its_invalidation_level()
    {
        Prices(ScenarioBars(new DateTime(2026, 11, 27), true, FlatThen(103m)));

        var result = await Sut(new DateTimeOffset(2026, 11, 28, 2, 0, 0, TimeSpan.Zero)).AnalyzeAsync("FPT");

        var state = result.CurrentScenario!.States.Should().ContainSingle().Subject;
        (state.Key, state.AgeSessions, state.InvalidationLevel).Should().Be(("breakout-55", 0, 100.4m));
        result.CurrentScenario.IsVn30.Should().BeTrue();
    }

    [Fact]
    public async Task an_unadjusted_series_gets_a_scenario_card_that_explains_why_there_is_none()
    {
        Prices(ScenarioBars(new DateTime(2026, 11, 27), false, FlatThen(103m)));

        var result = await Sut(new DateTimeOffset(2026, 11, 28, 2, 0, 0, TimeSpan.Zero)).AnalyzeAsync("FPT");

        result.CurrentScenario!.States.Should().BeEmpty();
        result.CurrentScenario.Reason.Should().Be("unadjusted");
    }

    [Fact]
    public async Task too_little_data_still_gets_a_scenario_card_with_the_insufficient_history_reason()
    {
        Prices(ScenarioBars(new DateTime(2026, 11, 27), true, Enumerable.Repeat(100m, 30).ToArray()));

        var result = await Sut(new DateTimeOffset(2026, 11, 28, 2, 0, 0, TimeSpan.Zero)).AnalyzeAsync("FPT");

        result.CurrentScenario!.Reason.Should().Be("insufficient-history");
    }

    [Fact]
    public async Task fewer_than_twenty_bars_also_gets_the_scenario_card_not_a_missing_field()
    {
        Prices(ScenarioBars(new DateTime(2026, 11, 27), true, Enumerable.Repeat(100m, 10).ToArray()));

        var result = await Sut(new DateTimeOffset(2026, 11, 28, 2, 0, 0, TimeSpan.Zero)).AnalyzeAsync("FPT");

        result.CurrentScenario.Should().NotBeNull();
        result.CurrentScenario!.Reason.Should().Be("insufficient-history");
    }

    [Fact]
    public async Task the_forming_bar_of_today_is_not_used_so_a_breakout_candle_still_in_progress_is_not_a_scenario()
    {
        // 27/11/2026 11:00 giờ Việt Nam (04:00Z): nến ngày 27/11 còn đang hình thành
        Prices(ScenarioBars(new DateTime(2026, 11, 27), true, FlatThen(103m)));

        var during = await Sut(new DateTimeOffset(2026, 11, 27, 4, 0, 0, TimeSpan.Zero)).AnalyzeAsync("FPT");
        var after = await Sut(new DateTimeOffset(2026, 11, 27, 9, 0, 0, TimeSpan.Zero)).AnalyzeAsync("FPT");

        during.CurrentScenario!.States.Should().BeEmpty();
        after.CurrentScenario!.States.Should().ContainSingle().Which.Key.Should().Be("breakout-55");
    }

    [Fact]
    public async Task the_scenario_adds_no_data_call_the_series_is_read_once_through_the_existing_path()
    {
        Prices(ScenarioBars(new DateTime(2026, 11, 27), true, FlatThen(103m)));

        await Sut(new DateTimeOffset(2026, 11, 28, 2, 0, 0, TimeSpan.Zero)).AnalyzeAsync("FPT");

        _market.Verify(m => m.GetHistoricalPricesAsync(It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Once);
        _market.VerifyNoOtherCalls();
    }
}
