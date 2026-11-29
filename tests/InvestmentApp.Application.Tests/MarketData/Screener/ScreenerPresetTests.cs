using FluentAssertions;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Queries.ScreenStocks;
using InvestmentApp.Application.MarketData.Screener;
using Moq;
using Xunit;

namespace InvestmentApp.Application.Tests.MarketData.Screener;

/// <summary>
/// Chế độ "Thị trường giảm: săn hàng chất lượng giá rẻ" (FIFO #26 PR-B): giữ tầng 1 (kể cả HOSE đóng khi thiếu danh sách) và tầng 2, bỏ tầng 3 bằng cờ tường minh (không phải MinRs3m = 0),
/// thêm "P/E thấp hơn trung vị ngành" (trung vị trên TẬP CỐ ĐỊNH, P/E &gt; 0, từ 15 mã) với lý do loại riêng, và không tính tradeoff.
/// </summary>
public class ScreenerPresetTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 3, 0, 0, TimeSpan.Zero);

    private const string DownturnKey = "P/E không thấp hơn trung vị ngành";
    private const string TooFewKey = "Chưa đủ mã để so P/E";
    private const string InvalidPeKey = "P/E không hợp lệ để so ngành";

    private static ScreenerRow Row(string symbol, string? icb = "1000", decimal? pe = 10m, int? rs3m = 70, string floor = "HOSE",
        decimal capBn = 20_000m, decimal price = 50_000m, decimal? vol = 1_000_000m, decimal? roe = 18m, decimal? profit = 500m)
        => new(symbol, floor, icb, capBn, price, vol, price, pe, 1.5m, roe, 8m, profit, 60, rs3m, 55, 1.1m);

    /// <summary>Một ngành có đúng mỗi mã một P/E trong <paramref name="pes"/>; mã nền có P/E đã cho, trung vị tính từ chính danh sách này.</summary>
    private static List<ScreenerRow> Sector(string icb, IEnumerable<decimal?> pes, string prefix, int? rs3m = 30)
        => pes.Select((p, i) => Row($"{prefix}{i:00}", icb, p, rs3m)).ToList();

    private static IEnumerable<decimal?> Pes(int n, decimal start = 5m) => Enumerable.Range(0, n).Select(i => (decimal?)(start + i));   // 15 mã: 5..19, trung vị 12

    private static ScreenerSnapshot Snap(IEnumerable<ScreenerRow> rows, bool hose = true) => new()
    {
        Rows = rows.ToList(), AsOf = Now, Hose = hose ? new HoseLists(Array.Empty<HoseStatusEntry>(), Array.Empty<HoseDelisting>()) : null, HoseAsOf = hose ? Now : null
    };

    private static ScreenerCriteria Preset()
        => new ScreenerCriteria { SkipTrendLayer = true, BelowSectorPe = true, Preset = ScreenerCriteria.PresetDownturnValue, IncludeExcluded = true }.Clamped();

    private static ScreenerResult Run(IEnumerable<ScreenerRow> rows, ScreenerCriteria? c = null, bool hose = true)
        => ScreenerRules.Evaluate(Snap(rows, hose), c ?? Preset());

    private static string ReasonOf(ScreenerResult r, string symbol) => r.Excluded!.Single(e => e.Symbol == symbol).Reason;

    // ---------------- tầng 3 bị bỏ bằng cờ tường minh

    [Fact]
    public void the_trend_layer_is_skipped_by_an_explicit_flag_so_a_weak_or_unranked_row_passes()
    {
        var rows = Sector("1000", Pes(15), "BASE", rs3m: 5).Append(Row("LOW", pe: 6m, rs3m: 5)).Append(Row("NONE", pe: 6m, rs3m: null)).ToList();

        var r = Run(rows);

        r.Passed.Select(p => p.Symbol).Should().Contain(new[] { "LOW", "NONE" });
    }

    [Fact]
    public void without_the_flag_the_trend_layer_still_excludes_a_weak_row_and_the_default_floor_is_untouched()
    {
        var rows = Sector("1000", Pes(15), "BASE", rs3m: 70).Append(Row("LOW", pe: 6m, rs3m: 5)).ToList();
        var defaults = new ScreenerCriteria { IncludeExcluded = true }.Clamped();

        var r = Run(rows, defaults);

        r.Excluded!.Should().Contain(e => e.Symbol == "LOW");
        defaults.MinRs3m.Should().Be(50);
        defaults.SkipTrendLayer.Should().BeFalse();
        defaults.BelowSectorPe.Should().BeFalse();
        r.Preset.Should().BeNull();
        r.PresetNote.Should().BeNull();
    }

    [Fact]
    public void the_preset_never_lowers_min_rs3m_to_zero_the_clamp_stays_at_1()
    {
        new ScreenerCriteria { MinRs3m = 0 }.Clamped().MinRs3m.Should().Be(1);
        Preset().MinRs3m.Should().Be(50, "bỏ tầng bằng cờ, không đổi ngưỡng");
    }

    // ---------------- tầng 1 và 2 vẫn áp dụng

    [Fact]
    public void layer_one_still_excludes_illiquid_cheap_priced_and_small_cap_rows_in_the_preset()
    {
        var rows = Sector("1000", Pes(15), "BASE").Concat(new[]
        {
            Row("ILQ", pe: 6m, vol: 1_000m), Row("PEN", pe: 6m, price: 4_000m), Row("SML", pe: 6m, capBn: 900m),
        }).ToList();

        var r = Run(rows);

        r.Passed.Select(p => p.Symbol).Should().NotContain(new[] { "ILQ", "PEN", "SML" });
        r.Excluded!.Select(e => e.Symbol).Should().Contain(new[] { "ILQ", "PEN", "SML" });
    }

    [Fact]
    public void hose_stays_fail_closed_in_the_preset_when_the_hose_lists_are_missing()
    {
        var rows = Sector("1000", Pes(15), "BASE").Append(Row("CHEAP", pe: 6m)).ToList();

        var r = Run(rows, hose: false);

        r.Passed.Should().BeEmpty();
        r.UnverifiedHose.Select(p => p.Symbol).Should().Contain("CHEAP", "mã HOSE rẻ nhưng chưa kiểm được danh sách: KHÔNG coi là đạt");
    }

    [Fact]
    public void a_hose_special_status_still_excludes_in_the_preset()
    {
        var hose = new HoseLists(new[] { new HoseStatusEntry("CHEAP", "CK thuộc diện bị cảnh báo", "Vốn chủ âm", null) }, Array.Empty<HoseDelisting>());
        var rows = Sector("1000", Pes(15), "BASE").Append(Row("CHEAP", pe: 6m)).ToList();

        var r = ScreenerRules.Evaluate(new ScreenerSnapshot { Rows = rows, AsOf = Now, Hose = hose, HoseAsOf = Now }, Preset());

        r.Passed.Select(p => p.Symbol).Should().NotContain("CHEAP");
        ReasonOf(r, "CHEAP").Should().StartWith("CK thuộc diện bị cảnh báo");
    }

    [Fact]
    public void layer_two_still_applies_in_the_preset_low_roe_and_non_positive_profit_are_excluded()
    {
        var rows = Sector("1000", Pes(15), "BASE").Concat(new[] { Row("ROE", pe: 6m, roe: 3m), Row("LOSS", pe: 6m, profit: -5m) }).ToList();

        var r = Run(rows);

        r.Passed.Select(p => p.Symbol).Should().NotContain(new[] { "ROE", "LOSS" });
        ReasonOf(r, "ROE").Should().Contain("ROE");
        ReasonOf(r, "LOSS").Should().Contain("Lợi nhuận");
    }

    // ---------------- P/E thấp hơn trung vị ngành: chặt, theo tập cố định

    [Fact]
    public void a_row_with_pe_strictly_below_the_sector_median_passes_and_one_equal_or_above_does_not()
    {
        var rows = Sector("1000", Pes(15), "BASE");            // BASE00 = 5 ... BASE14 = 19, trung vị 12

        var r = Run(rows);

        r.Passed.Select(p => p.Symbol).Should().Equal("BASE00", "BASE01", "BASE02", "BASE03", "BASE04", "BASE05", "BASE06");   // 5..11 < 12
        r.Excluded!.Where(e => e.Symbol == "BASE07").Should().ContainSingle().Which.Reason.Should().Contain("12").And.Contain("trung vị");
        r.ExcludedCounts[DownturnKey].Should().Be(8, "12 (đúng trung vị) và 13..19");
    }

    [Fact]
    public void the_median_of_an_even_count_is_the_mean_of_the_two_middle_values()
    {
        var pes = Enumerable.Range(0, 16).Select(i => (decimal?)(5 + i)).ToList();   // 5..20 → trung vị (12 + 13) / 2 = 12,5
        var rows = Sector("1000", pes, "EVN");

        var r = Run(rows);

        r.Passed.Select(p => p.Symbol).Should().Contain("EVN07", "P/E 12 < 12,5");
        r.Excluded!.Select(e => e.Symbol).Should().Contain("EVN08", "P/E 13 > 12,5");
        r.Passed[0].SectorMedianPe.Should().Be(12.5m);
        r.Passed[0].SectorPeN.Should().Be(16);
    }

    [Fact]
    public void a_sector_with_fewer_than_fifteen_positive_pe_rows_says_not_enough_rows_and_nothing_passes_as_cheap()
    {
        var rows = Sector("2000", Pes(14), "FEW");

        var r = Run(rows);

        r.Passed.Should().BeEmpty();
        r.ExcludedCounts.Should().ContainKey(TooFewKey).WhoseValue.Should().Be(14);
        ReasonOf(r, "FEW00").Should().Contain("Chưa đủ mã để so P/E").And.Contain("14").And.Contain("15");
    }

    [Fact]
    public void exactly_fifteen_positive_pe_rows_is_enough()
    {
        var r = Run(Sector("2000", Pes(15), "FIF"));

        r.ExcludedCounts.Should().NotContainKey(TooFewKey);
        r.Passed.Should().NotBeEmpty();
    }

    [Fact]
    public void only_rows_with_a_positive_pe_count_toward_the_median_and_the_sample_size()
    {
        var pes = Pes(15).Concat(new decimal?[] { null, 0m, -8m, -50m }).ToList();   // bốn mã P/E vắng, 0 và âm không vào tập
        var rows = Sector("1000", pes, "MIX");

        var r = Run(rows);

        r.Passed.Should().OnlyContain(p => p.SectorPeN == 15 && p.SectorMedianPe == 12m);
    }

    [Fact]
    public void a_row_with_a_missing_zero_or_negative_pe_is_excluded_under_its_own_reason_never_treated_as_cheap()
    {
        var rows = Sector("1000", Pes(15), "BASE").Concat(new[] { Row("NUL", pe: null), Row("ZER", pe: 0m), Row("NEG", pe: -3m) }).ToList();

        var r = Run(rows);

        r.Passed.Select(p => p.Symbol).Should().NotContain(new[] { "NUL", "ZER", "NEG" });
        r.ExcludedCounts[InvalidPeKey].Should().Be(3);
        ReasonOf(r, "NEG").Should().Contain("P/E").And.Contain("so ngành");
    }

    [Fact]
    public void the_sector_median_is_taken_over_the_fixed_population_not_over_the_users_criteria()
    {
        // 15 mã nền (P/E 5..19) + mã UPCOM P/E 1 (sàn người dùng không chọn) + mã ROE thấp P/E 1 (tầng chất lượng không áp lên tập cố định): cả hai VÀO tập → 17 mã
        var rows = Sector("1000", Pes(15), "BASE").Concat(new[] { Row("UPC", pe: 1m, floor: "UPCOM"), Row("LOQ", pe: 1m, roe: 1m) }).ToList();

        var loose = Run(rows);
        var strict = Run(rows, new ScreenerCriteria { SkipTrendLayer = true, BelowSectorPe = true, Preset = ScreenerCriteria.PresetDownturnValue, MinRoe = 30m, IncludeExcluded = true }.Clamped());

        loose.Passed.Where(p => p.Symbol.StartsWith("BASE")).Should().OnlyContain(p => p.SectorPeN == 17);
        loose.Passed.First(p => p.Symbol.StartsWith("BASE")).SectorMedianPe.Should().Be(11m, "5..19 cộng hai mã P/E 1: 17 mã, mã giữa thứ 9 = 11");
        strict.Excluded!.Should().Contain(e => e.Symbol == "BASE00", "ROE tối thiểu 30 loại hết, nhưng trung vị không đổi theo tiêu chí");
    }

    [Fact]
    public void the_population_still_applies_the_default_liquidity_price_and_cap_rules_so_penny_rows_do_not_move_the_median()
    {
        var rows = Sector("1000", Pes(15), "BASE").Concat(new[] { Row("PEN", pe: 1m, price: 4_000m), Row("ILQ", pe: 1m, vol: 1_000m), Row("SML", pe: 1m, capBn: 900m) }).ToList();

        var r = Run(rows);

        r.Passed.First(p => p.Symbol.StartsWith("BASE")).SectorPeN.Should().Be(15);
        r.Passed.First(p => p.Symbol.StartsWith("BASE")).SectorMedianPe.Should().Be(12m);
    }

    [Fact]
    public void a_bank_sector_follows_the_same_rule_with_the_value_shown()
    {
        var rows = Sector("8301", Pes(15), "BNK");

        var r = Run(rows);

        r.Passed.Should().NotBeEmpty();
        r.Passed[0].Sector.Should().Be("8301");
        r.Passed[0].SectorMedianPe.Should().Be(12m);
        r.Passed[0].Pe.Should().BeLessThan(12m);

        var fewBanks = Run(Sector("8301", Pes(14), "FBK"));
        fewBanks.Passed.Should().BeEmpty();
        fewBanks.ExcludedCounts.Should().ContainKey(TooFewKey);
    }

    [Fact]
    public void a_row_without_a_sector_code_cannot_be_compared_and_is_not_cheap()
    {
        var rows = Sector("1000", Pes(15), "BASE").Append(Row("NOS", icb: null, pe: 1m)).ToList();

        var r = Run(rows);

        r.Passed.Select(p => p.Symbol).Should().NotContain("NOS");
        ReasonOf(r, "NOS").Should().Contain("Chưa đủ mã để so P/E");
    }

    [Fact]
    public void a_passed_row_states_the_pe_against_the_median_in_its_reasons_and_the_result_carries_the_pinned_copy()
    {
        var r = Run(Sector("1000", Pes(15), "BASE"));

        r.Passed[0].Reasons.Should().Contain(x => x.Contains("P/E 5") && x.Contains("thấp hơn trung vị ngành 12") && x.Contains("15 mã"));
        r.Preset.Should().Be("downturn-value");
        r.PresetNote.Should().Be("Rẻ có thể rẻ hơn nữa. Đây là danh sách theo dõi, không phải tín hiệu mua.");
    }

    [Fact]
    public void the_new_exclusion_reasons_are_their_own_category_apart_from_quality_so_tradeoff_is_not_computed_in_the_preset()
    {
        var rows = Sector("1000", Pes(15), "BASE").Append(Row("ROE", pe: 6m, roe: 3m)).ToList();

        var r = Run(rows);

        r.TradeoffCount.Should().BeNull("chế độ này bỏ tầng xu hướng nên không có 'loại vì định giá nhưng xu hướng tốt'");
        r.Notes.Should().Contain(n => n.Contains("không tính") && n.Contains("tầng xu hướng"));
    }

    [Fact]
    public void a_pe_versus_sector_exclusion_is_not_a_quality_exclusion_so_it_never_inflates_the_tradeoff_count()
    {
        // BelowSectorPe một mình (tầng xu hướng vẫn áp dụng): mã đạt xu hướng, chỉ bị loại vì P/E ngành, không phải vì chất lượng
        var rows = Sector("1000", Pes(15), "BASE", rs3m: 70).Concat(new[] { Row("FEW1", icb: "2000", pe: 6m, rs3m: 70) }).ToList();
        var c = new ScreenerCriteria { BelowSectorPe = true }.Clamped();

        var r = ScreenerRules.Evaluate(Snap(rows), c);

        r.Passed.Select(p => p.Symbol).Should().NotContain("FEW1", "ngành 2000 chỉ có 1 mã");
        r.TradeoffCount.Should().Be(0, "lý do thuộc nhóm giá trị, không phải nhóm chất lượng");
    }

    [Fact]
    public void the_default_mode_still_counts_tradeoff_as_a_number_and_adds_no_preset_note()
    {
        var rows = new[] { Row("Q1", roe: 3m), Row("OK") };

        var r = ScreenerRules.Evaluate(Snap(rows), new ScreenerCriteria().Clamped());

        r.TradeoffCount.Should().Be(1);
        r.Notes.Should().NotContain(n => n.Contains("tầng xu hướng"));
        r.Passed.Single().SectorMedianPe.Should().BeNull();
        r.Passed.Single().SectorPeN.Should().BeNull();
    }

    [Fact]
    public void the_preset_list_is_alphabetical_with_no_score_or_rank()
    {
        var rows = Sector("1000", Pes(15), "BASE").AsEnumerable().Reverse().ToList();

        var r = Run(rows);

        r.Passed.Select(p => p.Symbol).Should().BeInAscendingOrder(StringComparer.Ordinal);
        typeof(ScreenerPassedRow).GetProperties().Select(p => p.Name.ToLowerInvariant()).Should().NotContain(n => n.Contains("score") || n.Contains("rank"));
    }

    [Fact]
    public void the_lookup_explains_a_preset_exclusion()
    {
        var c = new ScreenerCriteria { SkipTrendLayer = true, BelowSectorPe = true, Preset = ScreenerCriteria.PresetDownturnValue, LookupSymbol = "BASE10" }.Clamped();

        var r = ScreenerRules.Evaluate(Snap(Sector("1000", Pes(15), "BASE")), c);

        r.Lookup!.State.Should().Be("excluded");
        r.Lookup.Reason.Should().Contain("trung vị");
    }

    [Fact]
    public void the_market_context_flags_still_work_in_the_preset()
    {
        var rows = Sector("1000", Pes(15), "BASE", rs3m: 75);
        var ctx = new ScreenerContext(new MarketContext { Available = true, State = MarketContext.StateAdverse, StateLabel = "nghịch" }, SectorStrengthCalculator.Compute(rows));

        var r = ScreenerRules.Evaluate(Snap(rows), Preset(), ctx);

        r.Passed.Should().NotBeEmpty();
        r.Passed[0].Flags.Should().Contain(f => f.StartsWith("Mạnh khi thị trường nghịch: RS3T 75/99"));
    }

    // ---------------- query: preset được kiểm TRƯỚC khi chạm nguồn

    private static (ScreenStocksQueryHandler Handler, Mock<IMarketScreenerService> Service) Build(params ScreenerRow[] rows)
    {
        var service = new Mock<IMarketScreenerService>();
        service.Setup(s => s.GetSnapshotAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Snap(rows));
        var market = new Mock<IMarketContextService>();
        market.Setup(m => m.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync(MarketContext.Unavailable("no-data"));
        return (new ScreenStocksQueryHandler(service.Object, new Mock<IWatchlistRepository>().Object, market.Object), service);
    }

    [Theory]
    [InlineData("nope")]
    [InlineData("downturn")]
    [InlineData("downturn-value ")]
    public async Task an_unknown_preset_is_rejected_before_the_source_is_touched(string preset)
    {
        var (handler, service) = Build(Row("AAA"));

        var act = async () => await handler.Handle(new ScreenStocksQuery { Preset = preset }, CancellationToken.None);

        (await act.Should().ThrowAsync<ArgumentException>()).WithMessage("*preset*");
        service.Verify(s => s.GetSnapshotAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("default")]
    [InlineData("DEFAULT")]
    public async Task null_and_default_mean_the_unchanged_criteria(string? preset)
    {
        var (handler, _) = Build(Row("AAA", rs3m: 10));

        var r = await handler.Handle(new ScreenStocksQuery { Preset = preset }, CancellationToken.None);

        r.Passed.Should().BeEmpty("tầng xu hướng vẫn áp dụng");
        r.Preset.Should().BeNull();
    }

    [Theory]
    [InlineData("downturn-value")]
    [InlineData("DOWNTURN-VALUE")]
    public async Task downturn_value_applies_the_preset_criteria_from_the_handler(string preset)
    {
        var rows = Sector("1000", Pes(15), "BASE", rs3m: 10).ToArray();   // RS3T 10: tầng xu hướng mặc định sẽ loại hết
        var (handler, _) = Build(rows);

        var r = await handler.Handle(new ScreenStocksQuery { Preset = preset, MinRs3m = 90 }, CancellationToken.None);

        r.Preset.Should().Be("downturn-value");
        r.Passed.Select(p => p.Symbol).Should().Contain("BASE00", "tầng xu hướng bị bỏ (minRs3m bị bỏ qua)");
        r.Passed.Select(p => p.Symbol).Should().NotContain("BASE14", "P/E 19 không thấp hơn trung vị 12");
    }
}
