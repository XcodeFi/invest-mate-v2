using System.Text.RegularExpressions;
using FluentAssertions;
using InvestmentApp.Application.MarketData.Character;
using InvestmentApp.Application.MarketData.Screener;
using InvestmentApp.Application.MarketData.Valuation;

namespace InvestmentApp.Application.Tests.MarketData.Character;

/// <summary>FIFO #21 C1: tính chất cổ phiếu từ dữ liệu có sẵn trong kho sàng lọc (không gọi thêm nguồn). Phân loại theo quy tắc, mỗi nhãn kèm quy tắc và số làm căn cứ.</summary>
public class StockCharacterRulesTests
{
    private static ScreenerRow Row(string? group = "2000", decimal cap = 10_000m, decimal? beta = 1m, decimal? adtvBn = 20m, string symbol = "AAA")
        => new(symbol, "HOSE", group, cap, 20_000m,
               adtvBn == null ? null : adtvBn * 1_000_000_000m / 20_000m, adtvBn == null ? null : 20_000m,
               10m, 1.2m, 15m, 5m, 100m, 50, 50, 50, beta);

    private static IndustryComparison Industry(string group, decimal? pePercentile, decimal? pbPercentile, bool finance = false, int peers = 20)
        => new()
        {
            Group = group, GroupSize = 40, HasGroup = true, IsFinance = finance,
            Metrics = new List<IndustryMetricComparison>
            {
                pePercentile == null
                    ? new() { Key = "pe4q", Comparable = false, Reason = "no_value", PeerCount = peers }
                    : new() { Key = "pe4q", Comparable = true, Percentile = (int)pePercentile, PeerCount = peers, Median = 10m },
                pbPercentile == null
                    ? new() { Key = "pb4q", Comparable = false, Reason = "no_value", PeerCount = peers }
                    : new() { Key = "pb4q", Comparable = true, Percentile = (int)pbPercentile, PeerCount = peers, Median = 1.5m },
            }
        };

    private static CharacterProfile Profile(ScreenerRow row, IndustryComparison? industry = null) => StockCharacterRules.ForSnapshot(row, industry);
    private static string[] Keys(CharacterProfile p) => p.Tags.Select(t => t.Key).ToArray();

    // ---- chu kỳ / phòng thủ: theo nhóm ngành cấp 1, siêu ngành Morningstar

    [Fact]
    public void Materials_sector_1000_is_cyclical_with_the_rule_and_the_sector_as_the_number()
    {
        var p = Profile(Row("1000"));

        var tag = p.Tags.Single(t => t.Key == "cyclical");
        tag.Label.Should().Be("Chu kỳ");
        tag.Rule.Should().Contain("nhóm ngành cấp 1").And.Contain("Morningstar").And.Contain("Basic Materials");
        tag.Numbers.Should().Contain(n => n.Contains("1000") && n.Contains("Nguyên vật liệu"));
        Keys(p).Should().NotContain("defensive");
    }

    [Theory]
    [InlineData("4000", "Dược phẩm và Y tế", "Healthcare")]
    [InlineData("7000", "Tiện ích Cộng đồng", "Utilities")]
    public void Health_care_and_utilities_sectors_are_defensive(string group, string name, string morningstar)
    {
        var p = Profile(Row(group));

        var tag = p.Tags.Single(t => t.Key == "defensive");
        tag.Label.Should().Be("Phòng thủ");
        tag.Rule.Should().Contain("Morningstar").And.Contain(morningstar);
        tag.Numbers.Should().Contain(n => n.Contains(group) && n.Contains(name));
        Keys(p).Should().NotContain("cyclical");
    }

