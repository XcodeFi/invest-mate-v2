using FluentAssertions;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Scenarios;
using Xunit;

namespace InvestmentApp.Application.Tests.MarketData.Scenarios;

/// <summary>
/// Các biên của dòng thời gian kịch bản: dấu bằng (đóng cửa đúng bằng pivot, đáy, mức cắt lỗ), khoảng nghỉ 20 phiên, độ dài nhìn lại 20 và 55 phiên,
/// và quy tắc "nến đầu tiên". Chuỗi dựng từ đóng cửa: mở = đóng, cao = đóng × 1,004, thấp = đóng × 0,996, đỉnh 20 phiên của chuỗi phẳng 100 là 100,4 và đáy là 99,6.
/// </summary>
public class ScenarioTimelineBoundaryTests
{
    private static readonly DateTime Day0 = new(2025, 1, 1);

    private static List<StockPriceData> Bars(params IEnumerable<decimal>[] parts) =>
        parts.SelectMany(p => p).Select((c, i) => new StockPriceData
        {
            Symbol = "TST", Date = Day0.AddDays(i), Open = c, High = c * 1.004m, Low = c * 0.996m, Close = c, Volume = 1000, IsAdjusted = true
        }).ToList();

    private static IEnumerable<decimal> Flat(int n, decimal v = 100m) => Enumerable.Repeat(v, n);
    private static IEnumerable<decimal> C(params decimal[] v) => v;

    private static ScenarioTimeline Timeline(List<StockPriceData> bars) => ScenarioTimeline.Build(bars);

    private static string[] KeysAt(ScenarioTimeline t, int index) => t.Instances.Where(i => i.SignalIndex == index).Select(i => i.Key).OrderBy(k => k).ToArray();

    // ---------------- dấu bằng

    [Fact]
    public void a_close_exactly_at_the_pivot_on_the_candidate_candle_is_not_a_breakout()
    {
        // HIỆN TRẠNG được ghim: tín hiệu cần đóng cửa CHẶT trên đỉnh trước (đỉnh 100,4); đổi sang >= thì đổi số liệu nên phải chạy lại back-test trực tiếp
        Timeline(Bars(Flat(60), C(100.4m))).Instances.Should().BeEmpty();
        Timeline(Bars(Flat(60), C(100.5m))).Instances.Should().ContainSingle(i => i.Key == ScenarioKeys.Breakout55);
    }

    [Fact]
    public void a_close_exactly_at_the_support_on_the_candidate_candle_is_not_a_breakdown()
    {
        // đáy trước 99,6: đóng cửa đúng 99,6 chưa phải thủng; 99,5 mới là thủng
        Timeline(Bars(Flat(60), C(99.6m))).Instances.Should().BeEmpty();
        Timeline(Bars(Flat(60), C(99.5m))).Instances.Should().ContainSingle(i => i.Key == ScenarioKeys.Breakdown20 || i.Key == ScenarioKeys.BearTrap);
    }

    [Fact]
    public void a_close_exactly_at_the_pivot_after_a_breakout_is_not_a_return_below_it()
    {
        var t = Timeline(Bars(Flat(60), C(103m, 100.4m, 101m, 101m, 101m, 101m)));

        t.EpisodesOf(ScenarioKeys.FailedBreakout).Should().BeEmpty();
        t.EpisodesOf(ScenarioKeys.Breakout55).Single().ActiveThrough.Should().Be(65, "đóng cửa đúng bằng pivot không làm hết hiệu lực");
    }

    [Fact]
    public void a_failed_breakout_is_not_ended_by_a_close_exactly_at_the_pivot()
    {
        var t = Timeline(Bars(Flat(60), C(103m, 104m, 100m, 100.4m), Flat(6)));

        t.EpisodesOf(ScenarioKeys.FailedBreakout).Single().ActiveThrough.Should().Be(67, "62 + 5 phiên; đóng cửa bằng pivot không phải là lấy lại trên pivot");
    }

