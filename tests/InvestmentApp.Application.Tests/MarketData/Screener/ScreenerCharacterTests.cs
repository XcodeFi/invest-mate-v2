using FluentAssertions;
using InvestmentApp.Application.MarketData.Screener;

namespace InvestmentApp.Application.Tests.MarketData.Screener;

/// <summary>FIFO #21 C1: nhãn tính chất trên dòng sàng lọc (chỉ từ kho đã có) và bộ lọc theo nhãn.</summary>
public class ScreenerCharacterTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 3, 0, 0, TimeSpan.Zero);

    private static ScreenerRow Row(string symbol, string? icb, decimal capBn = 20_000m, decimal? beta = 1.1m, string floor = "HOSE")
        => new(symbol, floor, icb, capBn, 50_000m, 1_000_000m, 50_000m, 12m, 1.5m, 18m, 8m, 500m, 60, 70, 55, beta);

    private static ScreenerSnapshot Snap(HoseLists? hose, params ScreenerRow[] rows) => new() { Rows = rows, AsOf = Now, Hose = hose, HoseAsOf = hose == null ? null : Now };
    private static HoseLists NoFlags() => new(Array.Empty<HoseStatusEntry>(), Array.Empty<HoseDelisting>());
    private static ScreenerResult Run(ScreenerSnapshot s, ScreenerCriteria? c = null) => ScreenerRules.Evaluate(s, (c ?? new ScreenerCriteria()).Clamped());
    private static string[] Keys(ScreenerPassedRow r) => r.Character!.Tags.Select(t => t.Key).ToArray();

    [Fact]
    public void Every_passed_row_carries_its_character_from_the_snapshot_alone()
    {
        var result = Run(Snap(NoFlags(), Row("MAT", "1000", capBn: 3_000m, beta: 2.0m), Row("PHA", "4000", capBn: 40_000m)));

        Keys(result.Passed.Single(r => r.Symbol == "MAT")).Should().BeEquivalentTo(new[] { "cyclical", "beta-high", "size-small" });
        Keys(result.Passed.Single(r => r.Symbol == "PHA")).Should().BeEquivalentTo(new[] { "defensive", "size-large" });
        result.Passed.Single(r => r.Symbol == "MAT").Character!.Basis.Should().Contain("không phải khuyến nghị");
    }

    [Theory]
    [InlineData(1.79, false)]
    [InlineData(1.80, true)]
    public void The_beta_chip_and_the_beta_flag_agree_at_the_boundary(double beta, bool both)
    {
        var row = Run(Snap(NoFlags(), Row("MAT", "1000", beta: (decimal)beta))).Passed.Single();

        Keys(row).Contains("beta-high").Should().Be(both);
        row.Flags.Any(f => f.StartsWith("beta cao")).Should().Be(both);
    }

    [Fact]
    public void Unverified_hose_rows_carry_the_character_too()
    {
        var result = Run(Snap(null, Row("MAT", "1000")));

        result.Passed.Should().BeEmpty();
        Keys(result.UnverifiedHose.Single()).Should().Contain("cyclical");
    }

    // ---- bộ lọc

    [Fact]
    public void The_character_filter_keeps_only_rows_that_have_every_selected_tag()
    {
        var snap = Snap(NoFlags(), Row("MAT1", "1000", beta: 2.0m), Row("MAT2", "1000", beta: 1.0m), Row("PHA", "4000", beta: 2.0m));

        var onlyCyclical = Run(snap, new ScreenerCriteria { CharacterTags = new[] { "cyclical" } });
        var cyclicalAndHighBeta = Run(snap, new ScreenerCriteria { CharacterTags = new[] { "cyclical", "beta-high" } });

        onlyCyclical.Passed.Select(r => r.Symbol).Should().Equal("MAT1", "MAT2");
        cyclicalAndHighBeta.Passed.Select(r => r.Symbol).Should().Equal("MAT1");
    }

    [Fact]
    public void Contradicting_tags_give_an_empty_list_not_an_error()
    {
        var snap = Snap(NoFlags(), Row("MAT", "1000"), Row("PHA", "4000"));

        Run(snap, new ScreenerCriteria { CharacterTags = new[] { "cyclical", "defensive" } }).Passed.Should().BeEmpty();
    }

    [Fact]
    public void No_filter_changes_nothing()
    {
        var snap = Snap(NoFlags(), Row("MAT", "1000"), Row("PHA", "4000"));

        Run(snap).Passed.Should().HaveCount(2);
        Run(snap, new ScreenerCriteria { CharacterTags = Array.Empty<string>() }).Passed.Should().HaveCount(2);
    }

    [Fact]
    public void Rows_dropped_by_the_filter_are_counted_under_their_own_reason_and_listed_when_asked()
    {
        var snap = Snap(NoFlags(), Row("MAT", "1000"), Row("PHA", "4000"));

        var r = Run(snap, new ScreenerCriteria { CharacterTags = new[] { "cyclical" }, IncludeExcluded = true });

        r.ExcludedCounts.Should().ContainKey("character_filter").WhoseValue.Should().Be(1);
        r.Excluded!.Single().Symbol.Should().Be("PHA");
        r.Excluded!.Single().Reason.Should().Contain("Chu kỳ");
        r.TradeoffCount.Should().Be(0, "lọc theo tính chất không phải đánh đổi chất lượng");
    }

    [Fact]
    public void The_filter_also_applies_to_the_unverified_hose_list()
    {
        var r = Run(Snap(null, Row("MAT", "1000"), Row("PHA", "4000")), new ScreenerCriteria { CharacterTags = new[] { "defensive" } });

        r.UnverifiedHose.Select(x => x.Symbol).Should().Equal("PHA");
    }

    [Fact]
    public void A_row_already_excluded_by_the_criteria_keeps_its_original_reason()
    {
        var snap = Snap(NoFlags(), Row("PHA", "4000", floor: "UPCOM"));   // sàn UPCOM bị loại theo tiêu chí mặc định

        var r = Run(snap, new ScreenerCriteria { CharacterTags = new[] { "cyclical" }, IncludeExcluded = true });

        r.ExcludedCounts.Should().NotContainKey("character_filter");
    }

    // ---- phân tích tham số

    [Fact]
    public void Parse_accepts_the_snapshot_tags_case_insensitively_trimmed_and_deduplicated()
    {
        ScreenerCriteria.ParseCharacterTags(" Cyclical , beta-high,CYCLICAL ").Should().Equal("cyclical", "beta-high");
        ScreenerCriteria.ParseCharacterTags(null).Should().BeEmpty();
        ScreenerCriteria.ParseCharacterTags("  ").Should().BeEmpty();
    }

    [Theory]
    [InlineData("whale")]
    [InlineData("growth")]      // nhãn cần gọi thêm nguồn từng mã: không dùng để lọc danh sách
    [InlineData("dividend")]
    [InlineData("cyclical,smart-money")]
    public void Parse_refuses_unknown_and_lazy_tags_and_names_the_allowed_ones(string csv)
    {
        var ex = FluentActions.Invoking(() => ScreenerCriteria.ParseCharacterTags(csv)).Should().Throw<ArgumentException>().Which;

        ex.Message.Should().Contain("cyclical").And.Contain("defensive").And.Contain("bank").And.Contain("beta-high").And.Contain("size-large").And.Contain("value-vs-industry");
    }

    [Fact]
    public void The_allowed_filter_tags_are_exactly_the_snapshot_only_tags()
    {
        ScreenerCriteria.AllowedCharacterTags.Should().BeEquivalentTo(new[]
        {
            "cyclical", "defensive", "bank", "beta-high", "beta-low", "size-small", "size-mid", "size-large", "value-vs-industry"
        });
    }

    [Fact]
    public void Clamped_keeps_the_selected_tags()
    {
        new ScreenerCriteria { CharacterTags = new[] { "bank" } }.Clamped().CharacterTags.Should().Equal("bank");
    }
}
