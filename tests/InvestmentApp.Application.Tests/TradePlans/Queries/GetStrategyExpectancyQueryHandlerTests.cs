using FluentAssertions;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.TradePlans.Queries.GetStrategyExpectancy;
using InvestmentApp.Domain.Entities;
using Moq;

namespace InvestmentApp.Application.Tests.TradePlans.Queries;

public class GetStrategyExpectancyQueryHandlerTests
{
    private readonly Mock<ITradePlanRepository> _plans = new();
    private readonly Mock<IStrategyRepository> _strategies = new();

    private GetStrategyExpectancyQueryHandler Sut() => new(_plans.Object, _strategies.Object);

    /// <summary>Kế hoạch đã review với R mong muốn: 1R = 1.000 nên PnL = r × 1.000.</summary>
    private static TradePlan Reviewed(string? strategyId, double r, string direction = "Buy", string userId = "u1")
    {
        var plan = direction == "Buy"
            ? new TradePlan(userId, "VNM", "Buy", 100m, 90m, 130m, 100, strategyId: strategyId,
                thesis: "Luận điểm mẫu đủ dài cho test kỳ vọng R")
            : new TradePlan(userId, "VNM", "Sell", 100m, 110m, 70m, 100, strategyId: strategyId,
                thesis: "Luận điểm mẫu đủ dài cho test kỳ vọng R");
        plan.MarkReady();
        plan.MarkInProgress();
        plan.Execute("t1");
        plan.MarkReviewed(new CampaignReviewData { PnLAmount = (decimal)r * 1_000m });
        return plan;
    }

    private static TradePlan Unreviewed(string strategyId)
    {
        var plan = new TradePlan("u1", "VNM", "Buy", 100m, 90m, 130m, 100, strategyId: strategyId,
            thesis: "Luận điểm mẫu đủ dài cho test kỳ vọng R");
        plan.MarkReady();
        return plan;
    }

    private void Setup(IEnumerable<TradePlan> plans, params (string Id, string Name)[] strategies)
    {
        _plans.Setup(r => r.GetByUserIdAsync("u1", It.IsAny<CancellationToken>())).ReturnsAsync(plans.ToList());
        var list = strategies.Select(s =>
        {
            var st = new Strategy("u1", s.Name, "mô tả", "vào", "ra", "rủi ro", "Swing", "Trending");
            st.GetType().GetProperty("Id")!.SetValue(st, s.Id);
            return st;
        }).ToList();
        _strategies.Setup(r => r.GetByUserIdAsync("u1", It.IsAny<CancellationToken>())).ReturnsAsync(list);
    }

    [Fact]
    public async Task only_reviewed_buy_plans_of_caller_count()
    {
        Setup(new[]
        {
            Reviewed("s1", 2),
            Reviewed("s1", -1),
            Reviewed("s1", 3, direction: "Sell"),   // lệnh bán: bỏ qua
            Unreviewed("s1"),                        // chưa review: bỏ qua
            Reviewed("s1", 5, userId: "someone-else"),   // không phải của người gọi
        }, ("s1", "Chiến lược 1"));

        var result = await Sut().Handle(new GetStrategyExpectancyQuery { UserId = "u1" }, CancellationToken.None);

        result.Total.N.Should().Be(2);
        result.Strategies.Single().N.Should().Be(2);
    }

    [Fact]
    public async Task open_review_excluded_from_expectancy()
    {
        // Review còn cổ phiếu chưa bán: R chỉ của phần đã bán, không đại diện cả chiến dịch → không vào mẫu.
        var open = Reviewed("s1", 5);
        open.ReviewData!.OpenQuantity = 500m;
        var closed = Reviewed("s1", 1);
        closed.ReviewData!.OpenQuantity = 0m;           // review mới đã đóng hết
        closed.ReviewData.RealizedR = 1m;               // review mới luôn lưu R khi tính được (null = không tính được, không suy lại)
        var legacy = Reviewed("s1", 3);                 // review cũ: OpenQuantity null → giữ nguyên
        Setup(new[] { open, closed, legacy }, ("s1", "Breakout"));

        var result = await Sut().Handle(new GetStrategyExpectancyQuery { UserId = "u1" }, CancellationToken.None);

        result.Total.N.Should().Be(2);
        result.Total.ExpectancyR.Should().Be(2m);       // (1 + 3) / 2, không có 5
    }

