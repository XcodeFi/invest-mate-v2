using FluentAssertions;
using InvestmentApp.Application.MarketData.Valuation;

namespace InvestmentApp.Application.Tests.MarketData.Valuation;

public class IncomeGrowthTests
{
    private static List<QuarterlyIncome> Series(params (int y, int q, decimal? rev, decimal? np)[] items)
        => items.Select(i => new QuarterlyIncome(i.y, i.q, i.rev, i.np)).ToList();

    /// <summary>8 quý liên tiếp từ Q2/2026 lùi về Q3/2024 (thứ tự nguồn: mới nhất trước).</summary>
    private static List<QuarterlyIncome> Eight(Func<int, decimal?> rev, Func<int, decimal?> np)
        => Enumerable.Range(0, 8).Select(i =>
        {
            var idx = 2026 * 4 + 1 - i;
            return new QuarterlyIncome(idx / 4, idx % 4 + 1, rev(i), np(i));
        }).ToList();

    [Fact]
    public void Same_quarter_last_year_is_matched_by_year_and_quarter_not_by_position()
    {
        // thiếu Q1/2026: vị trí 4 sẽ trỏ sai quý nếu ghép theo chỉ số mảng
        var q = Series((2026, 2, 140m, 14m), (2025, 4, 130m, 13m), (2025, 3, 120m, 12m), (2025, 2, 100m, 10m), (2025, 1, 90m, 9m));

        var g = IncomeGrowth.Compute(q);

        g.LatestQuarter.Should().Be("Q2/2026");
        g.NetProfitQuarterYoY.Base.Should().Be(10m, "Q2/2025");
        g.NetProfitQuarterYoY.ChangePct.Should().Be(40m);
        g.RevenueQuarterYoY.ChangePct.Should().Be(40m);
    }

    [Fact]
    public void Four_quarter_sum_needs_eight_consecutive_quarters_and_compares_to_the_four_before()
    {
        var q = Eight(i => 100m, i => i < 4 ? 14m : 10m);   // 4 quý gần nhất 14, 4 quý trước 10

        var g = IncomeGrowth.Compute(q);

        g.NetProfitFourQuarters.Current.Should().Be(56m);
        g.NetProfitFourQuarters.Base.Should().Be(40m);
        g.NetProfitFourQuarters.ChangePct.Should().Be(40m);
        g.RevenueFourQuarters.ChangePct.Should().Be(0m);
    }

    [Fact]
    public void A_missing_quarter_in_the_window_makes_the_four_quarter_figure_unavailable_never_zero_filled()
    {
        var q = Eight(i => 100m, i => 10m);
        q.RemoveAt(5);

        var g = IncomeGrowth.Compute(q);

        g.NetProfitFourQuarters.Status.Should().Be("unavailable");
        g.NetProfitFourQuarters.ChangePct.Should().BeNull();
        g.NetProfitQuarterYoY.Status.Should().Be("ok", "so cùng quý vẫn tính được");
    }

    [Fact]
    public void A_null_value_inside_the_window_is_unavailable_not_zero()
    {
        var q = Eight(i => 100m, i => i == 2 ? null : 10m);

        IncomeGrowth.Compute(q).NetProfitFourQuarters.Status.Should().Be("unavailable");
    }

    [Theory]
    [InlineData(-5, "base_not_positive")]
    [InlineData(0, "base_not_positive")]
    [InlineData(0.5, "base_tiny")]       // đúng ngưỡng ≈ 0: coi là nhỏ
    [InlineData(0.51, "ok")]
    public void Growth_over_a_non_positive_or_tiny_base_has_no_percentage_but_keeps_the_absolute_change(double baseline, string status)
    {
        var g = IncomeGrowth.Change(20m, (decimal)baseline, new ValuationOptions());

        g.Status.Should().Be(status);
        g.AbsChange.Should().Be(Math.Round(20m - (decimal)baseline, 2));
        if (status != "ok") g.ChangePct.Should().BeNull();
    }

    [Fact]
    public void A_loss_this_year_over_a_positive_base_is_a_real_negative_percentage()
    {
        var g = IncomeGrowth.Change(-4m, 10m, new ValuationOptions());

        g.ChangePct.Should().Be(-140m);
        g.Status.Should().Be("ok");
    }

    [Theory]
    [InlineData(300, false)]
    [InlineData(300.1, true)]
    public void More_than_300_percent_is_flagged_huge_exactly_above_the_threshold(double pct, bool huge)
    {
        var g = IncomeGrowth.Change(10m * (1 + (decimal)pct / 100m), 10m, new ValuationOptions());

        g.Huge.Should().Be(huge);
    }

    [Fact]
    public void Negative_huge_swings_are_flagged_too()
        => IncomeGrowth.Change(-30m, 10m, new ValuationOptions()).Huge.Should().BeTrue();

    [Fact]
    public void No_data_gives_an_empty_result()
    {
        var g = IncomeGrowth.Compute(Array.Empty<QuarterlyIncome>());

        g.LatestQuarter.Should().BeNull();
        g.NetProfitQuarterYoY.Status.Should().Be("unavailable");
    }

    [Fact]
    public void Duplicate_quarters_do_not_throw_first_wins()
    {
        var g = IncomeGrowth.Compute(Series((2026, 2, 1m, 1m), (2026, 2, 9m, 9m), (2025, 2, 1m, 1m)));

        g.NetProfitQuarterYoY.Current.Should().Be(1m);
    }

    [Fact]
    public void Percentages_are_rounded_to_one_decimal()
        => IncomeGrowth.Change(11.234m, 10m, new ValuationOptions()).ChangePct.Should().Be(12.3m);
}
