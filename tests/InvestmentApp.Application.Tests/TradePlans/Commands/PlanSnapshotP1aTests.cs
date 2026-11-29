using FluentAssertions;
using InvestmentApp.Application.CompanyDossiers.Gate;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.TradePlans.Commands.CreateTradePlan;
using InvestmentApp.Application.TradePlans.Commands.ExecuteLot;
using InvestmentApp.Application.TradePlans.Commands.UpdateTradePlan;
using InvestmentApp.Application.TradePlans.Commands.UpdateTradePlanStatus;
using InvestmentApp.Application.TradePlans.Queries.GetKellyFromHistory;
using InvestmentApp.Application.TradePlans.Queries.GetStrategyExpectancy;
using InvestmentApp.Application.TradePlans.Queries.GetTradePlans;
using InvestmentApp.Application.TradePlans.Services;
using InvestmentApp.Domain.Entities;
using InvestmentApp.Domain.Services;
using MediatR;
using Moq;

namespace InvestmentApp.Application.Tests.TradePlans.Commands;

/// <summary>P1a (FIFO #23): chụp MoodAtReady/KellyAtLock, mục đích và giả thuyết trên mọi đường chốt và khớp lệnh.</summary>
public class PlanSnapshotP1aTests
{
    private const string Me = "u1";
    private const string Hyp = "Thử xem vào lệnh theo nến đảo chiều có hiệu quả không";

    private readonly Mock<ITradePlanRepository> _plans = new();
    private readonly Mock<ITradeRepository> _trades = new();
    private readonly Mock<IPortfolioRepository> _portfolios = new();
    private readonly Mock<IMoodCheckInRepository> _mood = new();
    private readonly Mock<IMediator> _mediator = new();
    private readonly FakeTime _time = new(new DateTimeOffset(2026, 11, 30, 3, 0, 0, TimeSpan.Zero));   // 10:00 giờ VN, thứ Hai 30/11