    [Fact]
    public async Task oversold_review_is_skipped_and_its_null_r_never_becomes_a_zero_sample()
    {
        // Hình dạng b4ad04c1: PnL khớp được 0, RealizedR null, có cờ bán vượt. Suy lại từ PnL sẽ ra 0R giả (một mẫu "hoà").
        var oversold = Reviewed("s1", 0);
        oversold.ReviewData!.RealizedR = null;
        oversold.ReviewData.OversoldQuantity = 14_500m;
        oversold.ReviewData.OpenQuantity = 0m;
        oversold.ReviewData.Flags = new List<string> { "thieu-lenh-mua-lien-ket" };
        Setup(new[] { Reviewed("s1", 2), oversold }, ("s1", "Breakout"));

        var result = await Sut().Handle(new GetStrategyExpectancyQuery { UserId = "u1" }, CancellationToken.None);

        result.Total.N.Should().Be(1, "mẫu bán vượt không được tính, kể cả như hoà");
        result.Total.Draws.Should().Be(0);
        result.Total.ExpectancyR.Should().Be(2m);
    }

    [Fact]
    public async Task sell_plan_with_a_stored_realized_r_is_still_excluded()
    {
        // RMath không tính được R cho lệnh bán, nhưng một review đã LƯU RealizedR thì RMath trả luôn giá trị đó.
        // Chỉ bộ lọc Buy của handler chặn được ca này.
        var sell = Reviewed("s1", 3, direction: "Sell");
        sell.ReviewData!.RealizedR = 3m;
        sell.ReviewData.RiskBasis = "chot-ke-hoach";
        Setup(new[] { Reviewed("s1", 1), sell }, ("s1", "Breakout"));

        var result = await Sut().Handle(new GetStrategyExpectancyQuery { UserId = "u1" }, CancellationToken.None);

        result.Total.N.Should().Be(1, "chiến dịch lệnh bán chưa hỗ trợ trong thống kê R");
        result.Total.ExpectancyR.Should().Be(1m);
    }

    [Fact]
    public async Task soft_deleted_plans_are_excluded()
    {
        var deleted = Reviewed("s1", 4);
        deleted.SoftDelete();
        Setup(new[] { Reviewed("s1", 1), deleted }, ("s1", "Breakout"));

        var result = await Sut().Handle(new GetStrategyExpectancyQuery { UserId = "u1" }, CancellationToken.None);

        result.Total.N.Should().Be(1);
    }

    [Fact]
    public async Task another_users_plan_with_a_stored_realized_r_is_excluded_even_if_the_repository_returns_it()
    {
        var foreign = Reviewed("s1", 9, userId: "someone-else");
        foreign.ReviewData!.RealizedR = 9m;
        Setup(new[] { Reviewed("s1", 1), foreign }, ("s1", "Breakout"));

        var result = await Sut().Handle(new GetStrategyExpectancyQuery { UserId = "u1" }, CancellationToken.None);

        result.Total.N.Should().Be(1);
        result.Total.ExpectancyR.Should().Be(1m);
    }

    [Fact]
    public async Task groups_by_strategy_with_none_bucket()
    {
        Setup(new[]
        {
            Reviewed("s1", 2), Reviewed("s1", -1),
            Reviewed("s2", 1),
            Reviewed(null, -1), Reviewed(null, 2), Reviewed(null, 0),
        }, ("s1", "Breakout"), ("s2", "Pullback"));

        var result = await Sut().Handle(new GetStrategyExpectancyQuery { UserId = "u1" }, CancellationToken.None);

        result.Strategies.Select(s => (s.StrategyName, s.N)).Should().BeEquivalentTo(new[]
        {
            ("Breakout", 2), ("Pullback", 1), ("Không gắn chiến lược", 3),
        });
        result.Strategies.Single(s => s.StrategyId == null).StrategyName.Should().Be("Không gắn chiến lược");
        result.Total.N.Should().Be(6, "nhóm không gắn chiến lược vẫn tính trong tổng");
    }

