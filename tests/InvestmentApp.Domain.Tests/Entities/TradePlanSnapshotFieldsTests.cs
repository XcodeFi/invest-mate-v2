using FluentAssertions;
using InvestmentApp.Domain.Entities;

namespace InvestmentApp.Domain.Tests.Entities;

/// <summary>
/// P1a (FIFO #23): ảnh chụp MoodAtReady, KellyAtLock, Purpose + Hypothesis. Khoá cùng lúc với Estimate/InitialRisk ở lần khớp đầu và
/// bất biến sau đó. Kế hoạch cũ đọc ra null, Purpose mặc định Core.
/// </summary>
public class TradePlanSnapshotFieldsTests
{
    private static TradePlan NewPlan(string direction = "Buy")
        => new("u1", "VNM", direction, 100m, 90m, 130m, 100, thesis: "Luận điểm mẫu đủ dài cho test ảnh chụp");

    private static KellyAtLockSnapshot Kelly(int n = 25, decimal? suggestion = 0.1m, decimal lb = 0.45m)
        => new() { N = n, SuggestionFraction = suggestion, WilsonLowerBound = lb };

    private static OutcomeScenario[] Positive() => new[]
    {
        new OutcomeScenario { Label = "Thắng", ProbabilityPercent = 60m, ExitPrice = 120m },
        new OutcomeScenario { Label = "Thua", ProbabilityPercent = 40m, ExitPrice = 90m },
    };

    private static TradePlan LockedByFirstFill(Action<TradePlan>? before = null)
    {
        var plan = NewPlan();
        plan.SetOutcomeScenarios(Positive());
        plan.MarkReady();
        before?.Invoke(plan);
        plan.MarkInProgress();
        return plan;
    }

    // ---------- mặc định và kế hoạch cũ

    [Fact]
    public void a_new_plan_defaults_to_core_with_all_snapshot_fields_null()
    {
        var plan = NewPlan();

        plan.Purpose.Should().Be(PlanPurpose.Core);
        plan.Hypothesis.Should().BeNull();
        plan.MoodAtReady.Should().BeNull();
        plan.KellyAtLock.Should().BeNull();
        plan.SnapshotLockedAt.Should().BeNull();
    }

    [Fact]
    public void an_old_plan_document_without_the_fields_loads_with_nulls_and_core()
    {
        // Tài liệu Mongo cũ không có các trường mới: giải mã qua BSON phải ra null/mặc định, không ném lỗi.
        var doc = new MongoDB.Bson.BsonDocument
        {
            { "_id", "p1" }, { "UserId", "u1" }, { "Symbol", "VNM" }, { "Direction", "Buy" }, { "EntryPrice", "100" },
            { "StopLoss", "90" }, { "Target", "130" }, { "Quantity", 100 }, { "Status", "Draft" }
        };

        var plan = MongoDB.Bson.Serialization.BsonSerializer.Deserialize<TradePlan>(doc);

        plan.Purpose.Should().Be(PlanPurpose.Core);
        plan.Hypothesis.Should().BeNull();
        plan.MoodAtReady.Should().BeNull();
        plan.KellyAtLock.Should().BeNull();
        plan.SnapshotLockedAt.Should().BeNull();
    }

    // ---------- Purpose / Hypothesis