    [Theory]
    [InlineData("0001")]   // Dầu khí: Energy là Sensitive
    [InlineData("2000")]   // Công nghiệp: nhiều loại
    [InlineData("3000")]   // Hàng tiêu dùng: lẫn thiết yếu và không thiết yếu
    [InlineData("5000")]   // Dịch vụ tiêu dùng
    [InlineData("6000")]   // Viễn thông: Communication Services là Sensitive
    [InlineData("8000")]   // Tài chính (gồm bất động sản, chứng khoán, bảo hiểm): lẫn
    [InlineData("9000")]   // Công nghệ: Sensitive
    [InlineData(null)]
    [InlineData("")]
    [InlineData("1234")]   // mã chưa đối chiếu
    public void Mixed_sensitive_or_unknown_sectors_get_neither_cyclical_nor_defensive(string? group)
    {
        Keys(Profile(Row(group))).Should().NotContain(new[] { "cyclical", "defensive" });
    }

    [Fact]
    public void The_cyclical_and_defensive_lists_are_disjoint_so_no_stock_can_be_both()
    {
        StockCharacterRules.CyclicalGroups.Intersect(StockCharacterRules.DefensiveGroups).Should().BeEmpty();
        foreach (var code in IcbNames.All.Keys)
        {
            var keys = Keys(Profile(Row(code)));
            (keys.Contains("cyclical") && keys.Contains("defensive")).Should().BeFalse(code);
        }
    }

    [Fact]
    public void The_sector_code_matches_by_number_so_a_padded_code_still_counts()
    {
        Keys(Profile(Row(" 1000 "))).Should().Contain("cyclical");
    }

    [Fact]
    public void Banks_have_their_own_tag_with_the_credit_cycle_and_rate_note_and_are_neither_cyclical_nor_defensive()
    {
        var p = Profile(Row("8301"));

        var tag = p.Tags.Single(t => t.Key == "bank");
        tag.Label.Should().Be("Ngân hàng");
        tag.Rule.Should().Contain("chu kỳ tín dụng").And.Contain("lãi suất");
        Keys(p).Should().NotContain(new[] { "cyclical", "defensive" });
    }

    // ---- beta

    [Theory]
    [InlineData(1.8, "beta-high")]
    [InlineData(2.4, "beta-high")]
    [InlineData(5.73, "beta-high")]   // không chặn trên: nhãn đã ghi số
    [InlineData(0.01, "beta-low")]
    [InlineData(0.3, "beta-low")]
    [InlineData(0.49, "beta-low")]
    public void Beta_at_or_above_1_8_is_high_and_above_0_and_below_0_5_is_low(double beta, string key)
    {
        var tag = Profile(Row(beta: (decimal)beta)).Tags.Single(t => t.Key == key);

        tag.Numbers.Should().Contain(n => n.StartsWith("Beta"));
        tag.Rule.Should().NotBeNullOrWhiteSpace();
    }

    [Theory]
    [InlineData(1.79)]
    [InlineData(1.0)]
    [InlineData(0.8)]
    [InlineData(0.5)]
    [InlineData(0.75)]
    public void Beta_from_0_5_up_to_below_1_8_means_no_beta_tag_and_no_note(double beta)
    {
        var p = Profile(Row(beta: (decimal)beta));

        Keys(p).Should().NotContain(new[] { "beta-high", "beta-low" });
        p.Notes.Should().BeEmpty();
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(-3.18)]
    [InlineData(0.0)]
    public void Beta_at_or_below_zero_gets_no_tag_but_says_why_in_a_note(double beta)
    {
        var p = Profile(Row(beta: (decimal)beta));

        Keys(p).Should().NotContain(new[] { "beta-high", "beta-low" });
        p.Notes.Should().ContainSingle().Which.Should().Be("Beta ≤ 0: không dùng, không đáng tin trên dữ liệu ngày");
    }

    [Fact]
    public void The_low_beta_rule_text_is_concrete_about_both_bounds()
    {
        var rule = Profile(Row(beta: 0.3m)).Tags.Single(t => t.Key == "beta-low").Rule;

        rule.Should().Be("Beta trên 0 và dưới 0,5: biến động chưa tới một nửa thị trường chung.");
        Profile(Row(beta: 2.0m)).Tags.Single(t => t.Key == "beta-high").Rule.Should().Be("Beta từ 1,8 trở lên: biến động mạnh hơn thị trường chung.");
    }

