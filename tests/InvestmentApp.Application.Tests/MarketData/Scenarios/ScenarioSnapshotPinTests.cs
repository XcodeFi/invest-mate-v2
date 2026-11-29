using FluentAssertions;
using InvestmentApp.Application.MarketData.Patterns;
using InvestmentApp.Application.MarketData.Scenarios;
using Xunit;

namespace InvestmentApp.Application.Tests.MarketData.Scenarios;

/// <summary>
/// Ghim số liệu của lần chạy back-test trực tiếp ngày 29/11/2026 (30 mã VN30, 29/11/2023 đến 27/11/2026). Đổi một số trong hằng số mà không chạy lại back-test thì test đỏ:
/// số trên thẻ phải luôn truy được về một lần chạy có thật. Muốn đổi số thì chạy lại ScenarioBacktestLive rồi cập nhật cả hằng số lẫn các dòng dưới đây.
/// </summary>
public class ScenarioSnapshotPinTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 3, 0, 0, TimeSpan.Zero);

    private static ScenarioSnapshot Snap => ScenarioStatsBuilder.Snapshot!;

    private static ScenarioHistoricalMatch Match(string key, string bucket) => ScenarioStatsBuilder.Match(Snap, key, bucket, Now)!;

    [Fact]
    public void the_snapshot_is_the_live_run_of_29_11_2026_over_thirty_vn30_symbols()
    {
        ScenarioStatsBuilder.Snapshot.Should().NotBeNull();
        Snap.RunDate.Should().Be(new DateTime(2026, 11, 29));
        Snap.WindowStart.Should().Be(new DateTime(2023, 11, 29));
        Snap.WindowEnd.Should().Be(new DateTime(2026, 11, 27));
        Snap.Universe.Should().Be("30 mã VN30 hiện tại");
        Snap.Rows.Should().HaveCount(10);
        Snap.Rows.Select(r => (r.Key, r.Bucket)).Should().BeEquivalentTo(new[]
        {
            ("bear-trap", "0"), ("bear-trap", "1-5"), ("failed-breakout", "0"), ("failed-breakout", "1-5"), ("breakout-55", "0"),
            ("breakout-55", "1-5"), ("breakout-20", "0"), ("breakout-20", "1-5"), ("breakdown-20", "0"), ("breakdown-20", "1-5")
        });
    }

    [Theory]
    [InlineData("bear-trap", "0", 205, 56)]
    [InlineData("bear-trap", "1-5", 200, 55)]
    [InlineData("failed-breakout", "0", 215, 72)]
    [InlineData("failed-breakout", "1-5", 168, 74)]
    [InlineData("breakout-55", "0", 226, 60)]
    [InlineData("breakout-55", "1-5", 173, 57)]
    [InlineData("breakout-20", "0", 276, 64)]
    [InlineData("breakout-20", "1-5", 212, 64)]
    [InlineData("breakdown-20", "0", 362, 54)]
    [InlineData("breakdown-20", "1-5", 271, 55)]
    public void each_row_keeps_its_episode_and_cluster_counts_and_clears_both_thresholds(string key, string bucket, int episodes, int clusters)
    {
        var m = Match(key, bucket);

        m.Episodes.Should().Be(episodes);
        m.Clusters.Should().Be(clusters);
        m.RatesShown.Should().BeTrue("cả số lần độc lập lẫn số cụm đều từ 30 trở lên");
        m.IsStale.Should().BeFalse();
    }

    [Fact]
    public void the_bear_trap_row_pins_its_three_outcomes_and_excursions()
    {
        var m = Match("bear-trap", "0");

        m.Outcomes.Select(o => (o.Key, o.Count)).Should().Equal(("reached-2r", 51), ("stopped-first", 100), ("timeout", 54));
        m.Outcomes.Select(o => o.Pct).Should().Equal(24.9m, 48.8m, 26.3m);
        m.AdverseExcursion!.TwoSessions.P50.Should().Be(1.4); m.AdverseExcursion.TwoSessions.P90.Should().Be(3.9);
        m.AdverseExcursion.WholeTrade.P50.Should().Be(3.7); m.AdverseExcursion.WholeTrade.P90.Should().Be(8.6);
    }

    [Fact]
    public void the_breakout_rows_pin_their_outcome_counts()
    {
        Match("breakout-55", "0").Outcomes.Select(o => o.Count).Should().Equal(60, 159, 7);
        Match("breakout-55", "1-5").Outcomes.Select(o => o.Count).Should().Equal(57, 105, 11);
        Match("breakout-20", "0").Outcomes.Select(o => o.Count).Should().Equal(58, 212, 6);
        Match("breakout-20", "1-5").Outcomes.Select(o => o.Count).Should().Equal(51, 148, 13);
    }

    [Fact]
    public void the_breakdown_row_pins_forward_changes_below_entry_and_bear_trap_share()
    {
        var m = Match("breakdown-20", "0");

        m.ForwardChanges.Select(f => (f.Sessions, f.P10, f.P50, f.P90)).Should().Equal((5, -5.5, 0.5, 6.7), (10, -7.2, 0.4, 8.7), (20, -7.8, 0.4, 11.3));
        m.ClosedBelowEntryAt10!.Count.Should().Be(170);
        m.BecameBearTrap!.Count.Should().Be(201);
        m.MaxFurtherDrop!.P50.Should().Be(4.7); m.MaxFurtherDrop.P90.Should().Be(14.2);
    }

    [Fact]
    public void the_failed_breakout_rows_have_no_bear_trap_count_and_pin_their_forward_changes()
    {
        var m = Match("failed-breakout", "1-5");

        m.BecameBearTrap.Should().BeNull();
        m.ClosedBelowEntryAt10!.Count.Should().Be(76);
        m.ForwardChanges.Select(f => (f.Sessions, f.P10, f.P50, f.P90)).Should().Equal((5, -4.0, 0.0, 4.9), (10, -5.6, 0.3, 7.6), (20, -8.0, -0.4, 13.1));
    }

    [Fact]
    public void a_bullish_row_outcome_counts_add_up_to_its_episodes()
    {
        foreach (var r in Snap.Rows.Where(r => r.Bullish != null))
            (r.Bullish!.Success + r.Bullish.StopFirst + r.Bullish.Timeout).Should().Be(r.Episodes, $"{r.Key} {r.Bucket}: ba kết cục phủ hết các lần đã tính");
    }

    /// <summary>Số lần bị bỏ qua (giá mở cửa chạm trần) và bị cắt (hết dữ liệu trước khi ra kết cục) nằm NGOÀI số lần đã tính; ghim từng số của lần chạy ngày 29/11/2026.</summary>
    [Theory]
    [InlineData("bear-trap", "0", 1, 2)]
    [InlineData("bear-trap", "1-5", 2, 0)]
    [InlineData("failed-breakout", "0", 0, 4)]
    [InlineData("failed-breakout", "1-5", 0, 4)]
    [InlineData("breakout-55", "0", 8, 0)]
    [InlineData("breakout-55", "1-5", 21, 0)]
    [InlineData("breakout-20", "0", 15, 0)]
    [InlineData("breakout-20", "1-5", 19, 0)]
    [InlineData("breakdown-20", "0", 0, 20)]
    [InlineData("breakdown-20", "1-5", 0, 19)]
    public void each_row_pins_its_skipped_and_censored_counts_which_are_outside_the_episodes(string key, string bucket, int skipped, int censored)
    {
        var r = Snap.Rows.Single(x => x.Key == key && x.Bucket == bucket);

        r.Skipped.Should().Be(skipped);
        r.Censored.Should().Be(censored);
    }

    [Fact]
    public void a_percentage_exactly_on_a_half_tenth_rounds_away_from_zero()
    {
        // 80 lần: 1/80 = 1,25% -> 1,3 (làm tròn chẵn sẽ ra 1,2); 3/80 = 3,75% -> 3,8; 9/80 = 11,25% -> 11,3
        var snap = new ScenarioSnapshot(new DateTime(2026, 11, 29), new DateTime(2023, 11, 29), new DateTime(2026, 11, 27), "30 mã VN30 hiện tại", new[]
        {
            new ScenarioRowRaw("breakout-20", "0", 80, 40, 0, 0, new BullishRaw(1, 70, 9, new ExcursionRaw(1.0, 2.0), new ExcursionRaw(1.0, 2.0)), null),
            new ScenarioRowRaw("breakout-55", "0", 80, 40, 0, 0, new BullishRaw(3, 68, 9, new ExcursionRaw(1.0, 2.0), new ExcursionRaw(1.0, 2.0)), null)
        });

        ScenarioStatsBuilder.Match(snap, "breakout-20", "0", Now)!.Outcomes.Select(o => o.Pct).Should().Equal(1.3m, 87.5m, 11.3m);
        ScenarioStatsBuilder.Match(snap, "breakout-55", "0", Now)!.Outcomes.Select(o => o.Pct).Should().Equal(3.8m, 85m, 11.3m);
    }

    [Fact]
    public void the_snapshot_turns_stale_after_one_hundred_eighty_days()
    {
        ScenarioStatsBuilder.Match(Snap, "bear-trap", "0", new DateTimeOffset(2027, 5, 27, 0, 0, 0, TimeSpan.Zero))!.IsStale.Should().BeFalse("đúng 179 ngày");
        ScenarioStatsBuilder.Match(Snap, "bear-trap", "0", new DateTimeOffset(2027, 5, 29, 0, 0, 0, TimeSpan.Zero))!.IsStale.Should().BeTrue("181 ngày");
    }
}
