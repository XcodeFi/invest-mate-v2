using System.Text.RegularExpressions;
using FluentAssertions;
using InvestmentApp.Application.MarketData.Screener;
using InvestmentApp.Application.MarketData.Valuation;

namespace InvestmentApp.Application.Tests.MarketData.Valuation;

public class ValuationSummaryTests
{
    // Từ cấm: lời khuyên, phán xét, và từ nối nguyên nhân (ngôn từ dựng câu chuyện). Khoá bằng grep trên MỌI chữ sinh ra.
    private static readonly Regex Banned = new(
        @"\b(mua|bán|nên|khuyến nghị|rẻ|đắt|dù|đi kèm|đổi lại|vì vậy|do đó|bởi vì|hấp dẫn|tốt|xấu|an toàn|rủi ro|cơ hội|đáng)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static ScreenerRow R(string sym, string group, decimal? pe, decimal? pb, decimal? roe, decimal cap = 1000m)
        => new(sym, "HOSE", group, cap, 20_000m, 1_000_000m, 20_000m, pe, pb, roe, 5m, 100m, 50, 50, 50, 1m);

    private static List<ScreenerRow> Universe(string group, int n, Func<int, decimal?> pe, Func<int, decimal?> pb, Func<int, decimal?> roe)
        => Enumerable.Range(0, n).Select(i => R($"{group}-{i}", group, pe(i), pb(i), roe(i), 100 + i)).ToList();

    private static IEnumerable<ScreenerRow> Samples()
    {
        var all = new List<ScreenerRow>();
        foreach (var g in new[] { "2000", "8301", "8000" })
        {
            all.AddRange(Universe(g, 8, i => 5m + i, i => 1m + i * 0.1m, i => 8m + i));
            all.Add(R($"{g}-LOSS", g, -3m, 1m, 5m));
            all.Add(R($"{g}-ZERO", g, 0m, 0m, 0m));
            all.Add(R($"{g}-BIG", g, 400m, -1m, 3m));
        }
        all.Add(R("TINY", "6000", 5m, 1m, 5m));
        all.Add(R("NOGROUP", "", 5m, 1m, 5m));
        return all;
    }

    private static IEnumerable<IncomeGrowthResult> Growths()
    {
        var opt = new ValuationOptions();
        yield return new IncomeGrowthResult();
        foreach (var (cur, bas) in new (decimal?, decimal?)[] { (14m, 10m), (40m, 10m), (-5m, 10m), (10m, -5m), (10m, 0.2m), (null, 10m), (10m, null), (200m, 10m) })
            yield return new IncomeGrowthResult
            {
                LatestQuarter = "Q2/2026",
                NetProfitFourQuarters = IncomeGrowth.Change(cur, bas, opt),
                NetProfitQuarterYoY = IncomeGrowth.Change(cur, bas, opt),
                RevenueFourQuarters = IncomeGrowth.Change(cur, bas, opt),
                RevenueQuarterYoY = IncomeGrowth.Change(cur, bas, opt)
            };
    }

    [Fact]
    public void No_generated_text_across_every_industry_and_growth_combination_contains_a_banned_word()
    {
        var universe = Samples().ToList();
        var comparisons = IndustryComparer.CompareAll(universe);
        var texts = new List<string> { ValuationPicture.GranularityNote };

        foreach (var c in comparisons.Values)
            foreach (var g in Growths())
            {
                var p = ValuationSummary.Build("X", c, g, DateTime.UtcNow);
                texts.Add(p.Summary);
                texts.AddRange(p.Facts);
                texts.AddRange(p.Notes);
            }
        foreach (var key in new[] { "pe4q", "pb4q", "roe", "marketCap" }) texts.Add(ValuationSummary.Label(key));

        texts.Should().NotBeEmpty();
        foreach (var t in texts.Distinct())
            Banned.IsMatch(t).Should().BeFalse($"câu \"{t}\" chứa từ cấm");
    }

    [Fact]
    public void The_banned_word_scan_really_catches_the_words()
    {
        foreach (var bad in new[] { "nên mua", "rẻ đi kèm chất lượng", "đổi lại tăng trưởng", "Khuyến nghị", "khá hấp dẫn", "đắt hơn ngành" })
            Banned.IsMatch(bad).Should().BeTrue(bad);
    }

    [Fact]
    public void Summary_states_percentile_group_size_and_data_quarter_as_facts()
    {
        var u = Universe("2000", 5, i => 5m + i, i => 1m + i, i => 10m + i);
        var c = IndustryComparer.CompareAll(u)["2000-0"];
        var g = new IncomeGrowthResult
        {
            LatestQuarter = "Q2/2026",
            NetProfitFourQuarters = IncomeGrowth.Change(14m, 10m, new ValuationOptions()),
            NetProfitQuarterYoY = IncomeGrowth.Change(12m, 10m, new ValuationOptions()),
            RevenueFourQuarters = IncomeGrowth.Change(100m, 100m, new ValuationOptions())
        };

        var p = ValuationSummary.Build("A", c, g);

        p.Facts.Should().Contain("P/E 4 quý ở P10 nhóm ngành cấp 1 (n=5)");
        p.Facts.Should().Contain("LNST 4 quý +40% so với 4 quý trước");
        p.Facts.Should().Contain("LNST Q2/2026 +20% so với cùng quý năm trước");
        p.Facts.Should().Contain("Số liệu LNST và doanh thu đến Q2/2026");
        p.Summary.Should().Contain(" · ");
        p.IncomeDataThrough.Should().Be("Q2/2026");
    }

    [Fact]
    public void Finance_groups_lead_with_pb_and_other_groups_lead_with_pe()
    {
        var bank = IndustryComparer.CompareAll(Universe("8301", 6, i => 5m + i, i => 1m + i, i => 10m + i))["8301-0"];
        var tech = IndustryComparer.CompareAll(Universe("9000", 6, i => 5m + i, i => 1m + i, i => 10m + i))["9000-0"];

        ValuationSummary.Build("B", bank, new IncomeGrowthResult()).Facts[0].Should().StartWith("P/B");
        ValuationSummary.Build("T", tech, new IncomeGrowthResult()).Facts[0].Should().StartWith("P/E 4 quý");
    }

    [Fact]
    public void A_loss_maker_pe_is_not_applicable_and_a_zero_pe_is_no_data_distinct_texts()
    {
        var u = Universe("2000", 6, i => 5m + i, i => 1m + i, i => 10m + i);
        u.Add(R("LOSS", "2000", -2m, 1m, 3m));
        u.Add(R("ZERO", "2000", 0m, 1m, 3m));
        var all = IndustryComparer.CompareAll(u);

        ValuationSummary.Build("L", all["LOSS"], new IncomeGrowthResult()).Facts.Should().Contain("P/E 4 quý không áp dụng (lỗ hoặc vốn chủ âm)");
        ValuationSummary.Build("Z", all["ZERO"], new IncomeGrowthResult()).Facts.Should().Contain("P/E 4 quý chưa có dữ liệu");
    }

    [Fact]
    public void A_tiny_group_says_too_few_peers_with_the_count_and_never_a_percentile()
    {
        var c = IndustryComparer.CompareAll(Universe("6000", 3, i => 5m + i, i => 1m + i, i => 10m + i))["6000-0"];

        var p = ValuationSummary.Build("S", c, new IncomeGrowthResult());

        p.Facts.Should().Contain("P/E 4 quý: nhóm ngành quá ít mã để so (n=3)");
        p.Summary.Should().NotContain(" ở P");
    }

    [Fact]
    public void Growth_over_a_negative_base_is_not_comparable_and_shows_the_absolute_change()
    {
        var g = new IncomeGrowthResult { LatestQuarter = "Q2/2026", NetProfitFourQuarters = IncomeGrowth.Change(10m, -5m, new ValuationOptions()) };

        var p = ValuationSummary.Build("N", new IndustryComparison { HasGroup = false }, g);

        p.Facts.Should().Contain("LNST 4 quý không so được (cơ sở âm hoặc gần 0), chênh +15 tỷ đồng");
    }

    [Fact]
    public void A_huge_swing_is_flagged_in_words()
    {
        var g = new IncomeGrowthResult { LatestQuarter = "Q2/2026", NetProfitQuarterYoY = IncomeGrowth.Change(100m, 10m, new ValuationOptions()) };

        ValuationSummary.Build("H", new IndustryComparison(), g).Facts.Should().Contain("LNST Q2/2026 +900% so với cùng quý năm trước (biến động rất lớn)");
    }

    [Fact]
    public void The_revenue_line_uses_the_label_the_source_gave_never_a_hard_coded_word()
    {
        var g = new IncomeGrowthResult { LatestQuarter = "Q3/2026", RevenueFourQuarters = IncomeGrowth.Change(120m, 100m, new ValuationOptions()) };

        var bank = ValuationSummary.Build("VCB", new IndustryComparison(), g, null, "Tổng doanh thu");
        var plain = ValuationSummary.Build("FPT", new IndustryComparison(), g);

        bank.Facts.Should().Contain("Tổng doanh thu 4 quý +20% so với 4 quý trước");
        bank.RevenueLabel.Should().Be("Tổng doanh thu");
        plain.Facts.Should().Contain("Doanh thu 4 quý +20% so với 4 quý trước", "không có nhãn từ nguồn thì dùng chữ trung tính");
    }

    [Fact]
    public void The_picture_always_carries_the_fixed_granularity_note()
    {
        ValuationPicture.GranularityNote.Should().Be("So sánh thô theo nhóm ngành cấp 1; chưa có ngành chi tiết.");
        ValuationSummary.Build("A", new IndustryComparison(), new IncomeGrowthResult()).Notes.Should().Contain(ValuationPicture.GranularityNote);
    }

    [Fact]
    public void The_picture_has_no_score_verdict_or_recommendation_member()
    {
        var names = typeof(ValuationPicture).GetProperties().Select(p => p.Name.ToLowerInvariant());

        names.Should().NotContain(n => n.Contains("score") || n.Contains("verdict") || n.Contains("recommend") || n.Contains("rating") || n.Contains("signal"));
    }
}