    [Fact]
    public void a_close_exactly_at_the_support_after_a_breakdown_is_not_a_recovery()
    {
        var t = Timeline(Bars(Flat(60), C(97m, 99.6m, 96m, 96m, 96m, 96m)));

        t.EpisodesOf(ScenarioKeys.BearTrap).Should().BeEmpty();
        t.EpisodesOf(ScenarioKeys.Breakdown20).Single().ActiveThrough.Should().Be(65);
    }

    [Fact]
    public void a_low_exactly_at_the_bear_trap_stop_ends_it()
    {
        // thấp của 96,03 là 95,64588 = đúng mức cắt lỗ (96,612 × 0,99)
        var t = Timeline(Bars(Flat(60), C(97m, 98m, 100m, 96.03m)));

        t.EpisodesOf(ScenarioKeys.BearTrap).Single().ActiveThrough.Should().Be(62);
    }

    // ---------------- khoảng nghỉ

    [Fact]
    public void a_breakout_nineteen_sessions_after_the_first_is_inside_the_cooldown()
    {
        var t = Timeline(Bars(Flat(60), C(103m), Flat(18), C(106m)));   // phiên 60 và 79

        KeysAt(t, 79).Should().BeEmpty();
    }

    [Fact]
    public void a_breakdown_exactly_twenty_sessions_after_the_first_is_a_new_signal()
    {
        var t = Timeline(Bars(Flat(60), C(97m), Flat(19), C(94m)));   // phiên 60 và 80

        t.EpisodesOf(ScenarioKeys.Breakdown20).Select(i => i.SignalIndex).Should().Equal(60, 80);
    }

    [Fact]
    public void a_breakdown_nineteen_sessions_after_the_first_is_inside_the_cooldown()
    {
        var t = Timeline(Bars(Flat(60), C(97m), Flat(18), C(94m)));   // phiên 60 và 79

        t.EpisodesOf(ScenarioKeys.Breakdown20).Select(i => i.SignalIndex).Should().Equal(60);
    }

    // ---------------- độ dài nhìn lại

    [Fact]
    public void the_fifty_five_session_window_includes_the_session_fifty_five_back_and_excludes_the_one_before()
    {
        // đỉnh ở phiên 5 nằm trong 55 phiên trước phiên 60 (5..59) nên chỉ còn vượt đỉnh 20 phiên; đỉnh ở phiên 4 nằm ngoài nên là vượt đỉnh 55 phiên
        KeysAt(Timeline(Bars(Flat(5), C(110m), Flat(54), C(103m))), 60).Should().Equal("breakout-20");
        KeysAt(Timeline(Bars(Flat(4), C(110m), Flat(55), C(103m))), 60).Should().Equal("breakout-55");
    }

    [Fact]
    public void the_twenty_session_window_includes_the_session_twenty_back_and_excludes_the_one_before()
    {
        // đỉnh ở phiên 40 nằm trong 20 phiên trước phiên 60 (40..59) nên không có vượt đỉnh; đỉnh ở phiên 39 nằm ngoài nên có vượt đỉnh 20 phiên
        KeysAt(Timeline(Bars(Flat(40), C(110m), Flat(19), C(103m))), 60).Should().BeEmpty();
        KeysAt(Timeline(Bars(Flat(39), C(110m), Flat(20), C(103m))), 60).Should().Equal("breakout-20");
    }

    // ---------------- nến đầu tiên

    [Fact]
    public void a_steadily_rising_series_has_no_first_candle_after_the_start_so_no_breakout_is_signalled()
    {
        var bars = Bars(Enumerable.Range(0, 30).Select(i => 100m + i));

        Timeline(bars).Instances.Should().BeEmpty("phiên liền trước đã đóng cửa trên đỉnh trước đó nên không phải nến vượt đầu tiên");
    }

    [Fact]
    public void a_steadily_falling_series_has_no_first_candle_after_the_start_so_no_breakdown_is_signalled()
    {
        var bars = Bars(Enumerable.Range(0, 30).Select(i => 200m - i));

        Timeline(bars).Instances.Should().BeEmpty();
    }
}
