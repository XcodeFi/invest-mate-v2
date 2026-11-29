using FluentAssertions;
using InvestmentApp.Application.MarketData.Screener;
using InvestmentApp.Application.MarketData.Valuation;

namespace InvestmentApp.Application.Tests.MarketData.Valuation;

public class IndustryComparerTests
{
    private static ScreenerRow R(string sym, string? group, decimal? pe = 10m, decimal? pb = 1m, decimal? roe = 15m, decimal cap = 1_000m)
        => new(sym, "HOSE", group, cap, 20_000m, 1_000_000m, 20_000m, pe, pb, roe, 5m, 100m, 50, 50, 50, 1m);

    private static List<ScreenerRow> Group(string group, int n, Func<int, decimal?> pe, Func<int, decimal?>? roe = null)
        => Enumerable.Range(0, n).Select(i => R($"{group}{i}", group, pe(i), 1m + i * 0.1m, roe?.Invoke(i) ?? 10m + i, 1_000m + i)).ToList();

    [Fact]
    public void Quantile_is_linear_interpolation_type_7()
    {
        var s = new decimal[] { 1, 2, 3, 4, 5 };
        InvestmentApp.Application.MarketData.Valuation.IndustryComparer.Quantile(s, 0.5m).Should().Be(3m);
        IndustryComparer.Quantile(s, 0.25m).Should().Be(2m);
        IndustryComparer.Quantile(s, 0.75m).Should().Be(4m);
        IndustryComparer.Quantile(new decimal[] { 1, 2, 3, 4 }, 0.5m).Should().Be(2.5m);
    }

    [Theory]
    [InlineData(1, 10)]    // thấp nhất: 0 mã thấp hơn, cộng nửa mã bằng chính nó: 100 × 0,5/5
    [InlineData(3, 50)]    // 2 mã thấp hơn + nửa chính nó, trên 5
    [InlineData(5, 90)]
    public void MidRankPercentile_counts_peers_below(int value, int expected)
        => IndustryComparer.MidRankPercentile(new decimal[] { 1, 2, 3, 4, 5 }, value).Should().Be(expected);

    [Fact]
    public void MidRankPercentile_rounds_a_half_up_not_to_even()
    {
        // 8 mã, giá trị đứng đầu với một mã bằng nó: 100 × (0 + 2/2) / 8 = 12,5 → 13 (làm tròn xa số 0; làm tròn chẵn sẽ ra 12)
        IndustryComparer.MidRankPercentile(new decimal[] { 5, 5, 6, 7, 8, 9, 10, 11 }, 5).Should().Be(13);
        // 8 mã, hai mã nhỏ hơn và một mã bằng: 100 × (2 + 0,5) / 8 = 31,25 → 31 (không bị đẩy lên)
        IndustryComparer.MidRankPercentile(new decimal[] { 1, 2, 5, 7, 8, 9, 10, 11 }, 5).Should().Be(31);
        // ba mã nhỏ hơn và một mã bằng: 100 × (3 + 0,5) / 8 = 43,75 → 44
        IndustryComparer.MidRankPercentile(new decimal[] { 1, 2, 3, 5, 8, 9, 10, 11 }, 5).Should().Be(44);
        // đúng .5 ở số lẻ: 100 × (1 + 0,5) / 12 = 12,5 → 13
        IndustryComparer.MidRankPercentile(new decimal[] { 1, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15 }, 5).Should().Be(13);
    }

    [Fact]
    public void MidRankPercentile_ties_count_half()
        => IndustryComparer.MidRankPercentile(new decimal[] { 2, 2, 2, 2 }, 2).Should().Be(50);

    [Fact]
    public void A_group_of_exactly_five_comparable_peers_is_compared_four_is_not()
    {
        var five = Group("A", 5, i => 5m + i);
        var four = Group("B", 4, i => 5m + i);

        var c = IndustryComparer.CompareAll(five.Concat(four).ToList());

        c["A0"].Metrics.Single(m => m.Key == "pe4q").Comparable.Should().BeTrue();
        c["A0"].Metrics.Single(m => m.Key == "pe4q").PeerCount.Should().Be(5);
        var b = c["B0"].Metrics.Single(m => m.Key == "pe4q");
        b.Comparable.Should().BeFalse();
        b.Reason.Should().Be("too_few_peers");
        b.Median.Should().BeNull();
        b.Percentile.Should().BeNull();
    }