    private sealed class FakeTime(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan by) => _now += by;
    }

    private PlanSnapshotCapture Capture() => new(_mood.Object, _mediator.Object, _time);

    private static List<OutcomeScenario> Positive() => new()
    {
        new() { Label = "Thắng", ProbabilityPercent = 60m, ExitPrice = 120m },
        new() { Label = "Thua", ProbabilityPercent = 40m, ExitPrice = 90m },
    };

    private TradePlan Draft(bool withScenarios = true, bool withLots = false, string? strategyId = null)
    {
        var plan = new TradePlan(Me, "VNM", "Buy", 100m, 90m, 130m, 100, strategyId: strategyId, thesis: "Luận điểm mẫu đủ dài cho test ảnh chụp");
        if (withLots)
            plan.SetLots(EntryMode.ScalingIn, new List<PlanLot> { new() { LotNumber = 1, PlannedPrice = 100m, PlannedQuantity = 50 }, new() { LotNumber = 2, PlannedPrice = 100m, PlannedQuantity = 50 } });
        if (withScenarios) plan.SetOutcomeScenarios(Positive());
        _plans.Setup(r => r.GetByIdAsync(plan.Id, It.IsAny<CancellationToken>())).ReturnsAsync(plan);
        _plans.Setup(r => r.UpdateAsync(It.IsAny<TradePlan>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        return plan;
    }

    private void TodaysMood(MoodState? mood)
    {
        _mood.Setup(m => m.GetByUserAndDateAsync(Me, "2026-11-30", It.IsAny<CancellationToken>()))
            .ReturnsAsync(mood == null ? null : MoodCheckIn.Create(Me, "2026-11-30", mood.Value, DateTime.UtcNow));
    }

    private void Kelly(int n, decimal? lower = 0.45m, decimal? half = 0.1m)
        => _mediator.Setup(m => m.Send(It.IsAny<GetKellyFromHistoryQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ConservativeKelly(n, lower, 1.5m, half == null ? null : half * 2, half, null));

    private Task Status(TradePlan plan, string status, string? tradeId = null, string? purpose = null, string? hypothesis = null, string? reason = null)
        => new UpdateTradePlanStatusCommandHandler(_plans.Object, _trades.Object, _portfolios.Object, null, Capture())
            .Handle(new UpdateTradePlanStatusCommand { Id = plan.Id, UserId = Me, Status = status, TradeId = tradeId, Purpose = purpose, Hypothesis = hypothesis, EvGateReason = reason }, default);

    // ---------- dịch vụ chụp

    [Theory]
    [InlineData(MoodState.Calm)]
    [InlineData(MoodState.Fomo)]
    [InlineData(MoodState.Fear)]
    [InlineData(MoodState.Revenge)]
    public async Task mood_is_copied_from_todays_check_in_by_the_vietnam_date(MoodState mood)
    {
        var plan = Draft();
        TodaysMood(mood);

        await Capture().CaptureMoodAsync(plan, default);

        plan.MoodAtReady.Should().Be(mood);
    }

    [Fact]
    public async Task mood_is_null_when_there_is_no_check_in_today_and_a_yesterday_check_in_is_not_used()
    {
        var plan = Draft();
        TodaysMood(null);
        _mood.Setup(m => m.GetByUserAndDateAsync(Me, "2026-11-29", It.IsAny<CancellationToken>()))
            .ReturnsAsync(MoodCheckIn.Create(Me, "2026-11-29", MoodState.Fomo, DateTime.UtcNow));

        await Capture().CaptureMoodAsync(plan, default);

        plan.MoodAtReady.Should().BeNull();
        _mood.Verify(m => m.GetByUserAndDateAsync(Me, "2026-11-29", It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task the_date_key_uses_vietnam_time_not_utc()
    {
        var plan = Draft();
        var late = new FakeTime(new DateTimeOffset(2026, 11, 29, 18, 30, 0, TimeSpan.Zero));   // 01:30 ngày 30/11 giờ VN
        _mood.Setup(m => m.GetByUserAndDateAsync(Me, "2026-11-30", It.IsAny<CancellationToken>()))
            .ReturnsAsync(MoodCheckIn.Create(Me, "2026-11-30", MoodState.Fear, DateTime.UtcNow));

        await new PlanSnapshotCapture(_mood.Object, _mediator.Object, late).CaptureMoodAsync(plan, default);

        plan.MoodAtReady.Should().Be(MoodState.Fear);
    }

    [Fact]
    public async Task a_failing_mood_source_leaves_null_and_never_throws()
    {
        var plan = Draft();
        _mood.Setup(m => m.GetByUserAndDateAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("mongo"));

        await FluentActions.Awaiting(() => Capture().CaptureMoodAsync(plan, default)).Should().NotThrowAsync();
        plan.MoodAtReady.Should().BeNull();
    }

    [Fact]
    public async Task kelly_below_20_trades_is_null()
    {
        var plan = Draft();
        Kelly(n: 19, lower: null, half: null);

        await Capture().CaptureKellyAsync(plan, default);

        plan.KellyAtLock.Should().BeNull();
    }

    [Fact]
    public async Task kelly_at_exactly_20_trades_is_captured_with_n_suggestion_and_wilson_lower_bound()
    {
        var plan = Draft();
        Kelly(n: 20, lower: 0.42m, half: 0.08m);

        await Capture().CaptureKellyAsync(plan, default);

        plan.KellyAtLock.Should().NotBeNull();
        plan.KellyAtLock!.N.Should().Be(20);
        plan.KellyAtLock.SuggestionFraction.Should().Be(0.08m);
        plan.KellyAtLock.WilsonLowerBound.Should().Be(0.42m);
    }

    [Fact]
    public async Task enough_trades_but_no_edge_keeps_the_snapshot_with_a_null_suggestion()
    {
        var plan = Draft();
        Kelly(n: 30, lower: 0.30m, half: null);

        await Capture().CaptureKellyAsync(plan, default);

        plan.KellyAtLock!.N.Should().Be(30);
        plan.KellyAtLock.SuggestionFraction.Should().BeNull();
    }

    [Fact]
    public async Task kelly_is_asked_for_the_plans_own_strategy()
    {
        var plan = Draft(strategyId: "s9");
        Kelly(n: 25);

        await Capture().CaptureKellyAsync(plan, default);

        _mediator.Verify(m => m.Send(It.Is<GetKellyFromHistoryQuery>(q => q.UserId == Me && q.StrategyId == "s9"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task a_failing_kelly_source_leaves_null_and_never_blocks_the_fill()
    {
        var plan = Draft();
        _mediator.Setup(m => m.Send(It.IsAny<GetKellyFromHistoryQuery>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("boom"));

        await FluentActions.Awaiting(() => Capture().CaptureKellyAsync(plan, default)).Should().NotThrowAsync();
        plan.KellyAtLock.Should().BeNull();
    }

    [Fact]
    public async Task a_cancelled_request_is_not_swallowed()
    {
        var plan = Draft();
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        _mediator.Setup(m => m.Send(It.IsAny<GetKellyFromHistoryQuery>(), It.IsAny<CancellationToken>())).ThrowsAsync(new OperationCanceledException(cts.Token));

        await FluentActions.Awaiting(() => Capture().CaptureKellyAsync(plan, cts.Token)).Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task once_locked_the_service_asks_nothing_and_changes_nothing()
    {
        var plan = Draft();
        plan.MarkReady();
        plan.MarkInProgress();

        await Capture().BeforeFillAsync(plan, default);

        _mediator.VerifyNoOtherCalls();
        _mood.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task before_fill_on_a_ready_plan_keeps_the_mood_taken_at_ready_and_only_adds_kelly()
    {
        var plan = Draft();
        plan.MarkReady();
        plan.CaptureMoodAtReady(MoodState.Calm);
        TodaysMood(MoodState.Fomo);   // tâm trạng lúc khớp khác: không được ghi đè
        Kelly(n: 25);

        await Capture().BeforeFillAsync(plan, default);

        plan.MoodAtReady.Should().Be(MoodState.Calm);
        plan.KellyAtLock.Should().NotBeNull();
    }

    // ---------- đường Ready

    [Fact]
    public async Task status_ready_sets_purpose_hypothesis_and_captures_mood_but_not_kelly()
    {
        var plan = Draft();
        TodaysMood(MoodState.Fomo);
        Kelly(n: 25);

        await Status(plan, "ready", purpose: "Experiment", hypothesis: Hyp);

        plan.Purpose.Should().Be(PlanPurpose.Experiment);
        plan.Hypothesis.Should().Be(Hyp);
        plan.MoodAtReady.Should().Be(MoodState.Fomo);
        plan.KellyAtLock.Should().BeNull("Kelly chụp lúc khoá ở lần khớp đầu, không phải lúc Ready");
        plan.SnapshotLockedAt.Should().BeNull();
    }

    [Fact]
    public async Task status_ready_with_experiment_and_no_hypothesis_is_refused_and_nothing_is_saved()
    {
        var plan = Draft();

        var act = () => Status(plan, "ready", purpose: "Experiment", hypothesis: null);

        await act.Should().ThrowAsync<ArgumentException>();
        plan.Status.Should().Be(TradePlanStatus.Draft);
        _plans.Verify(r => r.UpdateAsync(It.IsAny<TradePlan>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task an_unknown_purpose_is_refused_with_a_clear_message()
    {
        var plan = Draft();

        var act = () => Status(plan, "ready", purpose: "Gamble");

        (await act.Should().ThrowAsync<ArgumentException>()).Which.Message.Should().Contain("Core hoặc Experiment");
    }

    [Fact]
    public async Task status_ready_without_purpose_keeps_core_and_still_captures_mood()
    {
        var plan = Draft();
        TodaysMood(MoodState.Calm);

        await Status(plan, "ready");

        plan.Purpose.Should().Be(PlanPurpose.Core);
        plan.MoodAtReady.Should().Be(MoodState.Calm);
    }

    // ---------- đường khớp lệnh: khoá cùng lúc

    [Theory]
    [InlineData("inprogress")]
    [InlineData("in_progress")]
    public async Task recording_a_fill_from_draft_captures_mood_and_kelly_then_locks_everything(string status)
    {
        var plan = Draft();
        TodaysMood(MoodState.Revenge);
        Kelly(n: 40, lower: 0.5m, half: 0.12m);

        await Status(plan, status);

        plan.Status.Should().Be(TradePlanStatus.InProgress);
        plan.MoodAtReady.Should().Be(MoodState.Revenge);
        plan.KellyAtLock!.N.Should().Be(40);
        plan.SnapshotLockedAt.Should().NotBeNull();
        plan.SnapshotLockedAt.Should().BeCloseTo(plan.InitialRisk!.LockedAt!.Value, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task recording_a_fill_with_the_executed_status_locks_the_snapshot_too()
    {
        var plan = Draft();
        TodaysMood(MoodState.Calm);
        Kelly(n: 21);
        _trades.Setup(t => t.GetByIdAsync("t1", It.IsAny<CancellationToken>())).ReturnsAsync((Trade?)null);

        await Status(plan, "executed", tradeId: "t1");

        plan.Status.Should().Be(TradePlanStatus.Executed);
        plan.MoodAtReady.Should().Be(MoodState.Calm);
        plan.KellyAtLock!.N.Should().Be(21);
        plan.SnapshotLockedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task the_lot_path_captures_before_the_first_lot_and_never_again()
    {
        var plan = Draft(withLots: true);
        plan.MarkReady();
        TodaysMood(MoodState.Calm);
        Kelly(n: 30);
        var handler = new ExecuteLotCommandHandler(_plans.Object, _trades.Object, _portfolios.Object, Capture());

        await handler.Handle(new ExecuteLotCommand { PlanId = plan.Id, UserId = Me, LotNumber = 1, TradeId = "t1", ActualPrice = 100m }, default);
        var after1 = plan.KellyAtLock;
        Kelly(n: 99);
        await handler.Handle(new ExecuteLotCommand { PlanId = plan.Id, UserId = Me, LotNumber = 2, TradeId = "t2", ActualPrice = 100m }, default);

        plan.KellyAtLock.Should().BeSameAs(after1);
        plan.KellyAtLock!.N.Should().Be(30);
        _mediator.Verify(m => m.Send(It.IsAny<GetKellyFromHistoryQuery>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    // ---------- tạo mới

    private async Task<TradePlan> Create(CreateTradePlanCommand cmd)
    {
        TradePlan? saved = null;
        _plans.Setup(r => r.AddAsync(It.IsAny<TradePlan>(), It.IsAny<CancellationToken>())).Callback<TradePlan, CancellationToken>((p, _) => saved = p);
        await new CreateTradePlanCommandHandler(_plans.Object, _trades.Object, _portfolios.Object, Mock.Of<IStrategyRepository>(), Mock.Of<ICompanyDossierGate>(), null, Capture())
            .Handle(cmd, default);
        return saved!;
    }

    private static CreateTradePlanCommand Cmd(string? status = null, string? purpose = null, string? hypothesis = null, string? tradeId = null) => new()
    {
        UserId = Me, Symbol = "VNM", Direction = "Buy", EntryPrice = 100m, StopLoss = 90m, Target = 130m, Quantity = 100,
        Thesis = "Luận điểm mẫu đủ dài cho test ảnh chụp", Status = status, Purpose = purpose, Hypothesis = hypothesis, TradeId = tradeId,
        Scenarios = new List<OutcomeScenarioDto> { new() { Label = "Thắng", ProbabilityPercent = 60m, ExitPrice = 120m }, new() { Label = "Thua", ProbabilityPercent = 40m, ExitPrice = 90m } }
    };

    [Fact]
    public async Task create_as_ready_with_an_experiment_stores_purpose_and_the_mood()
    {
        TodaysMood(MoodState.Fear);

        var plan = await Create(Cmd("Ready", "experiment", Hyp));

        plan.Purpose.Should().Be(PlanPurpose.Experiment);
        plan.Hypothesis.Should().Be(Hyp);
        plan.MoodAtReady.Should().Be(MoodState.Fear);
        plan.KellyAtLock.Should().BeNull();
    }

    [Fact]
    public async Task create_as_executed_locks_the_whole_snapshot()
    {
        TodaysMood(MoodState.Calm);
        Kelly(n: 25);
        _trades.Setup(t => t.GetByIdAsync("t1", It.IsAny<CancellationToken>())).ReturnsAsync((Trade?)null);

        var plan = await Create(Cmd("Executed", tradeId: "t1"));

        plan.MoodAtReady.Should().Be(MoodState.Calm);
        plan.KellyAtLock!.N.Should().Be(25);
        plan.SnapshotLockedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task create_as_a_draft_captures_nothing_and_defaults_to_core()
    {
        var plan = await Create(Cmd());

        plan.Purpose.Should().Be(PlanPurpose.Core);
        plan.MoodAtReady.Should().BeNull();
        plan.KellyAtLock.Should().BeNull();
        _mediator.VerifyNoOtherCalls();
    }

    // ---------- sửa kế hoạch

    private Task Update(TradePlan plan, string? purpose, string? hypothesis)
        => new UpdateTradePlanCommandHandler(_plans.Object, Mock.Of<IPortfolioRepository>(), Mock.Of<IStrategyRepository>(), Mock.Of<ICompanyDossierGate>())
            .Handle(new UpdateTradePlanCommand { Id = plan.Id, UserId = Me, Purpose = purpose, Hypothesis = hypothesis }, default);

    [Fact]
    public async Task update_can_change_purpose_before_the_first_fill()
    {
        var plan = Draft();

        await Update(plan, "Experiment", Hyp);

        plan.Purpose.Should().Be(PlanPurpose.Experiment);
        plan.Hypothesis.Should().Be(Hyp);
    }

    [Fact]
    public async Task update_after_the_first_fill_refuses_a_different_purpose()
    {
        var plan = Draft();
        plan.MarkReady();
        plan.MarkInProgress();

        var act = () => Update(plan, "Experiment", Hyp);

        await act.Should().ThrowAsync<InvalidOperationException>();
        plan.Purpose.Should().Be(PlanPurpose.Core);
    }

    [Fact]
    public async Task update_after_the_first_fill_accepts_the_same_values_resent_by_the_form()
    {
        var plan = Draft();
        plan.SetPurpose(PlanPurpose.Experiment, Hyp);
        plan.MarkReady();
        plan.MarkInProgress();

        var act = () => Update(plan, "Experiment", "  " + Hyp + "  ");

        await act.Should().NotThrowAsync("gửi lại đúng giá trị cũ là no-op");
        plan.Hypothesis.Should().Be(Hyp);
    }

    [Fact]
    public async Task update_without_purpose_leaves_it_untouched()
    {
        var plan = Draft();
        plan.SetPurpose(PlanPurpose.Experiment, Hyp);
        plan.MarkReady();
        plan.MarkInProgress();

        await Update(plan, null, null);

        plan.Purpose.Should().Be(PlanPurpose.Experiment);
    }

    // ---------- DTO

    [Fact]
    public async Task the_read_path_exposes_the_new_fields_and_old_plans_read_as_core_with_nulls()
    {
        var locked = Draft();
        locked.SetPurpose(PlanPurpose.Experiment, Hyp);
        TodaysMood(MoodState.Fomo);
        Kelly(n: 25, lower: 0.4m, half: 0.1m);
        await Status(locked, "inprogress");
        var old = new TradePlan(Me, "HPG", "Buy", 100m, 90m, 130m, 100, thesis: "Luận điểm mẫu đủ dài cho test ảnh chụp");
        _plans.Setup(r => r.GetByUserIdAsync(Me, It.IsAny<CancellationToken>())).ReturnsAsync(new List<TradePlan> { locked, old });

        var dtos = (await new GetTradePlansQueryHandler(_plans.Object).Handle(new GetTradePlansQuery { UserId = Me }, default)).ToList();

        var a = dtos.Single(d => d.Symbol == "VNM");
        a.Purpose.Should().Be("Experiment");
        a.Hypothesis.Should().Be(Hyp);
        a.MoodAtReady.Should().Be("Fomo");
        a.KellyAtLock!.N.Should().Be(25);
        a.KellyAtLock.SuggestionFraction.Should().Be(0.1m);
        a.KellyAtLock.WilsonLowerBound.Should().Be(0.4m);
        a.SnapshotLockedAt.Should().NotBeNull();
        var b = dtos.Single(d => d.Symbol == "HPG");
        b.Purpose.Should().Be("Core");
        b.Hypothesis.Should().BeNull();
        b.MoodAtReady.Should().BeNull();
        b.KellyAtLock.Should().BeNull();
        b.SnapshotLockedAt.Should().BeNull();
    }

    [Fact]
    public void the_kelly_dto_exposes_exactly_the_agreed_fields()
        => typeof(KellyAtLockDto).GetProperties().Select(p => p.Name).Should().BeEquivalentTo("N", "SuggestionFraction", "WilsonLowerBound");

    [Fact]
    public void the_plan_dto_gains_exactly_these_snapshot_members_and_no_score_or_verdict()
    {
        var names = typeof(TradePlanDto).GetProperties().Select(p => p.Name).ToList();

        names.Should().Contain(new[] { "Purpose", "Hypothesis", "MoodAtReady", "KellyAtLock", "SnapshotLockedAt" });
        names.Where(n => n.StartsWith("Kelly") || n.StartsWith("Mood") || n.StartsWith("Snapshot")).Should().BeEquivalentTo("MoodAtReady", "KellyAtLock", "SnapshotLockedAt");
        names.Select(n => n.ToLowerInvariant()).Should().NotContain(n => n.Contains("verdict") || n.Contains("recommend"));
    }

    // ---------- loại thử nghiệm đã khoá khỏi đầu vào Kelly

    private static TradePlan Reviewed(PlanPurpose purpose, double r, bool lockedBeforeFill = true)
    {
        var plan = new TradePlan(Me, "VNM", "Buy", 100m, 90m, 130m, 100, thesis: "Luận điểm mẫu đủ dài cho test kỳ vọng R");
        if (purpose == PlanPurpose.Experiment) plan.SetPurpose(PlanPurpose.Experiment, Hyp);
        plan.MarkReady();
        plan.MarkInProgress();
        plan.Execute("t1");
        plan.MarkReviewed(new CampaignReviewData { PnLAmount = (decimal)r * 1_000m });
        return plan;
    }

    [Fact]
    public async Task kelly_input_excludes_locked_experiments_but_the_expectancy_stats_still_count_them()
    {
        var plans = new List<TradePlan> { Reviewed(PlanPurpose.Core, 2), Reviewed(PlanPurpose.Core, -1), Reviewed(PlanPurpose.Experiment, 5), Reviewed(PlanPurpose.Experiment, -1) };
        _plans.Setup(r => r.GetByUserIdAsync(Me, It.IsAny<CancellationToken>())).ReturnsAsync(plans);
        var strategies = Mock.Of<IStrategyRepository>(s => s.GetByUserIdAsync(Me, It.IsAny<CancellationToken>()) == Task.FromResult<IEnumerable<Strategy>>(new List<Strategy>()));
        var handler = new GetStrategyExpectancyQueryHandler(_plans.Object, strategies);

        var all = await handler.Handle(new GetStrategyExpectancyQuery { UserId = Me }, default);
        var kellyInput = await handler.Handle(new GetStrategyExpectancyQuery { UserId = Me, ExcludeLockedExperiments = true }, default);

        all.Total.N.Should().Be(4, "thống kê kỳ vọng vẫn gồm mọi lệnh");
        kellyInput.Total.N.Should().Be(2, "đầu vào Kelly bỏ hai lệnh thử nghiệm");
        kellyInput.Total.Wins.Should().Be(1);
        kellyInput.Total.Losses.Should().Be(1);
    }

    [Fact]
    public async Task the_kelly_query_asks_for_the_exclusion()
    {
        var mediator = new Mock<IMediator>();
        mediator.Setup(m => m.Send(It.IsAny<GetStrategyExpectancyQuery>(), It.IsAny<CancellationToken>())).ReturnsAsync(new StrategyExpectancyDto());

        await new GetKellyFromHistoryQueryHandler(mediator.Object).Handle(new GetKellyFromHistoryQuery { UserId = Me }, default);

        mediator.Verify(m => m.Send(It.Is<GetStrategyExpectancyQuery>(q => q.ExcludeLockedExperiments), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void an_old_experiment_with_no_locked_snapshot_is_not_excluded_even_if_somehow_labelled()
    {
        var plan = new TradePlan(Me, "VNM", "Buy", 100m, 90m, 130m, 100, thesis: "Luận điểm mẫu đủ dài cho test kỳ vọng R");
        plan.SetPurpose(PlanPurpose.Experiment, Hyp);

        plan.IsExcludedFromKellyInput.Should().BeFalse();
    }

    // ---------- vòng review 1 của #237

    [Fact]
    public async Task a_legacy_in_progress_plan_with_no_snapshot_never_gets_a_hindsight_kelly_on_a_later_lot()
    {
        var plan = Draft(withLots: true);
        plan.MarkReady();
        plan.MarkInProgress();
        typeof(TradePlan).GetProperty(nameof(TradePlan.SnapshotLockedAt))!.SetValue(plan, null);   // kế hoạch cũ: đã chạy trước khi có ảnh chụp
        TodaysMood(MoodState.Fomo);
        Kelly(n: 40);

        await new ExecuteLotCommandHandler(_plans.Object, _trades.Object, _portfolios.Object, Capture())
            .Handle(new ExecuteLotCommand { PlanId = plan.Id, UserId = Me, LotNumber = 2, TradeId = "t2", ActualPrice = 100m }, default);

        plan.KellyAtLock.Should().BeNull("không đóng dấu hậu kiến lên kế hoạch đã chạy");
        plan.MoodAtReady.Should().BeNull();
        _mediator.Verify(m => m.Send(It.IsAny<GetKellyFromHistoryQuery>(), It.IsAny<CancellationToken>()), Times.Never);
        _mood.Verify(m => m.GetByUserAndDateAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("inprogress")]
    [InlineData("executed")]
    public async Task a_legacy_in_progress_plan_recorded_through_the_status_path_is_not_stamped_either(string status)
    {
        var plan = Draft();
        plan.MarkReady();
        plan.MarkInProgress();
        typeof(TradePlan).GetProperty(nameof(TradePlan.SnapshotLockedAt))!.SetValue(plan, null);
        TodaysMood(MoodState.Fomo);
        Kelly(n: 40);
        _trades.Setup(t => t.GetByIdAsync("t1", It.IsAny<CancellationToken>())).ReturnsAsync((Trade?)null);

        try { await Status(plan, status, tradeId: "t1"); } catch (InvalidOperationException) { /* inprogress lặp lại bị domain từ chối: không quan trọng */ }

        plan.KellyAtLock.Should().BeNull();
        plan.MoodAtReady.Should().BeNull();
        _mediator.Verify(m => m.Send(It.IsAny<GetKellyFromHistoryQuery>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task before_fill_only_works_on_draft_or_ready_plans()
    {
        foreach (var make in new Func<TradePlan>[]
                 {
                     () => { var p = Draft(); p.MarkReady(); p.MarkInProgress(); p.Execute("t1"); return p; },
                     () => { var p = Draft(); p.MarkReady(); p.MarkInProgress(); return p; },
                 })
        {
            var plan = make();
            typeof(TradePlan).GetProperty(nameof(TradePlan.SnapshotLockedAt))!.SetValue(plan, null);
            await Capture().BeforeFillAsync(plan, default);
            plan.KellyAtLock.Should().BeNull(plan.Status.ToString());
        }
        _mediator.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task resending_ready_on_an_already_ready_plan_does_not_recapture_the_mood_next_day()
    {
        var plan = Draft();
        TodaysMood(MoodState.Calm);
        await Status(plan, "ready");
        plan.MoodAtReady.Should().Be(MoodState.Calm);

        TodaysMood(MoodState.Fomo);   // hôm sau chấm khác, gửi lại ready
        _time.Advance(TimeSpan.FromDays(1));
        await Status(plan, "ready");

        plan.MoodAtReady.Should().Be(MoodState.Calm, "chỉ chụp ở lần chuyển VÀO Sẵn sàng");
    }

    [Fact]
    public async Task create_as_ready_still_captures_the_mood_on_the_transition()
    {
        TodaysMood(MoodState.Fear);

        var plan = await Create(Cmd("Ready"));

        plan.MoodAtReady.Should().Be(MoodState.Fear);
    }

    [Fact]
    public async Task a_missing_or_failing_mood_source_never_overwrites_a_captured_mood_with_null()
    {
        var plan = Draft();
        plan.MarkReady();
        plan.CaptureMoodAtReady(MoodState.Fomo);

        TodaysMood(null);
        await Capture().CaptureMoodAsync(plan, default);
        plan.MoodAtReady.Should().Be(MoodState.Fomo, "chưa chấm hôm nay: giữ giá trị cũ");

        _mood.Setup(m => m.GetByUserAndDateAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("mongo"));
        await Capture().CaptureMoodAsync(plan, default);
        plan.MoodAtReady.Should().Be(MoodState.Fomo, "nguồn lỗi: giữ giá trị cũ");
    }

    [Fact]
    public async Task a_cancelled_request_is_not_swallowed_while_capturing_the_mood()
    {
        var plan = Draft();
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        _mood.Setup(m => m.GetByUserAndDateAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).ThrowsAsync(new OperationCanceledException(cts.Token));

        await FluentActions.Awaiting(() => Capture().CaptureMoodAsync(plan, cts.Token)).Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task the_min_20_guard_applies_to_n_even_when_the_source_returns_a_lower_bound_and_suggestion()
    {
        var plan = Draft();
        Kelly(n: 19, lower: 0.4m, half: 0.1m);

        await Capture().CaptureKellyAsync(plan, default);

        plan.KellyAtLock.Should().BeNull();
    }

    [Theory]
    [InlineData("5")]
    [InlineData("1")]
    [InlineData("-1")]
    [InlineData("0")]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("Core,Experiment")]
    public void a_numeric_or_malformed_purpose_is_refused(string value)
    {
        var plan = Draft();

        var act = () => PlanPurposeInput.Apply(plan, value, null);

        if (string.IsNullOrWhiteSpace(value)) act.Should().NotThrow("trống nghĩa là không đổi");
        else act.Should().Throw<ArgumentException>().Which.Message.Should().Contain("Core hoặc Experiment");
    }

    [Fact]
    public async Task resending_ready_on_a_ready_plan_the_next_day_keeps_the_first_mood_snapshot()
    {
        var plan = Draft();
        TodaysMood(MoodState.Fomo);
        await Status(plan, "ready");
        plan.Status.Should().Be(TradePlanStatus.Ready);
        plan.MoodAtReady.Should().Be(MoodState.Fomo);

        _time.Advance(TimeSpan.FromDays(1));   // 10:00 thứ Ba 01/12 giờ VN, tâm trạng hôm nay đã khác
        _mood.Setup(m => m.GetByUserAndDateAsync(Me, "2026-12-01", It.IsAny<CancellationToken>()))
            .ReturnsAsync(MoodCheckIn.Create(Me, "2026-12-01", MoodState.Calm, DateTime.UtcNow));
        await Status(plan, "ready");

        plan.MoodAtReady.Should().Be(MoodState.Fomo, "chỉ chụp ở lần chuyển VÀO Sẵn sàng; gửi lại ready không được chụp lại");
        _mood.Verify(m => m.GetByUserAndDateAsync(Me, "2026-12-01", It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(" Core ", PlanPurpose.Core)]
    [InlineData("\tcore\n", PlanPurpose.Core)]
    [InlineData("  Experiment  ", PlanPurpose.Experiment)]
    public void a_padded_name_is_accepted_and_trimmed(string value, PlanPurpose expected)
        => PlanPurposeInput.Parse(value).Should().Be(expected);

    [Fact]
    public async Task a_padded_core_on_the_ready_path_is_accepted_as_core()
    {
        var plan = Draft();

        await Status(plan, "ready", purpose: " Core ");

        plan.Purpose.Should().Be(PlanPurpose.Core);
    }

    [Theory]
    [InlineData("Core")]
    [InlineData("core")]
    [InlineData("EXPERIMENT")]
    public void the_two_names_are_accepted_in_any_case(string value)
        => FluentActions.Invoking(() => PlanPurposeInput.Parse(value)).Should().NotThrow();
}
