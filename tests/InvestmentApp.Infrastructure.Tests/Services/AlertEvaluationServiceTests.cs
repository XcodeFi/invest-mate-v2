using FluentAssertions;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Domain.Entities;
using InvestmentApp.Infrastructure.Services;
using Moq;

namespace InvestmentApp.Infrastructure.Tests.Services;

/// <summary>FIFO #25 PR-A: đánh giá quy tắc giá bằng giá job vừa lưu: chống giá cũ, điều chỉnh ngưỡng theo quyền, nội dung, và sở hữu.</summary>
public class AlertEvaluationServiceTests
{
    private const string Me = "u1";
    private const string Other = "u2";

    private sealed class FakeTime(DateTimeOffset now) : TimeProvider { public override DateTimeOffset GetUtcNow() => now; }

    private readonly Mock<IAlertRuleRepository> _rules = new();
    private readonly Mock<IPortfolioRepository> _portfolios = new();
    private readonly Mock<IPortfolioSnapshotRepository> _snapshots = new();
    private readonly Mock<IStockPriceRepository> _prices = new();
    private readonly Mock<ITradeRepository> _trades = new();
    private readonly Mock<ICorporateActionRepository> _actions = new();

    /// <summary>Thứ Hai 30/11/2026 16:00 giờ VN: phiên gần nhất đã kết thúc là chính hôm nay.</summary>
    private static readonly DateTimeOffset Mon1600 = new(2026, 11, 30, 16, 0, 0, TimeSpan.FromHours(7));

    private AlertEvaluationService Sut(DateTimeOffset? now = null)
        => new(_rules.Object, _portfolios.Object, _snapshots.Object, _prices.Object, _trades.Object, _actions.Object, new FakeTime(now ?? Mon1600));

    private static AlertRule PriceRule(string condition = "Above", decimal threshold = 12_500m, string user = Me, string symbol = "HHV")
        => new(user, $"{symbol} {condition} {threshold}", "PriceAlert", condition, threshold, "InApp", symbol: symbol);

    private static StockPrice Price(string symbol, DateTime date, decimal close, DateTime? fetchedUtc = null)
    {
        var p = new StockPrice(symbol, date, close, close, close, close, 1000, "PriceSnapshotJob");
        typeof(StockPrice).GetProperty(nameof(StockPrice.FetchedAt))!.SetValue(p, DateTime.SpecifyKind(fetchedUtc ?? new DateTime(2026, 11, 30, 9, 5, 0), DateTimeKind.Utc));
        return p;
    }

    private void Given(string userId, params AlertRule[] rules)
        => _rules.Setup(r => r.GetActiveByUserIdAsync(userId, It.IsAny<CancellationToken>())).ReturnsAsync(rules);