    [Fact]
    public void The_five_peer_minimum_applies_AFTER_exclusions_of_loss_makers_and_extreme_pe()
    {
        // 7 mã trong nhóm nhưng chỉ 4 có P/E dùng được (1 lỗ, 1 > 100, 1 null)
        var rows = new List<ScreenerRow>
        {
            R("A0", "G", 5), R("A1", "G", 6), R("A2", "G", 7), R("A3", "G", 8), R("A4", "G", -3), R("A5", "G", 150), R("A6", "G", null)
        };

        var c = IndustryComparer.CompareAll(rows);

        var pe = c["A0"].Metrics.Single(m => m.Key == "pe4q");
        pe.PeerCount.Should().Be(4);
        pe.Comparable.Should().BeFalse();
        pe.Reason.Should().Be("too_few_peers");
        c["A0"].GroupSize.Should().Be(7);
    }

    [Fact]
    public void P_E_bounds_are_zero_exclusive_and_max_pe_inclusive()
    {
        var rows = Group("G", 5, i => 10m + i).Concat(new[] { R("ZERO", "G", 0m), R("EDGE", "G", 100m), R("OVER", "G", 100.01m) }).ToList();

        var c = IndustryComparer.CompareAll(rows);

        c["ZERO"].Metrics.Single(m => m.Key == "pe4q").Reason.Should().Be("no_value", "0 từ nguồn là chưa có số, không phải lỗ");
        c["OVER"].Metrics.Single(m => m.Key == "pe4q").Reason.Should().Be("out_of_range");
        var edge = c["EDGE"].Metrics.Single(m => m.Key == "pe4q");
        edge.Comparable.Should().BeTrue("đúng 100 vẫn nằm trong tập");
        edge.PeerCount.Should().Be(6);
    }

    [Fact]
    public void A_loss_maker_has_no_pe_tag_but_still_gets_pb_and_roe()
    {
        var rows = Group("G", 6, i => 8m + i).Concat(new[] { R("LOSS", "G", -4m, 1.2m, -2m) }).ToList();

        var loss = IndustryComparer.CompareAll(rows)["LOSS"];

        loss.Metrics.Single(m => m.Key == "pe4q").Comparable.Should().BeFalse();
        loss.Metrics.Single(m => m.Key == "pb4q").Comparable.Should().BeTrue();
        loss.Metrics.Single(m => m.Key == "roe").Percentile.Should().BeLessThan(10, "ROE âm thấp nhất nhóm");
    }

    [Fact]
    public void A_group_whose_roe_median_is_not_positive_still_gets_a_percentile_but_no_percent_versus_median()
    {
        // ROE của nhóm: -12, -9, -6, -3, -1, -0,5 → trung vị -4,5 (≤ 0); mã đang xét có ROE -6 (đứng thứ ba từ dưới)
        var roes = new decimal[] { -12m, -9m, -6m, -3m, -1m, -0.5m };
        var rows = Group("G", 6, i => 8m + i, i => roes[i]);

        var m = IndustryComparer.CompareAll(rows)["G2"].Metrics.Single(x => x.Key == "roe");

        m.Comparable.Should().BeTrue();
        m.Median.Should().Be(-4.5m);
        m.Median!.Value.Should().BeLessThanOrEqualTo(0);
        m.Percentile.Should().Be(42, "100 × (2 mã thấp hơn + nửa mã bằng chính nó) / 6 = 41,67 → 42");
        m.VsMedianPct.Should().BeNull("chia cho trung vị ≤ 0 không có nghĩa: không in phần trăm chênh");
    }

    [Fact]
    public void A_group_whose_roe_median_is_exactly_zero_also_has_no_percent_versus_median()
    {
        // trung vị 0 (hai mã giữa -1 và +1): ROE đúng 0 bị coi là chưa có số, nên dùng -1 và 1
        var roes = new decimal[] { -8m, -4m, -1m, 1m, 4m, 8m };
        var rows = Group("G", 6, i => 8m + i, i => roes[i]);

        var m = IndustryComparer.CompareAll(rows)["G3"].Metrics.Single(x => x.Key == "roe");

        m.Median.Should().Be(0m);
        m.VsMedianPct.Should().BeNull();
        m.Percentile.Should().Be(58, "100 × (3 + 0,5) / 6 = 58,33");
    }

    [Fact]
    public void Zero_pe_pb_and_roe_from_the_source_mean_missing_not_a_value_and_stay_out_of_the_set()
    {
        var rows = Group("G", 5, i => 8m + i).Concat(new[] { R("Z", "G", 0m, 0m, 0m) }).ToList();

        var z = IndustryComparer.CompareAll(rows)["Z"];

        foreach (var key in new[] { "pe4q", "pb4q", "roe" })
        {
            var m = z.Metrics.Single(x => x.Key == key);
            m.Comparable.Should().BeFalse(key);
            m.Reason.Should().Be("no_value", key);
            m.Value.Should().BeNull(key, "vắng mặt, không hiển thị 0");
            m.PeerCount.Should().Be(5, "mã 0 không vào tập: " + key);
        }
    }