    [Fact]
    public void core_needs_no_hypothesis_and_clears_any_stale_one()
    {
        var plan = NewPlan();
        plan.SetPurpose(PlanPurpose.Experiment, "Thử xem mua theo nến đảo chiều có hiệu quả không");

        plan.SetPurpose(PlanPurpose.Core, "ghi chú thừa");

        plan.Purpose.Should().Be(PlanPurpose.Core);
        plan.Hypothesis.Should().BeNull("Core không giữ giả thuyết");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ngắn quá")]   // 8 ký tự
    public void experiment_requires_a_hypothesis_of_at_least_10_characters(string? hypothesis)
    {
        var plan = NewPlan();

        var act = () => plan.SetPurpose(PlanPurpose.Experiment, hypothesis);

        act.Should().Throw<ArgumentException>().Which.Message.Should().Contain("giả thuyết");
        plan.Purpose.Should().Be(PlanPurpose.Core, "bị từ chối thì không đổi gì");
    }

    [Fact]
    public void experiment_with_exactly_10_characters_is_accepted_and_trimmed()
    {
        var plan = NewPlan();

        plan.SetPurpose(PlanPurpose.Experiment, "  1234567890  ");

        plan.Purpose.Should().Be(PlanPurpose.Experiment);
        plan.Hypothesis.Should().Be("1234567890");
        TradePlan.MinHypothesisLength.Should().Be(10);
    }

    [Fact]
    public void a_hypothesis_over_the_cap_is_rejected()
    {
        var plan = NewPlan();

        var act = () => plan.SetPurpose(PlanPurpose.Experiment, new string('x', TradePlan.MaxHypothesisLength + 1));

        act.Should().Throw<ArgumentException>();
        TradePlan.MaxHypothesisLength.Should().Be(300);
    }

    [Fact]
    public void purpose_can_be_changed_while_draft_or_ready_before_the_first_fill()
    {
        var plan = NewPlan();
        plan.SetOutcomeScenarios(Positive());
        plan.SetPurpose(PlanPurpose.Experiment, "Giả thuyết thử nghiệm đầu tiên của tôi");
        plan.MarkReady();

        plan.SetPurpose(PlanPurpose.Core, null);

        plan.Purpose.Should().Be(PlanPurpose.Core);
    }

    [Fact]
    public void purpose_and_hypothesis_are_immutable_after_the_first_fill()
    {
        var plan = LockedByFirstFill(p => p.SetPurpose(PlanPurpose.Experiment, "Giả thuyết trước khi khớp lệnh đầu"));

        var toCore = () => plan.SetPurpose(PlanPurpose.Core, null);
        var rewrite = () => plan.SetPurpose(PlanPurpose.Experiment, "Giả thuyết viết lại sau khi đã khớp lệnh");

        toCore.Should().Throw<InvalidOperationException>().Which.Message.Should().Contain("khớp");
        rewrite.Should().Throw<InvalidOperationException>();
        plan.Purpose.Should().Be(PlanPurpose.Experiment);
        plan.Hypothesis.Should().Be("Giả thuyết trước khi khớp lệnh đầu");
    }

    [Fact]
    public void a_core_plan_cannot_be_relabelled_experiment_after_the_fill_either()
    {
        var plan = LockedByFirstFill();

        var act = () => plan.SetPurpose(PlanPurpose.Experiment, "Gắn nhãn thử nghiệm sau khi lệnh đã khớp rồi");

        act.Should().Throw<InvalidOperationException>();
        plan.Purpose.Should().Be(PlanPurpose.Core);
    }

    // ---------- MoodAtReady / KellyAtLock: chụp rồi khoá cùng lúc với Estimate và InitialRisk

    [Fact]
    public void mood_and_kelly_are_captured_before_the_fill_and_locked_with_estimate_and_initial_risk()
    {
        var before = DateTime.UtcNow.AddSeconds(-1);
        var plan = LockedByFirstFill(p => { p.CaptureMoodAtReady(MoodState.Fomo); p.CaptureKellyAtLock(Kelly()); });

        plan.MoodAtReady.Should().Be(MoodState.Fomo);
        plan.KellyAtLock!.N.Should().Be(25);
        plan.KellyAtLock.SuggestionFraction.Should().Be(0.1m);
        plan.KellyAtLock.WilsonLowerBound.Should().Be(0.45m);
        plan.SnapshotLockedAt.Should().NotBeNull().And.BeOnOrAfter(before);
        plan.SnapshotLockedAt.Should().BeCloseTo(plan.Estimate!.LockedAt!.Value, TimeSpan.FromSeconds(1));
        plan.SnapshotLockedAt.Should().BeCloseTo(plan.InitialRisk!.LockedAt!.Value, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void mood_and_kelly_are_immutable_after_the_first_fill()
    {
        var plan = LockedByFirstFill(p => { p.CaptureMoodAtReady(MoodState.Fomo); p.CaptureKellyAtLock(Kelly()); });

        plan.CaptureMoodAtReady(MoodState.Calm);
        plan.CaptureKellyAtLock(Kelly(n: 99, suggestion: 0.25m, lb: 0.9m));
        plan.CaptureKellyAtLock(null);
        plan.CaptureMoodAtReady(null);

        plan.MoodAtReady.Should().Be(MoodState.Fomo);
        plan.KellyAtLock!.N.Should().Be(25);
        plan.KellyAtLock.SuggestionFraction.Should().Be(0.1m);
    }

    [Fact]
    public void a_later_fill_does_not_relock_or_change_the_snapshot_time()
    {
        var plan = LockedByFirstFill(p => p.CaptureMoodAtReady(MoodState.Revenge));
        var lockedAt = plan.SnapshotLockedAt;

        plan.CaptureMoodAtReady(MoodState.Calm);

        plan.SnapshotLockedAt.Should().Be(lockedAt);
        plan.MoodAtReady.Should().Be(MoodState.Revenge);
    }

    [Fact]
    public void while_still_ready_the_snapshot_can_be_recaptured_like_the_estimate()
    {
        var plan = NewPlan();
        plan.SetOutcomeScenarios(Positive());
        plan.MarkReady();

        plan.CaptureMoodAtReady(MoodState.Fear);
        plan.CaptureMoodAtReady(MoodState.Calm);
        plan.CaptureKellyAtLock(Kelly(n: 20));
        plan.CaptureKellyAtLock(Kelly(n: 30));

        plan.MoodAtReady.Should().Be(MoodState.Calm);
        plan.KellyAtLock!.N.Should().Be(30);
        plan.SnapshotLockedAt.Should().BeNull("chưa khớp thì chưa khoá");
    }

    [Fact]
    public void a_null_mood_never_overwrites_an_already_captured_mood_but_a_real_one_does()
    {
        var plan = NewPlan();
        plan.CaptureMoodAtReady(MoodState.Fomo);

        plan.CaptureMoodAtReady(null);
        plan.MoodAtReady.Should().Be(MoodState.Fomo);

        plan.CaptureMoodAtReady(MoodState.Calm);
        plan.MoodAtReady.Should().Be(MoodState.Calm);
    }

    [Fact]
    public void a_null_mood_on_a_plan_with_no_mood_stays_null()
    {
        var plan = NewPlan();

        plan.CaptureMoodAtReady(null);

        plan.MoodAtReady.Should().BeNull();
    }

    [Fact]
    public void a_fill_without_any_context_locks_with_nulls_and_never_invents_values()
    {
        var plan = LockedByFirstFill();

        plan.MoodAtReady.Should().BeNull();
        plan.KellyAtLock.Should().BeNull();
        plan.SnapshotLockedAt.Should().NotBeNull();
    }

    [Fact]
    public void the_lot_path_locks_the_snapshot_with_the_first_fill_too()
    {
        var plan = NewPlan();
        plan.SetLots(EntryMode.ScalingIn, new List<PlanLot> { new() { LotNumber = 1, PlannedPrice = 100m, PlannedQuantity = 50 }, new() { LotNumber = 2, PlannedPrice = 98m, PlannedQuantity = 50 } });
        plan.SetOutcomeScenarios(Positive());
        plan.MarkReady();
        plan.CaptureMoodAtReady(MoodState.Calm);

        plan.ExecuteLot(1, "t1", 100m);
        var lockedAt = plan.SnapshotLockedAt;
        plan.CaptureMoodAtReady(MoodState.Fomo);
        plan.ExecuteLot(2, "t2", 98m);

        lockedAt.Should().NotBeNull();
        plan.MoodAtReady.Should().Be(MoodState.Calm);
        plan.SnapshotLockedAt.Should().Be(lockedAt);
    }

    [Fact]
    public void restore_to_draft_clears_the_locked_snapshot_so_it_is_taken_again_but_keeps_the_users_purpose()
    {
        var plan = LockedByFirstFill(p => { p.SetPurpose(PlanPurpose.Experiment, "Giả thuyết thử nghiệm giữ lại khi khôi phục"); p.CaptureMoodAtReady(MoodState.Fomo); p.CaptureKellyAtLock(Kelly()); });
        plan.Cancel();

        plan.Restore();

        plan.MoodAtReady.Should().BeNull();
        plan.KellyAtLock.Should().BeNull();
        plan.SnapshotLockedAt.Should().BeNull();
        plan.Purpose.Should().Be(PlanPurpose.Experiment);
        plan.Hypothesis.Should().Be("Giả thuyết thử nghiệm giữ lại khi khôi phục");
        var change = () => plan.SetPurpose(PlanPurpose.Core, null);
        change.Should().NotThrow("khôi phục về Nháp thì chưa khớp, đổi lại được");
    }

    [Fact]
    public void a_sell_plan_also_carries_purpose_but_no_kelly_is_required()
    {
        var plan = NewPlan("Sell");

        plan.SetPurpose(PlanPurpose.Experiment, "Bán thử một nhịp hồi để kiểm chứng giả thuyết");

        plan.Purpose.Should().Be(PlanPurpose.Experiment);
    }

    // ---------- chỉ loại khỏi đầu vào Kelly khi đã khoá TRƯỚC khớp

    [Fact]
    public void an_experiment_counts_as_excluded_from_kelly_only_when_its_snapshot_was_locked()
    {
        var locked = LockedByFirstFill(p => p.SetPurpose(PlanPurpose.Experiment, "Thử nghiệm đã khoá trước khi khớp lệnh"));
        var unlocked = NewPlan();
        unlocked.SetPurpose(PlanPurpose.Experiment, "Thử nghiệm nhưng chưa khớp lệnh nào cả");
        var core = LockedByFirstFill();

        locked.IsExcludedFromKellyInput.Should().BeTrue();
        unlocked.IsExcludedFromKellyInput.Should().BeFalse("chưa khoá thì chưa chắc chắn nhãn");
        core.IsExcludedFromKellyInput.Should().BeFalse();
    }

    [Fact]
    public void an_old_plan_with_no_snapshot_is_never_excluded()
    {
        var plan = NewPlan();

        plan.IsExcludedFromKellyInput.Should().BeFalse();
    }
}