    private void PriceIs(StockPrice? price)
        => _prices.Setup(p => p.GetLatestPricesAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(price == null ? Array.Empty<StockPrice>() : new[] { price });

    private void OwnPortfolios(string userId, params string[] ids)
        => _portfolios.Setup(p => p.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ids.Select(id =>
            {
                var pf = new Portfolio(userId, id, 1_000_000m);
                typeof(Portfolio).GetProperty(nameof(Portfolio.Id))!.SetValue(pf, id);
                return pf;
            }).ToList());

    // ---------- bắn và nội dung

    [Theory]
    [InlineData("Above", 12_500, 12_500, true)]    // đúng ngưỡng
    [InlineData("Above", 12_500, 12_499, false)]
    [InlineData("Below", 12_500, 12_500, true)]
    [InlineData("Below", 12_500, 12_501, false)]
    public async Task a_price_rule_fires_on_the_fresh_price_at_the_exact_threshold_boundary(string condition, int threshold, int close, bool fires)
    {
        Given(Me, PriceRule(condition, threshold));
        PriceIs(Price("HHV", new DateTime(2026, 11, 30), close));

        var r = (await Sut().EvaluateAllAsync(Me)).Single();

        r.IsTriggered.Should().Be(fires);
        r.Note.Should().Be("ok");
        r.CurrentValue.Should().Be(close);
    }

    [Fact]
    public async Task the_alert_text_carries_the_price_and_the_job_time_in_vietnam_time()
    {
        Given(Me, PriceRule());
        PriceIs(Price("HHV", new DateTime(2026, 11, 30), 12_800m, fetchedUtc: new DateTime(2026, 11, 30, 9, 5, 0)));   // 16:05 giờ VN

        var r = (await Sut().EvaluateAllAsync(Me)).Single();

        r.Title.Should().Be("Giá HHV vượt ngưỡng");
        r.Message.Should().MatchRegex(@"12[.,]800 VNĐ").And.Contain("Giá cập nhật lúc job 30/11 16:05.");
        r.PriceFetchedAtUtc.Should().Be(new DateTime(2026, 11, 30, 9, 5, 0, DateTimeKind.Utc));
    }

    [Fact]
    public async Task a_below_rule_says_duoi()
    {
        Given(Me, PriceRule("Below", 12_500m));
        PriceIs(Price("HHV", new DateTime(2026, 11, 30), 12_000m));

        (await Sut().EvaluateAllAsync(Me)).Single().Title.Should().Be("Giá HHV dưới ngưỡng");
    }

    [Fact]
    public async Task evaluate_rules_returns_only_the_triggered_ones()
    {
        Given(Me, PriceRule("Above", 12_500m), PriceRule("Above", 99_000m, symbol: "HHV"));
        PriceIs(Price("HHV", new DateTime(2026, 11, 30), 13_000m));

        var triggered = (await Sut().EvaluateRulesAsync(Me)).ToList();

        triggered.Should().ContainSingle();
        triggered[0].ThresholdValue.Should().Be(12_500m);
    }

    // ---------- chống giá cũ

    [Theory]
    [InlineData(2026, 11, 30, 16, 0, 2026, 11, 30, false)]   // thứ Hai sau 15:30: cần giá của chính hôm nay
    [InlineData(2026, 11, 30, 16, 0, 2026, 11, 27, true)]    // giá thứ Sáu: cũ
    [InlineData(2026, 11, 30, 15, 29, 2026, 11, 27, false)]  // thứ Hai 15:29 (trước chốt): phiên gần nhất đã xong là thứ Sáu
    [InlineData(2026, 11, 30, 15, 30, 2026, 11, 27, true)]   // đúng 15:30: phiên hôm nay đã xong, giá thứ Sáu cũ
    [InlineData(2026, 11, 30, 9, 0, 2026, 11, 26, true)]     // giá thứ Năm lúc thứ Hai sáng: cũ
    [InlineData(2026, 11, 28, 11, 0, 2026, 11, 27, false)]   // thứ Bảy: giá thứ Sáu là mới nhất có thể
    [InlineData(2026, 11, 29, 20, 0, 2026, 11, 27, false)]   // chủ nhật
    [InlineData(2026, 11, 29, 20, 0, 2026, 11, 26, true)]
    public async Task a_price_older_than_the_last_completed_session_never_fires_and_is_reported_stale(
        int y, int mo, int d, int h, int mi, int py, int pm, int pd, bool stale)
    {
        Given(Me, PriceRule("Above", 1m));   // ngưỡng 1 đ: giá nào cũng vượt nếu được phép bắn
        PriceIs(Price("HHV", new DateTime(py, pm, pd), 20_000m));

        var r = (await Sut(new DateTimeOffset(y, mo, d, h, mi, 0, TimeSpan.FromHours(7))).EvaluateAllAsync(Me)).Single();

        r.Note.Should().Be(stale ? "stale" : "ok");
        r.IsTriggered.Should().Be(!stale, "giá cũ không được kích hoạt cảnh báo bây giờ");
    }

    [Fact]
    public async Task a_symbol_with_no_stored_price_is_no_price_and_does_not_fire()
    {
        Given(Me, PriceRule());
        PriceIs(null);

        var r = (await Sut().EvaluateAllAsync(Me)).Single();

        r.Note.Should().Be("no_price");
        r.IsTriggered.Should().BeFalse();
    }

    // ---------- lên đạn và chủ sở hữu

    [Fact]
    public async Task a_disarmed_rule_is_not_evaluated_at_all()
    {
        var fired = PriceRule();
        fired.MarkTriggered();
        Given(Me, fired);
        PriceIs(Price("HHV", new DateTime(2026, 11, 30), 20_000m));

        (await Sut().EvaluateAllAsync(Me)).Should().BeEmpty();
        _prices.Verify(p => p.GetLatestPricesAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task an_inactive_or_deleted_rule_is_not_evaluated()
    {
        var off = PriceRule(); off.Update(isActive: false);
        var gone = PriceRule(); gone.SoftDelete();
        Given(Me, off, gone);
        PriceIs(Price("HHV", new DateTime(2026, 11, 30), 20_000m));

        (await Sut().EvaluateAllAsync(Me)).Should().BeEmpty();
    }

    [Fact]
    public async Task a_rule_that_belongs_to_another_user_is_never_evaluated_for_this_user()
    {
        // kho trả nhầm một quy tắc của người khác (dữ liệu hỏng hoặc lỗi truy vấn): dịch vụ không tin
        Given(Me, PriceRule(user: Other), PriceRule(user: Me, threshold: 1m));
        PriceIs(Price("HHV", new DateTime(2026, 11, 30), 20_000m));

        var results = await Sut().EvaluateAllAsync(Me);

        results.Should().ContainSingle();
    }

    [Theory]
    [InlineData("PortfolioValue")]
    [InlineData("DrawdownAlert")]
    public async Task a_portfolio_rule_pointing_at_someone_elses_portfolio_does_not_read_that_portfolio_and_does_not_fire(string type)
    {
        var rule = new AlertRule(Me, "x", type, "Above", 1m, "InApp", portfolioId: "pf-of-other");
        Given(Me, rule);
        var foreign = new Portfolio(Other, "của người khác", 1_000_000m);
        typeof(Portfolio).GetProperty(nameof(Portfolio.Id))!.SetValue(foreign, "pf-of-other");
        _portfolios.Setup(p => p.GetByIdAsync("pf-of-other", It.IsAny<CancellationToken>())).ReturnsAsync(foreign);

        var r = (await Sut().EvaluateAllAsync(Me)).Single();

        r.IsTriggered.Should().BeFalse();
        _snapshots.Verify(s => s.GetLatestByPortfolioIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        _snapshots.Verify(s => s.GetByPortfolioIdAsync(It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ---------- điều chỉnh ngưỡng theo sự kiện quyền

    private static DateTime Utc(int y, int m, int d) => new(y, m, d, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task a_split_after_the_threshold_was_set_adjusts_the_threshold_so_the_alert_does_not_fire_wrongly_or_miss()
    {
        var rule = PriceRule("Below", 12_500m);
        typeof(AlertRule).GetProperty(nameof(AlertRule.ThresholdSetAt))!.SetValue(rule, Utc(2026, 11, 1));
        Given(Me, rule);
        OwnPortfolios(Me, "pf1");
        // chia 1:2 ngày 20/11: giá thị trường đã điều chỉnh về một nửa, ngưỡng 12.500 tương đương 6.250
        _actions.Setup(a => a.GetByPortfolioIdsAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { CorporateAction.StockSplit("pf1", Me, "HHV", 1m, 2m, Utc(2026, 11, 20), null) });
        PriceIs(Price("HHV", new DateTime(2026, 11, 30), 6_500m));

        var r = (await Sut().EvaluateAllAsync(Me)).Single();

        r.ThresholdValue.Should().Be(6_250m);
        r.IsTriggered.Should().BeFalse("6.500 cao hơn ngưỡng đã điều chỉnh 6.250; không có điều chỉnh thì báo sai vì 6.500 &lt; 12.500");
    }

    [Fact]
    public async Task the_adjusted_threshold_can_fire_and_the_text_says_the_original_was_adjusted()
    {
        var rule = PriceRule("Below", 12_500m);
        typeof(AlertRule).GetProperty(nameof(AlertRule.ThresholdSetAt))!.SetValue(rule, Utc(2026, 11, 1));
        Given(Me, rule);
        OwnPortfolios(Me, "pf1");
        _actions.Setup(a => a.GetByPortfolioIdsAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { CorporateAction.StockSplit("pf1", Me, "HHV", 1m, 2m, Utc(2026, 11, 20), null) });
        PriceIs(Price("HHV", new DateTime(2026, 11, 30), 6_000m));

        var r = (await Sut().EvaluateAllAsync(Me)).Single();

        r.IsTriggered.Should().BeTrue();
        r.Message.Should().MatchRegex(@"6[.,]250 VNĐ").And.MatchRegex(@"ngưỡng gốc 12[.,]500 đã điều chỉnh theo sự kiện quyền");
    }

    [Fact]
    public async Task an_event_before_the_threshold_was_set_or_after_today_is_ignored()
    {
        var rule = PriceRule("Below", 12_500m);
        typeof(AlertRule).GetProperty(nameof(AlertRule.ThresholdSetAt))!.SetValue(rule, Utc(2026, 11, 10));
        Given(Me, rule);
        OwnPortfolios(Me, "pf1");
        _actions.Setup(a => a.GetByPortfolioIdsAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[]
            {
                CorporateAction.StockSplit("pf1", Me, "HHV", 1m, 2m, Utc(2026, 11, 5), null),    // trước khi đặt ngưỡng
                CorporateAction.StockSplit("pf1", Me, "HHV", 1m, 2m, Utc(2026, 12, 15), null),   // chưa tới ngày GDKHQ
            });
        PriceIs(Price("HHV", new DateTime(2026, 11, 30), 20_000m));

        (await Sut().EvaluateAllAsync(Me)).Single().ThresholdValue.Should().Be(12_500m);
    }

    [Fact]
    public async Task only_events_of_the_rule_owners_own_portfolios_and_for_the_same_symbol_count()
    {
        var rule = PriceRule("Below", 12_500m);
        typeof(AlertRule).GetProperty(nameof(AlertRule.ThresholdSetAt))!.SetValue(rule, Utc(2026, 11, 1));
        Given(Me, rule);
        OwnPortfolios(Me, "pf-mine");
        IEnumerable<string>? asked = null;
        _actions.Setup(a => a.GetByPortfolioIdsAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
            .Callback<IEnumerable<string>, CancellationToken>((ids, _) => asked = ids.ToList())
            .ReturnsAsync(new[]
            {
                CorporateAction.StockSplit("pf-mine", Me, "OTHERSYM", 1m, 2m, Utc(2026, 11, 20), null),   // mã khác
            });
        PriceIs(Price("HHV", new DateTime(2026, 11, 30), 20_000m));

        var r = (await Sut().EvaluateAllAsync(Me)).Single();

        asked.Should().BeEquivalentTo(new[] { "pf-mine" }, "chỉ hỏi sự kiện của danh mục của chính chủ quy tắc");
        r.ThresholdValue.Should().Be(12_500m);
    }

    [Fact]
    public async Task the_same_event_recorded_in_two_of_the_owners_portfolios_is_applied_once()
    {
        var rule = PriceRule("Below", 12_500m);
        typeof(AlertRule).GetProperty(nameof(AlertRule.ThresholdSetAt))!.SetValue(rule, Utc(2026, 11, 1));
        Given(Me, rule);
        OwnPortfolios(Me, "pf1", "pf2");
        _actions.Setup(a => a.GetByPortfolioIdsAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[]
            {
                CorporateAction.StockSplit("pf1", Me, "HHV", 1m, 2m, Utc(2026, 11, 20), null),
                CorporateAction.StockSplit("pf2", Me, "HHV", 1m, 2m, Utc(2026, 11, 20), null),
            });
        PriceIs(Price("HHV", new DateTime(2026, 11, 30), 20_000m));

        (await Sut().EvaluateAllAsync(Me)).Single().ThresholdValue.Should().Be(6_250m, "một lần chia, không phải hai");
    }

    [Fact]
    public async Task a_split_and_a_bonus_share_with_the_same_ex_date_multiplier_and_amount_are_two_events_not_one()
    {
        var rule = PriceRule("Below", 12_500m);
        typeof(AlertRule).GetProperty(nameof(AlertRule.ThresholdSetAt))!.SetValue(rule, Utc(2026, 11, 1));
        Given(Me, rule);
        OwnPortfolios(Me, "pf1");
        _actions.Setup(a => a.GetByPortfolioIdsAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[]
            {
                CorporateAction.StockSplit("pf1", Me, "HHV", 1m, 2m, Utc(2026, 11, 20), null),
                CorporateAction.StockDividend("pf1", Me, "HHV", 1m, 2m, Utc(2026, 11, 20), null),   // cùng ngày, cùng hệ số, cùng (không có) tiền: chỉ khác Loại
            });
        PriceIs(Price("HHV", new DateTime(2026, 11, 30), 20_000m));

        (await Sut().EvaluateAllAsync(Me)).Single().ThresholdValue.Should().Be(3_125m, "chia 2 rồi thưởng thêm 2: hai sự kiện khác loại đều được tính");
    }

    [Fact]
    public async Task a_rule_pointing_at_someone_elses_portfolio_falls_back_to_the_owners_own_portfolios_for_actions()
    {
        var rule = new AlertRule(Me, "x", "PriceAlert", "Below", 12_500m, "InApp", portfolioId: "pf-of-other", symbol: "HHV");
        typeof(AlertRule).GetProperty(nameof(AlertRule.ThresholdSetAt))!.SetValue(rule, Utc(2026, 11, 1));
        Given(Me, rule);
        OwnPortfolios(Me, "pf-mine");
        IEnumerable<string>? asked = null;
        _actions.Setup(a => a.GetByPortfolioIdsAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
            .Callback<IEnumerable<string>, CancellationToken>((ids, _) => asked = ids.ToList())
            .ReturnsAsync(Array.Empty<CorporateAction>());
        PriceIs(Price("HHV", new DateTime(2026, 11, 30), 20_000m));

        await Sut().EvaluateAllAsync(Me);

        asked.Should().BeEquivalentTo(new[] { "pf-mine" });
    }

    [Fact]
    public async Task a_user_with_no_portfolio_uses_the_raw_threshold_without_querying_actions()
    {
        Given(Me, PriceRule());
        OwnPortfolios(Me);
        PriceIs(Price("HHV", new DateTime(2026, 11, 30), 13_000m));

        var r = (await Sut().EvaluateAllAsync(Me)).Single();

        r.ThresholdValue.Should().Be(12_500m);
        r.IsTriggered.Should().BeTrue();
        _actions.Verify(a => a.GetByPortfolioIdsAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task without_a_corporate_action_repository_the_raw_threshold_is_used()
    {
        Given(Me, PriceRule());
        PriceIs(Price("HHV", new DateTime(2026, 11, 30), 13_000m));
        var sut = new AlertEvaluationService(_rules.Object, _portfolios.Object, _snapshots.Object, _prices.Object, _trades.Object, null, new FakeTime(Mon1600));

        (await sut.EvaluateAllAsync(Me)).Single().IsTriggered.Should().BeTrue();
    }

    [Fact]
    public async Task an_unknown_rule_type_is_not_applicable_and_does_not_fire()
    {
        Given(Me, new AlertRule(Me, "x", "Something", "Above", 1m, "InApp"));

        var r = (await Sut().EvaluateAllAsync(Me)).Single();

        r.Note.Should().Be("not_applicable");
        r.IsTriggered.Should().BeFalse();
    }

    [Fact]
    public async Task a_price_rule_without_a_symbol_is_not_applicable()
    {
        Given(Me, new AlertRule(Me, "x", "PriceAlert", "Above", 1m, "InApp"));

        (await Sut().EvaluateAllAsync(Me)).Single().Note.Should().Be("not_applicable");
    }
}