    [Fact]
    public void The_beta_thresholds_are_the_shared_constants()
    {
        StockCharacterRules.HighBeta.Should().Be(1.8m);
        StockCharacterRules.LowBeta.Should().Be(0.5m);
    }

    [Fact]
    public void A_missing_beta_gives_no_beta_tag_and_no_note()
    {
        var p = Profile(Row(beta: null));

        Keys(p).Should().NotContain(new[] { "beta-high", "beta-low" });
        p.Notes.Should().BeEmpty();
    }

    [Theory]
    [InlineData(0.99)]
    [InlineData(0.2)]
    public void Beta_is_suppressed_with_a_note_when_turnover_is_below_1_billion(double adtv)
    {
        var p = Profile(Row(beta: 2.5m, adtvBn: (decimal)adtv));

        Keys(p).Should().NotContain(new[] { "beta-high", "beta-low" });
        p.Notes.Should().ContainSingle().Which.Should().Contain("thanh khoản thấp").And.Contain("beta không tin cậy");
    }

    [Fact]
    public void A_negative_beta_on_a_thin_name_still_says_the_beta_is_unusable_not_the_turnover_text()
    {
        var p = Profile(Row(beta: -0.5m, adtvBn: 0.2m));

        p.Notes.Should().ContainSingle().Which.Should().Be("Beta ≤ 0: không dùng, không đáng tin trên dữ liệu ngày");
    }

    [Fact]
    public void A_missing_turnover_suppresses_the_beta_tag_with_the_exact_not_available_note()
    {
        var p = Profile(Row(beta: 2.5m, adtvBn: null));

        Keys(p).Should().NotContain(new[] { "beta-high", "beta-low" });
        p.Notes.Should().Equal("Beta không dùng: thanh khoản thấp (giá trị giao dịch bình quân 10 phiên chưa có, dưới 1 tỷ), beta không tin cậy.");
    }

    [Fact]
    public void A_known_low_turnover_note_gives_the_number()
    {
        Profile(Row(beta: 2.5m, adtvBn: 0.5m)).Notes.Should().Equal("Beta không dùng: thanh khoản thấp (giá trị giao dịch bình quân 10 phiên 0,5 tỷ, dưới 1 tỷ), beta không tin cậy.");
    }

    [Theory]
    [InlineData(2.4, "beta-high", "Beta: 2,4")]
    [InlineData(1.8, "beta-high", "Beta: 1,8")]
    [InlineData(0.35, "beta-low", "Beta: 0,35")]
    public void The_beta_tag_carries_the_exact_number_in_vietnamese_format(double beta, string key, string numbers)
    {
        Profile(Row(beta: (decimal)beta)).Tags.Single(t => t.Key == key).Numbers.Should().Equal(numbers);
    }

    [Fact]
    public void Turnover_of_exactly_1_billion_keeps_the_beta_tag()
    {
        Keys(Profile(Row(beta: 2.5m, adtvBn: 1m))).Should().Contain("beta-high");
    }

    // ---- quy mô vốn hoá (ngưỡng cố định của ứng dụng)

    [Theory]
    [InlineData(4_999.99, "size-small")]
    [InlineData(1_000, "size-small")]
    [InlineData(5_000, "size-mid")]
    [InlineData(29_999.99, "size-mid")]
    [InlineData(30_000, "size-large")]
    [InlineData(150_000, "size-large")]
    public void Market_cap_thresholds_are_pinned_at_5000_and_30000_billion(double cap, string key)
    {
        var sizeKeys = Keys(Profile(Row(cap: (decimal)cap))).Where(k => k.StartsWith("size-")).ToArray();

        sizeKeys.Should().Equal(key);
        Profile(Row(cap: (decimal)cap)).Tags.Single(t => t.Key == key).Numbers.Should().Contain(n => n.Contains("Vốn hoá"));
    }

    // ---- giá trị so ngành (từ so sánh ngành của FIFO #20, không gọi thêm)