    [Fact]
    public async Task strategy_that_no_longer_exists_keeps_its_own_bucket()
    {
        Setup(new[] { Reviewed("gone", 1) });

        var result = await Sut().Handle(new GetStrategyExpectancyQuery { UserId = "u1" }, CancellationToken.None);

        result.Strategies.Single().StrategyId.Should().Be("gone");
        result.Strategies.Single().StrategyName.Should().Be("Chiến lược không còn tồn tại");
    }

    [Fact]
    public async Task pf_null_when_no_losses()
    {
        Setup(new[] { Reviewed("s1", 1), Reviewed("s1", 2) }, ("s1", "Breakout"));

        var result = await Sut().Handle(new GetStrategyExpectancyQuery { UserId = "u1" }, CancellationToken.None);

        result.Strategies.Single().ProfitFactorR.Should().BeNull();
        result.Strategies.Single().ExpectancyR.Should().Be(1.5m);
    }

    [Fact]
    public async Task n0_all_null()
    {
        Setup(Array.Empty<TradePlan>());

        var result = await Sut().Handle(new GetStrategyExpectancyQuery { UserId = "u1" }, CancellationToken.None);

        result.Strategies.Should().BeEmpty();
        result.Total.N.Should().Be(0);
        result.Total.ExpectancyR.Should().BeNull();
        result.Total.WinRate.Should().BeNull();
    }

    [Fact]
    public async Task plans_without_a_computable_r_are_skipped_not_counted_as_zero()
    {
        var noRisk = new TradePlan("u1", "VNM", "Buy", 100m, 100m, 130m, 100,
            thesis: "Luận điểm mẫu đủ dài cho test kỳ vọng R");
        noRisk.MarkReady();
        noRisk.MarkInProgress();
        noRisk.Execute("t1");
        noRisk.MarkReviewed(new CampaignReviewData { PnLAmount = 500m });
        Setup(new[] { Reviewed("s1", 2), noRisk });

        var result = await Sut().Handle(new GetStrategyExpectancyQuery { UserId = "u1" }, CancellationToken.None);

        result.Total.N.Should().Be(1, "không có 1R thì không có R: loại khỏi mẫu chứ không tính 0R");
    }

    [Fact]
    public async Task caller_id_is_passed_to_both_repositories()
    {
        Setup(Array.Empty<TradePlan>());

        await Sut().Handle(new GetStrategyExpectancyQuery { UserId = "u1" }, CancellationToken.None);

        _plans.Verify(r => r.GetByUserIdAsync("u1", It.IsAny<CancellationToken>()), Times.Once);
        _strategies.Verify(r => r.GetByUserIdAsync("u1", It.IsAny<CancellationToken>()), Times.Once);
        _plans.VerifyNoOtherCalls();
    }

    // ---------- P1b: tách theo trạng thái cổng kỳ vọng (FIFO #23)

    private const string OverrideReason = "Chấp nhận kỳ vọng âm vì đây là lệnh thử nghiệm quy mô nhỏ";

    private static OutcomeScenario Sc(string label, decimal p, decimal exit) => new() { Label = label, ProbabilityPercent = p, ExitPrice = exit };
    private static List<OutcomeScenario> Pos() => new() { Sc("Thắng", 60m, 120m), Sc("Thua", 40m, 90m) };
    private static List<OutcomeScenario> Neg() => new() { Sc("Thắng", 20m, 120m), Sc("Thua", 80m, 90m) };

    private enum Gate { Passed, Overridden, Skipped, NoData }

