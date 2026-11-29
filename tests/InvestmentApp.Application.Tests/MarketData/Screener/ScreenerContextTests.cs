using FluentAssertions;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Queries.ScreenStocks;
using InvestmentApp.Application.MarketData.Screener;
using Moq;
using Xunit;

namespace InvestmentApp.Application.Tests.MarketData.Screener;

/// <summary>Bảng sức mạnh ngành (tập cố định, trung vị, ngưỡng 15 mã) và hai cờ lệch bối cảnh ("Ngược ngành", "Mạnh khi thị trường nghịch"); cờ chỉ gắn nhãn, không loại.</summary>
public class ScreenerContextTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 3, 0, 0, TimeSpan.Zero);

    private static ScreenerRow Row(string symbol, string? icb = "8000", int? rs3m = 60, string floor = "HOSE",
        decimal capBn = 20_000m, decimal price = 50_000m, decimal? vol = 1_000_000m, decimal? roe = 18m)
        => new(symbol, floor, icb, capBn, price, vol, price, 12m, 1.5m, roe, 8m, 500m, 60, rs3m, 55, 1.1m);

    private static List<ScreenerRow> Sector(string icb, IEnumerable<int?> ranks, string prefix)
        => ranks.Select((r, i) => Row($"{prefix}{i:00}", icb, r)).ToList();

    private static MarketContext Market(string state, bool available = true) => available
        ? new MarketContext { Available = true, State = state, StateLabel = state }
        : MarketContext.Unavailable("no-data");

    private static ScreenerSnapshot Snap(IEnumerable<ScreenerRow> rows) => new()
    {
        Rows = rows.ToList(), AsOf = Now, Hose = new HoseLists(Array.Empty<HoseStatusEntry>(), Array.Empty<HoseDelisting>())
    };

    // ---------------- tập cố định và trung vị

    [Fact]
    public void the_population_ignores_user_criteria_and_takes_every_floor_but_applies_the_default_liquidity_price_and_cap_rules()
    {
        var rows = Sector("1000", Enumerable.Repeat((int?)50, 15), "A").ToList();
        rows.Add(Row("UPC", "1000", 99, floor: "UPCOM"));                 // UPCOM tính (không áp sàn người dùng chọn)
        rows.Add(Row("PEN", "1000", 1, price: 4_000m));                   // giá dưới 5000: ngoài tập
        rows.Add(Row("SML", "1000", 1, capBn: 999m));                     // vốn hoá dưới 1000 tỷ: ngoài tập
        rows.Add(Row("ILQ", "1000", 1, vol: 1_000m));                     // thanh khoản dưới 5 tỷ: ngoài tập
        rows.Add(Row("NOV", "1000", 1, vol: null));                       // thiếu khối lượng: ngoài tập
        rows.Add(Row("LOW", "1000", 1, roe: 1m));                         // ROE thấp KHÔNG loại khỏi tập (chất lượng không áp)

        var s = SectorStrengthCalculator.Compute(rows);

        var sec = s.Find("1000")!;
        sec.N.Should().Be(17, "15 mã nền + UPCOM + mã ROE thấp");
        s.PopulationN.Should().Be(17);
    }

    [Fact]
    public void the_median_of_an_odd_count_is_the_middle_value_and_of_an_even_count_the_mean_of_the_two_middle_ones()
    {
        SectorStrengthCalculator.Median(new[] { 10, 90, 50 }).Should().Be(50m);
        SectorStrengthCalculator.Median(new[] { 50, 51 }).Should().Be(50.5m);
        SectorStrengthCalculator.Median(new[] { 1, 99, 40, 60 }).Should().Be(50m);
        SectorStrengthCalculator.Median(new[] { 30 }).Should().Be(30m);
    }

    [Fact]
    public void a_sector_with_fifteen_ranked_rows_is_conclusive_and_fourteen_is_not()
    {
        var s = SectorStrengthCalculator.Compute(Sector("1000", Enumerable.Repeat((int?)40, 15), "A").Concat(Sector("2000", Enumerable.Repeat((int?)40, 14), "B")).ToList());

        s.Find("1000")!.Conclusive.Should().BeTrue();
        s.Find("1000")!.MedianRs3m.Should().Be(40m);
        s.Find("2000")!.Conclusive.Should().BeFalse();
        s.Find("2000")!.MedianRs3m.Should().BeNull("ít mã thì không kết luận, không in một trung vị gây hiểu lầm");
        s.Find("2000")!.N.Should().Be(14);
    }

    [Fact]
    public void rows_without_rs3m_are_counted_but_stay_out_of_the_median_and_the_sample_size()
    {
        var ranks = Enumerable.Repeat((int?)30, 15).Concat(new int?[] { null, null }).ToList();

        var sec = SectorStrengthCalculator.Compute(Sector("1000", ranks, "A")).Find("1000")!;

        sec.N.Should().Be(15);
        sec.MissingTrend.Should().Be(2);
        sec.MedianRs3m.Should().Be(30m);
    }

    [Fact]
    public void the_population_median_is_over_all_ranked_rows_including_rows_without_a_sector()
    {
        var rows = Sector("1000", Enumerable.Repeat((int?)20, 15), "A").Concat(Sector("2000", Enumerable.Repeat((int?)80, 15), "B")).ToList();
        rows.Add(Row("NOS", null, 50));

        var s = SectorStrengthCalculator.Compute(rows);

        s.PopulationN.Should().Be(31);
        s.PopulationMedianRs3m.Should().Be(50m);
        s.Sectors.Select(x => x.Code).Should().Equal("1000", "2000");   // mã không có ngành không thành một dòng bảng
    }

    [Fact]
    public void the_table_is_ordered_by_code_never_by_strength()
    {
        var rows = Sector("2000", Enumerable.Repeat((int?)90, 15), "B").Concat(Sector("1000", Enumerable.Repeat((int?)10, 15), "A")).ToList();

        SectorStrengthCalculator.Compute(rows).Sectors.Select(x => x.Code).Should().Equal("1000", "2000");
    }

    [Fact]
    public void an_empty_population_has_no_median()
    {
        var s = SectorStrengthCalculator.Compute(new[] { Row("PEN", "1000", 50, price: 100m) });

        s.PopulationN.Should().Be(0);
        s.PopulationMedianRs3m.Should().BeNull();
        s.Sectors.Should().BeEmpty();
    }

    [Fact]
    public void the_sector_name_comes_from_the_verified_dictionary_and_is_null_otherwise()
    {
        var s = SectorStrengthCalculator.Compute(Sector("8301", Enumerable.Repeat((int?)50, 15), "A").Concat(Sector("1234", Enumerable.Repeat((int?)50, 15), "B")).ToList());

        s.Find("8301")!.Name.Should().Be("Ngân hàng");
        s.Find("1234")!.Name.Should().BeNull();
    }

    [Fact]
    public void the_population_thresholds_are_inclusive_at_exactly_5_billion_5000_dong_and_1000_billion_cap()
    {
        var rows = Sector("1000", Enumerable.Repeat((int?)50, 15), "A").ToList();
        rows.Add(Row("ADT", "1000", 50, price: 50_000m, vol: 100_000m));     // GTGD đúng 5 tỷ
        rows.Add(Row("PRC", "1000", 50, price: 5_000m, vol: 1_000_000m));    // giá đúng 5000
        rows.Add(Row("CAP", "1000", 50, capBn: 1_000m));                     // vốn hoá đúng 1000 tỷ

        SectorStrengthCalculator.Compute(rows).Find("1000")!.N.Should().Be(18);
    }

    [Fact]
    public void the_population_counts_rows_missing_the_trend_rank_without_ranking_them()
    {
        var rows = Sector("1000", Enumerable.Repeat((int?)50, 15), "A").ToList();
        rows.Add(Row("N01", "1000", null));
        rows.Add(Row("N02", "2000", null));

        var s = SectorStrengthCalculator.Compute(rows);

        s.PopulationN.Should().Be(15);
        s.PopulationMissingTrend.Should().Be(2);
    }

    [Fact]
    public void against_the_sector_fires_exactly_on_the_gap_edge()
    {
        // ngành 40, ngành kia 60 -> thị trường 50; 40 == 50 - 10 đúng biên, bất đẳng thức không chặt
        var (rows, ctx) = World(40, 60, 70);

        FlagsOf(rows, ctx, "CAN").Should().Contain(f => f.StartsWith("Ngược ngành"));
    }

    // ---------------- cờ "Ngược ngành"

    private static ScreenerContext Ctx(IEnumerable<ScreenerRow> rows, MarketContext? market = null)
    {
        var list = rows.ToList();
        return new ScreenerContext(market ?? Market("sideways"), SectorStrengthCalculator.Compute(list));
    }

    /// <summary>Ngành 1000 có 15 mã RS3T <paramref name="secRank"/> (trung vị ngành = secRank) cạnh ngành 2000 có 15 mã RS3T <paramref name="otherRank"/>; trung vị toàn thị trường là trung bình hai giá trị này.</summary>
    private static (List<ScreenerRow> Rows, ScreenerContext Ctx) World(int secRank, int otherRank, int candidateRank)
    {
        var rows = Sector("1000", Enumerable.Repeat((int?)secRank, 15), "A").Concat(Sector("2000", Enumerable.Repeat((int?)otherRank, 15), "B")).ToList();
        var ctx = Ctx(rows);                 // bảng tính trên hai ngành 15 mã trước khi thêm mã ứng viên, nên trung vị toàn thị trường đúng là trung bình hai mức
        rows.Add(Row("CAN", "1000", candidateRank));
        return (rows, ctx);
    }

    private static List<string> FlagsOf(IEnumerable<ScreenerRow> rows, ScreenerContext ctx, string symbol, ScreenerCriteria? c = null)
        => ScreenerRules.Evaluate(Snap(rows), (c ?? new ScreenerCriteria { MinRs3m = 1 }).Clamped(), ctx).Passed.Single(p => p.Symbol == symbol).Flags;

    [Fact]
    public void against_the_sector_fires_when_the_row_is_at_least_70_and_the_sector_median_is_at_least_10_below_the_population_median_and_states_the_numbers()
    {
        // ngành 30, ngành kia 70 -> trung vị toàn thị trường = 50; 30 <= 50 - 10 ngay trên biên
        var (rows, ctx) = World(30, 70, 70);

        var flags = FlagsOf(rows, ctx, "CAN");

        flags.Should().Contain("Ngược ngành: RS3T 70/99, trung vị ngành 30, trung vị toàn thị trường 50");
    }

    [Fact]
    public void asking_for_the_excluded_list_keeps_the_market_context_and_the_sector_table()
    {
        var (rows, ctx) = World(30, 70, 70);
        var adverse = new ScreenerContext(Market("nghich"), ctx.Sectors);

        var r = ScreenerRules.Evaluate(Snap(rows), new ScreenerCriteria { MinRs3m = 1, IncludeExcluded = true }.Clamped(), adverse);

        r.Excluded.Should().NotBeNull();
        r.MarketContext.Should().BeSameAs(adverse.Market);
        r.Sectors.Should().BeSameAs(adverse.Sectors);
    }

    [Fact]
    public void an_unverified_hose_row_gets_both_context_flags_like_a_passed_row()
    {
        var (rows, ctx) = World(30, 70, 70);
        var adverse = new ScreenerContext(Market("nghich"), ctx.Sectors);
        var snap = new ScreenerSnapshot { Rows = rows, AsOf = Now, Hose = null, HoseAsOf = null };

        var r = ScreenerRules.Evaluate(snap, new ScreenerCriteria { MinRs3m = 1 }.Clamped(), adverse);

        r.Passed.Should().BeEmpty();
        var flags = r.UnverifiedHose.Single(p => p.Symbol == "CAN").Flags;
        flags.Should().Contain(f => f.StartsWith("Ngược ngành: RS3T 70/99"));
        flags.Should().Contain("Mạnh khi thị trường nghịch: RS3T 70/99");
    }

    [Fact]
    public async Task the_sector_table_is_built_from_the_whole_snapshot_not_from_the_rows_that_pass_or_the_first_ten()
    {
        var rows = Sector("1000", Enumerable.Repeat((int?)40, 20), "A");
        var service = new Mock<IMarketScreenerService>();
        service.Setup(s => s.GetSnapshotAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Snap(rows));
        var market = new Mock<IMarketContextService>();
        market.Setup(m => m.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Market("sideways"));
        var handler = new ScreenStocksQueryHandler(service.Object, new Mock<IWatchlistRepository>().Object, market.Object);

        var result = await handler.Handle(new ScreenStocksQuery { MinRs3m = 99 }, CancellationToken.None);

        result.Passed.Should().BeEmpty("tiêu chí người dùng loại hết, bảng ngành vẫn tính trên cả tập");
        var sec = result.Sectors!.Find("1000")!;
        sec.N.Should().Be(20);
        sec.Conclusive.Should().BeTrue();
        sec.MedianRs3m.Should().Be(40m);
    }

    [Fact]
    public void against_the_sector_does_not_fire_just_above_the_gap_edge()
    {
        // ngành 41, ngành kia 59 -> thị trường 50; 41 > 40 nên chưa đủ lệch
        var (rows, ctx) = World(41, 59, 70);

        FlagsOf(rows, ctx, "CAN").Should().NotContain(f => f.StartsWith("Ngược ngành"));
    }

    [Fact]
    public void against_the_sector_needs_a_row_rank_of_at_least_70_so_69_does_not_fire()
    {
        var (rows, ctx) = World(30, 70, 69);

        FlagsOf(rows, ctx, "CAN").Should().NotContain(f => f.StartsWith("Ngược ngành"));
    }

    [Fact]
    public void against_the_sector_never_fires_for_a_sector_with_too_few_ranked_rows()
    {
        var rows = Sector("1000", Enumerable.Repeat((int?)10, 14), "A").Concat(Sector("2000", Enumerable.Repeat((int?)90, 30), "B")).ToList();
        var ctxFew = Ctx(rows);                // bảng ngành tính trước khi thêm mã ứng viên: ngành 1000 chỉ có 14 mã xếp hạng
        rows.Add(Row("CAN", "1000", 95));

        FlagsOf(rows, ctxFew, "CAN").Should().NotContain(f => f.StartsWith("Ngược ngành"), "ngành chỉ có 14 mã xếp hạng trong tập cố định: ít mã, không kết luận");
    }

    [Fact]
    public void against_the_sector_is_judged_against_the_population_median_not_against_a_fixed_50()
    {
        // thị trường nóng: ngành 60 trên mặt bằng 90 vẫn là ngành yếu tương đối (60 <= 90 - 10), dù trên 50
        var rows = Sector("1000", Enumerable.Repeat((int?)60, 15), "A").Concat(Sector("2000", Enumerable.Repeat((int?)95, 45), "B")).ToList();
        rows.Add(Row("CAN", "1000", 80));
        var ctx = Ctx(rows);

        FlagsOf(rows, ctx, "CAN").Should().Contain(f => f.StartsWith("Ngược ngành: RS3T 80/99, trung vị ngành 60"));
    }

    [Fact]
    public void the_flag_labels_but_never_excludes_the_row()
    {
        var (rows, ctx) = World(30, 70, 90);

        var result = ScreenerRules.Evaluate(Snap(rows), new ScreenerCriteria { MinRs3m = 1 }.Clamped(), ctx);

        result.Passed.Select(p => p.Symbol).Should().Contain("CAN");
    }

    [Fact]
    public void each_passed_row_carries_its_sector_median_and_sample_size()
    {
        var (rows, ctx) = World(30, 70, 70);

        var row = ScreenerRules.Evaluate(Snap(rows), new ScreenerCriteria { MinRs3m = 1 }.Clamped(), ctx).Passed.Single(p => p.Symbol == "CAN");

        row.SectorMedianRs3m.Should().Be(30m);
        row.SectorN.Should().Be(15);
    }

    [Fact]
    public void a_row_in_a_small_sector_shows_no_median()
    {
        var rows = Sector("2000", Enumerable.Repeat((int?)50, 5), "B");
        var ctx = Ctx(rows);

        var row = ScreenerRules.Evaluate(Snap(rows), new ScreenerCriteria { MinRs3m = 1 }.Clamped(), ctx).Passed[0];

        row.SectorMedianRs3m.Should().BeNull();
        row.SectorN.Should().Be(5);
    }

    // ---------------- cờ "Mạnh khi thị trường nghịch"

    [Fact]
    public void strong_in_an_adverse_market_fires_for_a_row_at_least_70_only_when_the_market_is_adverse()
    {
        var rows = new List<ScreenerRow> { Row("AAA", rs3m: 70), Row("BBB", rs3m: 69) };

        var adverse = ScreenerRules.Evaluate(Snap(rows), new ScreenerCriteria { MinRs3m = 1 }.Clamped(), Ctx(rows, Market("nghich")));
        adverse.Passed.Single(p => p.Symbol == "AAA").Flags.Should().Contain("Mạnh khi thị trường nghịch: RS3T 70/99");
        adverse.Passed.Single(p => p.Symbol == "BBB").Flags.Should().NotContain(f => f.StartsWith("Mạnh khi"));

        foreach (var state in new[] { "thuan", "sideways" })
            ScreenerRules.Evaluate(Snap(rows), new ScreenerCriteria { MinRs3m = 1 }.Clamped(), Ctx(rows, Market(state)))
                .Passed.Single(p => p.Symbol == "AAA").Flags.Should().NotContain(f => f.StartsWith("Mạnh khi"));
    }

    [Fact]
    public void an_unavailable_market_never_produces_the_adverse_flag()
    {
        var rows = new List<ScreenerRow> { Row("AAA", rs3m: 95) };

        ScreenerRules.Evaluate(Snap(rows), new ScreenerCriteria().Clamped(), Ctx(rows, Market("nghich", available: false)))
            .Passed[0].Flags.Should().NotContain(f => f.StartsWith("Mạnh khi"));
    }

    [Fact]
    public void without_a_context_there_are_no_context_flags_and_the_result_has_no_context()
    {
        var rows = new List<ScreenerRow> { Row("AAA", rs3m: 95) };

        var r = ScreenerRules.Evaluate(Snap(rows), new ScreenerCriteria().Clamped());

        r.Passed[0].Flags.Should().BeEmpty();
        r.MarketContext.Should().BeNull();
        r.Sectors.Should().BeNull();
        r.Passed[0].SectorMedianRs3m.Should().BeNull();
    }

    [Fact]
    public void the_existing_volatility_flags_still_work_next_to_the_context_flags()
    {
        var rows = new List<ScreenerRow> { new("HOT", "HOSE", "8000", 3_000m, 50_000m, 1_000_000m, 50_000m, 12m, 1.5m, 18m, 8m, 500m, 96, 80, 55, 1.1m) };

        var flags = ScreenerRules.Evaluate(Snap(rows), new ScreenerCriteria().Clamped(), Ctx(rows, Market("nghich"))).Passed[0].Flags;

        flags.Should().Contain("RS1T 96/99, vốn hoá nhỏ").And.Contain("Mạnh khi thị trường nghịch: RS3T 80/99");
    }

    // ---------------- kết quả mang bối cảnh; bộ lọc không đổi

    [Fact]
    public void the_result_carries_the_context_and_the_sector_table_and_the_disclaimer_gains_the_context_sentence()
    {
        var rows = Sector("1000", Enumerable.Repeat((int?)50, 15), "A");
        var ctx = Ctx(rows, Market("nghich"));

        var r = ScreenerRules.Evaluate(Snap(rows), new ScreenerCriteria().Clamped(), ctx);

        r.MarketContext!.State.Should().Be("nghich");
        r.Sectors!.Sectors.Should().ContainSingle();
        r.Disclaimer.Should().Contain("Bối cảnh và cờ bối cảnh dựa trên quy tắc cố định và xếp hạng tương đối, không phải dự báo.");
    }

    [Fact]
    public void the_context_never_changes_which_rows_pass()
    {
        var rows = Sector("1000", Enumerable.Repeat((int?)60, 15), "A").Concat(Sector("2000", Enumerable.Repeat((int?)95, 30), "B")).ToList();

        var without = ScreenerRules.Evaluate(Snap(rows), new ScreenerCriteria().Clamped());
        var with = ScreenerRules.Evaluate(Snap(rows), new ScreenerCriteria().Clamped(), Ctx(rows, Market("nghich")));

        with.Passed.Select(p => p.Symbol).Should().Equal(without.Passed.Select(p => p.Symbol));
        with.ExcludedCounts.Should().Equal(without.ExcludedCounts);
    }

    [Fact]
    public void the_sector_table_does_not_move_when_the_user_changes_criteria()
    {
        var rows = Sector("1000", Enumerable.Repeat((int?)60, 15), "A").Concat(Sector("2000", Enumerable.Repeat((int?)40, 15), "B")).ToList();
        var ctx = Ctx(rows);

        var a = ScreenerRules.Evaluate(Snap(rows), new ScreenerCriteria { MinRs3m = 99, MinRoe = 90 }.Clamped(), ctx);
        var b = ScreenerRules.Evaluate(Snap(rows), new ScreenerCriteria { MinRs3m = 1 }.Clamped(), ctx);

        a.Sectors.Should().BeSameAs(b.Sectors);
    }

    // ---------------- trình xử lý

    private static (ScreenStocksQueryHandler Handler, Mock<IMarketContextService> Context) Build(ScreenerSnapshot snapshot, MarketContext? market = null)
    {
        var service = new Mock<IMarketScreenerService>();
        service.Setup(s => s.GetSnapshotAsync(It.IsAny<CancellationToken>())).ReturnsAsync(snapshot);
        var ctx = new Mock<IMarketContextService>();
        ctx.Setup(c => c.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync(market ?? Market("nghich"));
        return (new ScreenStocksQueryHandler(service.Object, new Mock<IWatchlistRepository>().Object, ctx.Object), ctx);
    }

    [Fact]
    public async Task the_handler_attaches_the_market_context_and_the_sector_table()
    {
        var (handler, ctx) = Build(Snap(Sector("1000", Enumerable.Repeat((int?)70, 15), "A")));

        var r = await handler.Handle(new ScreenStocksQuery(), default);

        r.MarketContext!.State.Should().Be("nghich");
        r.Sectors!.Sectors.Should().ContainSingle(s => s.Code == "1000");
        r.Passed.Should().OnlyContain(p => p.Flags.Any(f => f.StartsWith("Mạnh khi thị trường nghịch")));
        ctx.Verify(c => c.GetAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task the_handler_does_not_look_for_the_index_when_the_screener_data_is_unavailable()
    {
        var (handler, ctx) = Build(new ScreenerSnapshot { UnavailableReason = "Không lấy được dữ liệu sàng lọc từ nguồn" });

        var r = await handler.Handle(new ScreenStocksQuery(), default);

        r.Status.Should().Be("unavailable");
        r.MarketContext.Should().BeNull();
        ctx.Verify(c => c.GetAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task an_unavailable_index_leaves_the_list_unchanged_and_says_so()
    {
        var rows = Sector("1000", Enumerable.Repeat((int?)70, 15), "A");
        var (handler, _) = Build(Snap(rows), MarketContext.Unavailable("stale"));

        var r = await handler.Handle(new ScreenStocksQuery(), default);

        r.Passed.Should().HaveCount(15);
        r.MarketContext!.Available.Should().BeFalse();
        r.MarketContext.UnavailableReason.Should().Be("Chưa có dữ liệu VN-Index");
        r.Passed.Should().OnlyContain(p => !p.Flags.Any(f => f.StartsWith("Mạnh khi")));
    }

    [Fact]
    public void the_context_types_expose_no_score_or_verdict_field()
    {
        var names = typeof(MarketContext).GetProperties().Select(p => p.Name)
            .Concat(typeof(SectorStrengthRow).GetProperties().Select(p => p.Name))
            .Concat(typeof(SectorStrengthSummary).GetProperties().Select(p => p.Name));

        names.Should().NotContain(n => n.Contains("Score", StringComparison.OrdinalIgnoreCase) || n.Contains("Rank", StringComparison.OrdinalIgnoreCase)
            || n.Contains("Signal", StringComparison.OrdinalIgnoreCase) || n.Contains("Verdict", StringComparison.OrdinalIgnoreCase) || n.Contains("Predict", StringComparison.OrdinalIgnoreCase));
    }
}