    [Fact]
    public void Negative_pe_is_a_loss_and_negative_pb_is_not_applicable()
    {
        var rows = Group("G", 5, i => 8m + i).Concat(new[] { R("N", "G", -3m, -0.5m, 4m) }).ToList();

        var n = IndustryComparer.CompareAll(rows)["N"];

        n.Metrics.Single(m => m.Key == "pe4q").Reason.Should().Be("not_applicable_loss");
        n.Metrics.Single(m => m.Key == "pb4q").Reason.Should().Be("not_applicable_loss");
    }

    [Fact]
    public void Median_percentile_and_vs_median_are_computed_over_the_same_filtered_set()
    {
        var rows = new[] { 4m, 6m, 8m, 10m, 12m }.Select((p, i) => R($"S{i}", "G", p)).Append(R("LOSS", "G", -5m)).ToList();

        var pe = IndustryComparer.CompareAll(rows)["S1"].Metrics.Single(m => m.Key == "pe4q");

        pe.PeerCount.Should().Be(5, "mã lỗ không vào tập");
        pe.Median.Should().Be(8m);
        pe.P25.Should().Be(6m);
        pe.P75.Should().Be(10m);
        pe.Percentile.Should().Be(30, "1 mã thấp hơn trên 5: 100 × 1/5 = 20, cộng nửa mã bằng chính nó = 30");
        pe.VsMedianPct.Should().Be(-25m);
    }

    [Fact]
    public void Market_cap_rank_is_largest_first_within_the_whole_group()
    {
        var rows = Enumerable.Range(0, 4).Select(i => R($"S{i}", "G", cap: 100m * (i + 1))).ToList();   // 100..400
        var c = IndustryComparer.CompareAll(rows);

        c["S3"].CapRank.Should().Be(1);
        c["S0"].CapRank.Should().Be(4);
        c["S0"].GroupSize.Should().Be(4);
    }

    [Fact]
    public void Groups_are_never_pooled_and_codes_are_used_exactly_as_given()
    {
        var rows = Group("8300", 5, i => 8m + i).Concat(Group("8600", 5, i => 30m + i)).ToList();

        var c = IndustryComparer.CompareAll(rows);

        c["83000"].Metrics.Single(m => m.Key == "pe4q").Median.Should().Be(10m);
        c["86000"].Metrics.Single(m => m.Key == "pe4q").Median.Should().Be(32m);
    }

    [Theory]
    [InlineData("8300", true)]
    [InlineData("8", true)]
    [InlineData("3500", false)]
    [InlineData("0500", false)]
    public void Finance_groups_are_flagged_by_the_leading_8(string code, bool finance)
        => IndustryComparer.CompareAll(Group(code, 5, i => 5m + i))[$"{code}0"].IsFinance.Should().Be(finance);

    [Fact]
    public void A_row_without_a_group_has_no_comparison()
    {
        var c = IndustryComparer.CompareAll(new[] { R("X", null), R("Y", "  ") });

        c["X"].HasGroup.Should().BeFalse();
        c["X"].Metrics.Should().BeEmpty();
        c["Y"].HasGroup.Should().BeFalse();
    }

    [Fact]
    public void Defaults_are_pinned()
    {
        var o = new ValuationOptions();
        o.MinPeers.Should().Be(5);
        o.MaxPe.Should().Be(100m);
        o.HugeChangePct.Should().Be(300m);
    }

    [Fact]
    public void The_comparison_has_no_score_verdict_or_recommendation_member()
    {
        var names = typeof(IndustryComparison).GetProperties().Concat(typeof(IndustryMetricComparison).GetProperties()).Select(p => p.Name.ToLowerInvariant());

        names.Should().NotContain(n => n.Contains("score") || n.Contains("verdict") || n.Contains("recommend") || n.Contains("rating") || n.Contains("cheap") || n.Contains("expensive"));
    }

    [Fact]
    public void Sixty_thousand_comparisons_over_a_realistic_universe_are_fast()
    {
        var rows = Enumerable.Range(0, 1_850).Select(i => R($"S{i:0000}", $"{(i % 40) * 100:0000}", 5m + i % 30, 0.5m + (i % 20) * 0.1m, 5m + i % 25, 100m + i)).ToList();

        var sw = System.Diagnostics.Stopwatch.StartNew();
        var all = IndustryComparer.CompareAll(rows);
        sw.Stop();

        all.Should().HaveCount(1_850);
        sw.ElapsedMilliseconds.Should().BeLessThan(2_000);
    }
}