    private static TradePlan Closed(Gate gate, double r, string symbol = "VNM", string? reason = null)
    {
        var plan = new TradePlan("u1", symbol, "Buy", 100m, 90m, 130m, 100, thesis: "Luận điểm mẫu đủ dài cho test kỳ vọng R");
        switch (gate)
        {
            case Gate.Passed: plan.SetOutcomeScenarios(Pos()); plan.MarkReadyWithEvGate(null); break;
            case Gate.Overridden: plan.SetOutcomeScenarios(Neg()); plan.MarkReadyWithEvGate(reason ?? OverrideReason); break;
            case Gate.Skipped: plan.SetOutcomeScenarios(Neg()); plan.MarkReady(); break;
            case Gate.NoData: plan.MarkReady(); break;
        }
        plan.MarkInProgress();
        plan.Execute("t1");
        plan.MarkReviewed(new CampaignReviewData { PnLAmount = (decimal)r * 1_000m });
        if (gate == Gate.NoData)
        {
            // kế hoạch cũ: trước khi có ước lượng và cổng nên không có cờ nào
            typeof(TradePlan).GetProperty(nameof(TradePlan.EvGateSkipped))!.SetValue(plan, false);
        }
        return plan;
    }

    [Fact]
    public async Task ev_status_splits_every_closed_plan_into_exactly_one_bucket_and_the_counts_add_up_to_total()
    {
        Setup(new[]
        {
            Closed(Gate.Passed, 2), Closed(Gate.Passed, -1), Closed(Gate.Passed, 3),
            Closed(Gate.Overridden, -1), Closed(Gate.Overridden, 2),
            Closed(Gate.Skipped, -1),
            Closed(Gate.NoData, 1),
        });

        var r = await Sut().Handle(new GetStrategyExpectancyQuery { UserId = "u1" }, CancellationToken.None);

        r.EvStatus.Passed.N.Should().Be(3);
        r.EvStatus.Overridden.N.Should().Be(2);
        r.EvStatus.Skipped.N.Should().Be(1);
        r.EvStatus.NoGateData.N.Should().Be(1);
        (r.EvStatus.Passed.N + r.EvStatus.Overridden.N + r.EvStatus.Skipped.N + r.EvStatus.NoGateData.N).Should().Be(r.Total.N);
    }

    [Fact]
    public async Task each_bucket_reports_wins_losses_win_rate_average_r_and_total_r()
    {
        Setup(new[] { Closed(Gate.Passed, 2), Closed(Gate.Passed, -1), Closed(Gate.Passed, 3), Closed(Gate.Overridden, -1), Closed(Gate.Overridden, -1) });

        var r = await Sut().Handle(new GetStrategyExpectancyQuery { UserId = "u1" }, CancellationToken.None);

        var passed = r.EvStatus.Passed;
        passed.Wins.Should().Be(2);
        passed.Losses.Should().Be(1);
        passed.Draws.Should().Be(0);
        passed.WinRate.Should().BeApproximately(2m / 3m, 0.0001m);
        passed.TotalR.Should().Be(4m);
        passed.AvgR.Should().BeApproximately(4m / 3m, 0.0001m);
        var overridden = r.EvStatus.Overridden;
        overridden.WinRate.Should().Be(0m);
        overridden.TotalR.Should().Be(-2m);
        overridden.AvgR.Should().Be(-1m);
    }

    [Fact]
    public async Task an_empty_bucket_has_n_zero_and_absent_numbers_never_zeros()
    {
        Setup(new[] { Closed(Gate.Passed, 2) });

        var r = await Sut().Handle(new GetStrategyExpectancyQuery { UserId = "u1" }, CancellationToken.None);

        var empty = r.EvStatus.Skipped;
        empty.N.Should().Be(0);
        empty.WinRate.Should().BeNull();
        empty.AvgR.Should().BeNull();
        empty.TotalR.Should().BeNull();
    }

    [Fact]
    public async Task a_bucket_with_only_draws_has_no_win_rate_but_has_its_totals()
    {
        Setup(new[] { Closed(Gate.Skipped, 0.05) });

        var r = await Sut().Handle(new GetStrategyExpectancyQuery { UserId = "u1" }, CancellationToken.None);

        r.EvStatus.Skipped.N.Should().Be(1);
        r.EvStatus.Skipped.Draws.Should().Be(1);
        r.EvStatus.Skipped.WinRate.Should().BeNull("chưa có lệnh thắng hay thua");
        r.EvStatus.Skipped.TotalR.Should().BeApproximately(0.05m, 0.0001m);
    }