    [Fact]
    public void Value_vs_industry_needs_both_pe_and_pb_at_or_below_P30()
    {
        var p = Profile(Row("2000"), Industry("2000", 30, 12));

        var tag = p.Tags.Single(t => t.Key == "value-vs-industry");
        tag.Label.Should().Be("Giá trị so ngành");
        tag.Rule.Should().Contain("P/E 4 quý").And.Contain("P/B").And.Contain("P30");
        tag.Numbers.Should().Contain(n => n.Contains("P/E") && n.Contains("P30") && n.Contains("n=20"));
        tag.Numbers.Should().Contain(n => n.Contains("P/B") && n.Contains("P12"));
    }

    [Theory]
    [InlineData(31, 10)]
    [InlineData(10, 31)]
    [InlineData(null, 10)]
    [InlineData(10, null)]
    public void Value_vs_industry_is_absent_when_either_is_above_P30_or_not_comparable(int? pe, int? pb)
    {
        Keys(Profile(Row("2000"), Industry("2000", pe, pb))).Should().NotContain("value-vs-industry");
    }

    [Fact]
    public void A_finance_group_leads_with_pb_alone_and_says_so()
    {
        var p = Profile(Row("8000"), Industry("8000", null, 25, finance: true));

        var tag = p.Tags.Single(t => t.Key == "value-vs-industry");
        tag.Rule.Should().Contain("nhóm tài chính").And.Contain("P/B");
        tag.Numbers.Should().NotContain(n => n.Contains("P/E"));
    }

    [Fact]
    public void Without_an_industry_comparison_there_is_no_value_tag_and_nothing_throws()
    {
        Keys(Profile(Row("2000"), null)).Should().NotContain("value-vs-industry");
        Keys(Profile(Row("2000"), new IndustryComparison { HasGroup = false })).Should().NotContain("value-vs-industry");
    }

    // ---- nhiều nhãn, câu chữ trung tính

    [Fact]
    public void Several_tags_may_apply_at_once_and_contradictions_are_shown_as_they_are()
    {
        var p = Profile(Row("1000", cap: 1_500m, beta: 0.4m), Industry("1000", 10, 10));

        Keys(p).Should().BeEquivalentTo(new[] { "cyclical", "beta-low", "size-small", "value-vs-industry" });
    }

    [Fact]
    public void Every_tag_carries_a_rule_and_at_least_one_number_and_the_profile_says_it_is_a_rule_based_classification()
    {
        var p = Profile(Row("4000", cap: 40_000m, beta: 0.4m), Industry("4000", 5, 5));

        p.Tags.Should().NotBeEmpty();
        p.Tags.Should().OnlyContain(t => !string.IsNullOrWhiteSpace(t.Rule) && !string.IsNullOrWhiteSpace(t.Label) && t.Numbers.Count > 0);
        p.Basis.Should().Be("Phân loại theo quy tắc từ số liệu đã công bố, không phải khuyến nghị.");
    }

    [Fact]
    public void No_text_anywhere_gives_advice_or_a_verdict()
    {
        var all = new List<CharacterProfile>
        {
            Profile(Row("1000", cap: 1_500m, beta: 2.5m), Industry("1000", 10, 10)),
            Profile(Row("4000", cap: 40_000m, beta: 0.4m), Industry("4000", 5, 5)),
            Profile(Row("8301", cap: 90_000m, beta: 1m), Industry("8301", null, 25, finance: true)),
            Profile(Row("7000", beta: 2.5m, adtvBn: 0.5m)),
        };
        var banned = new Regex(@"\b(nên|tránh|khuyến nghị|đáng mua|hấp dẫn|rẻ|đắt|bán|mua|tốt|xấu|an toàn|chắc chắn)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        var texts = all.SelectMany(p => p.Tags.SelectMany(t => new[] { t.Label, t.Rule }.Concat(t.Numbers)).Concat(p.Notes));   // Basis là câu từ chối khuyến nghị nên tự nó chứa chữ "khuyến nghị"
        foreach (var text in texts) banned.IsMatch(text).Should().BeFalse(text);
    }
}