    [Fact]
    public async Task override_reasons_list_only_overridden_plans_with_symbol_reason_and_r_capped()
    {
        var plans = new List<TradePlan> { Closed(Gate.Passed, 2, "AAA"), Closed(Gate.Skipped, -1, "BBB") };
        for (var i = 0; i < EvStatusBreakdownDto.MaxReasons + 5; i++)
            plans.Add(Closed(Gate.Overridden, i % 2 == 0 ? 1 : -1, $"S{i:000}", $"Lý do vượt cổng số {i:000} đủ dài"));
        Setup(plans);

        var r = await Sut().Handle(new GetStrategyExpectancyQuery { UserId = "u1" }, CancellationToken.None);

        r.EvStatus.OverrideReasons.Should().HaveCount(EvStatusBreakdownDto.MaxReasons);
        r.EvStatus.OverrideReasons.Should().OnlyContain(x => x.Reason.StartsWith("Lý do vượt cổng") && x.Symbol.StartsWith("S") && x.PlanId.Length > 0);
        r.EvStatus.Overridden.N.Should().Be(EvStatusBreakdownDto.MaxReasons + 5, "danh sách bị cắt nhưng thống kê nhóm vẫn đủ");
        r.EvStatus.OverrideReasons.Select(x => x.Symbol).Should().NotContain(new[] { "AAA", "BBB" });
        EvStatusBreakdownDto.MaxReasons.Should().Be(50);
    }

    private static void SetUpdatedAt(TradePlan plan, DateTime at)
        => typeof(TradePlan).GetProperty(nameof(TradePlan.UpdatedAt))!.SetValue(plan, at);

    [Fact]
    public async Task override_reasons_are_listed_newest_first_by_the_plan_update_time_whatever_order_the_plans_arrive_in()
    {
        var oldest = Closed(Gate.Overridden, 1, "OLD", "Lý do cũ nhất của kế hoạch OLD");
        var middle = Closed(Gate.Overridden, 1, "MID", "Lý do ở giữa của kế hoạch MID");
        var newest = Closed(Gate.Overridden, 1, "NEW", "Lý do mới nhất của kế hoạch NEW");
        SetUpdatedAt(oldest, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        SetUpdatedAt(middle, new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc));
        SetUpdatedAt(newest, new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc));
        Setup(new[] { middle, oldest, newest });   // thứ tự đến lộn xộn

        var r = await Sut().Handle(new GetStrategyExpectancyQuery { UserId = "u1" }, CancellationToken.None);

        r.EvStatus.OverrideReasons.Select(x => x.Symbol).Should().Equal("NEW", "MID", "OLD");
    }

    [Fact]
    public async Task a_padded_reason_stored_on_the_plan_is_output_trimmed_even_when_the_domain_did_not_trim_it()
    {
        var plan = Closed(Gate.Overridden, 2.5, "VNM", "Lý do gốc đủ dài mười ký tự");
        typeof(TradePlan).GetProperty(nameof(TradePlan.EvGateReason))!.SetValue(plan, "   Lý do có khoảng trắng thừa \t");
        Setup(new[] { plan });

        var r = await Sut().Handle(new GetStrategyExpectancyQuery { UserId = "u1" }, CancellationToken.None);

        r.EvStatus.OverrideReasons.Single().Reason.Should().Be("Lý do có khoảng trắng thừa");
    }

    [Fact]
    public async Task a_whitespace_only_reason_set_directly_is_not_overridden_and_is_not_listed()
    {
        var plan = Closed(Gate.NoData, 1, "VNM");
        typeof(TradePlan).GetProperty(nameof(TradePlan.EvGateReason))!.SetValue(plan, "    ");
        Setup(new[] { plan });

        var r = await Sut().Handle(new GetStrategyExpectancyQuery { UserId = "u1" }, CancellationToken.None);

        r.EvStatus.Overridden.N.Should().Be(0);
        r.EvStatus.NoGateData.N.Should().Be(1);
        r.EvStatus.OverrideReasons.Should().BeEmpty();
    }

    [Fact]
    public async Task a_stale_reason_with_a_locked_ev_above_zero_counts_as_passed_and_is_not_in_the_override_reasons()
    {
        var stale = new TradePlan("u1", "STALE", "Buy", 100m, 90m, 130m, 100, thesis: "Luận điểm mẫu đủ dài cho test kỳ vọng R");
        stale.SetOutcomeScenarios(Neg());
        stale.MarkReadyWithEvGate(OverrideReason);
        stale.SetOutcomeScenarios(Pos());   // sửa kịch bản khi đang Sẵn sàng: EV lúc khoá > 0
        stale.MarkInProgress();
        stale.Execute("t1");
        stale.MarkReviewed(new CampaignReviewData { PnLAmount = 1_000m });
        Setup(new[] { stale, Closed(Gate.Overridden, -1, "REAL", "Lý do thật vì EV âm lúc khoá") });

        var r = await Sut().Handle(new GetStrategyExpectancyQuery { UserId = "u1" }, CancellationToken.None);

        r.EvStatus.Passed.N.Should().Be(1, "kế hoạch vào lệnh với EV > 0");
        r.EvStatus.Overridden.N.Should().Be(1);
        r.EvStatus.OverrideReasons.Select(x => x.Symbol).Should().Equal("REAL");
    }

    [Fact]
    public async Task override_reason_text_is_trimmed_and_carries_the_realized_r()
    {
        Setup(new[] { Closed(Gate.Overridden, 2.5, "VNM", "   Lý do có khoảng trắng thừa đầu cuối   ") });

        var r = await Sut().Handle(new GetStrategyExpectancyQuery { UserId = "u1" }, CancellationToken.None);

        var x = r.EvStatus.OverrideReasons.Single();
        x.Reason.Should().Be("Lý do có khoảng trắng thừa đầu cuối");
        x.RealizedR.Should().Be(2.5m);
    }

    [Fact]
    public async Task ev_status_only_counts_the_same_plans_as_the_total_unreviewed_and_sell_plans_stay_out()
    {
        var sell = new TradePlan("u1", "VNM", "Sell", 100m, 110m, 70m, 100, thesis: "Luận điểm mẫu đủ dài cho test kỳ vọng R");
        sell.MarkReady(); sell.MarkInProgress(); sell.Execute("t1");
        sell.MarkReviewed(new CampaignReviewData { PnLAmount = 3_000m });
        Setup(new[] { Closed(Gate.Passed, 1), Unreviewed("s1"), sell, Closed(Gate.Overridden, 1, "VNM", OverrideReason) });

        var r = await Sut().Handle(new GetStrategyExpectancyQuery { UserId = "u1" }, CancellationToken.None);

        r.Total.N.Should().Be(2);
        (r.EvStatus.Passed.N + r.EvStatus.Overridden.N + r.EvStatus.Skipped.N + r.EvStatus.NoGateData.N).Should().Be(2);
    }

    [Fact]
    public void the_breakdown_dtos_expose_exactly_the_agreed_fields()
    {
        typeof(EvStatusBreakdownDto).GetProperties().Select(p => p.Name).Should().BeEquivalentTo("Passed", "Overridden", "Skipped", "NoGateData", "OverrideReasons");
        typeof(EvStatusBucketDto).GetProperties().Select(p => p.Name).Should().BeEquivalentTo("N", "Wins", "Losses", "Draws", "WinRate", "AvgR", "TotalR");
        typeof(OverrideReasonDto).GetProperties().Select(p => p.Name).Should().BeEquivalentTo("PlanId", "Symbol", "Reason", "RealizedR");
        typeof(StrategyExpectancyDto).GetProperties().Select(p => p.Name).Should().BeEquivalentTo("Total", "Strategies", "EvStatus");
    }

    [Fact]
    public async Task no_closed_plans_gives_an_all_empty_breakdown()
    {
        Setup(Array.Empty<TradePlan>());

        var r = await Sut().Handle(new GetStrategyExpectancyQuery { UserId = "u1" }, CancellationToken.None);

        r.EvStatus.Passed.N.Should().Be(0);
        r.EvStatus.OverrideReasons.Should().BeEmpty();
    }
}
