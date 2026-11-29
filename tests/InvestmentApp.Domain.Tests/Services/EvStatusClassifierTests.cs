using FluentAssertions;
using InvestmentApp.Domain.Entities;
using InvestmentApp.Domain.Services;

namespace InvestmentApp.Domain.Tests.Services;

public class EvStatusClassifierTests
{
    private const string Reason = "Chấp nhận kỳ vọng âm vì đây là lệnh thử nghiệm quy mô nhỏ";

    private static OutcomeScenario S(string label, decimal p, decimal exit) => new() { Label = label, ProbabilityPercent = p, ExitPrice = exit };
    private static OutcomeScenario[] Positive() => new[] { S("Thắng", 60m, 120m), S("Thua", 40m, 90m) };   // EV +0,8R
    private static OutcomeScenario[] Negative() => new[] { S("Thắng", 20m, 120m), S("Thua", 80m, 90m) };   // EV −0,4R
    private static OutcomeScenario[] Zero() => new[] { S("Thắng", 50m, 110m), S("Thua", 50m, 90m) };       // EV 0

    private static TradePlan Plan() => new("u1", "VNM", "Buy", 100m, 90m, 130m, 100, thesis: "Luận điểm mẫu đủ dài cho test cổng kỳ vọng");

    [Fact]
    public void positive_ev_ready_and_filled_is_passed()
    {
        var plan = Plan();
        plan.SetOutcomeScenarios(Positive());
        plan.MarkReadyWithEvGate(null);
        plan.MarkInProgress();

        EvStatusClassifier.Classify(plan).Should().Be(EvStatus.Passed);
    }

    [Fact]
    public void negative_ev_with_a_reason_is_overridden()
    {
        var plan = Plan();
        plan.SetOutcomeScenarios(Negative());
        plan.MarkReadyWithEvGate(Reason);
        plan.MarkInProgress();

        EvStatusClassifier.Classify(plan).Should().Be(EvStatus.Overridden);
    }

    [Fact]
    public void no_estimate_with_a_reason_is_overridden()
    {
        var plan = Plan();
        plan.MarkReadyWithEvGate(Reason);
        plan.MarkInProgress();

        EvStatusClassifier.Classify(plan).Should().Be(EvStatus.Overridden);
    }

    [Fact]
    public void a_fill_recorded_from_draft_with_negative_ev_and_no_reason_is_skipped()
    {
        var plan = Plan();
        plan.SetOutcomeScenarios(Negative());
        plan.MarkReady();
        plan.MarkInProgress();

        EvStatusClassifier.Classify(plan).Should().Be(EvStatus.Skipped);
    }

    [Fact]
    public void a_fill_recorded_with_no_estimate_at_all_and_no_reason_is_skipped()
    {
        var plan = Plan();
        plan.MarkReady();
        plan.MarkInProgress();

        EvStatusClassifier.Classify(plan).Should().Be(EvStatus.Skipped);
    }

    [Fact]
    public void ev_exactly_zero_is_not_passed()
    {
        var plan = Plan();
        plan.SetOutcomeScenarios(Zero());
        plan.MarkReady();
        plan.MarkInProgress();

        EvStatusClassifier.Classify(plan).Should().Be(EvStatus.Skipped, "EV = 0 không phải EV > 0");
    }

    [Fact]
    public void a_stale_reason_with_a_locked_ev_above_zero_is_passed_because_the_plan_entered_with_a_positive_ev()
    {
        var plan = Plan();
        plan.SetOutcomeScenarios(Negative());
        plan.MarkReadyWithEvGate(Reason);
        plan.SetOutcomeScenarios(Positive());   // sửa kịch bản khi đang Sẵn sàng: ước lượng chụp lại, EV lúc khoá là +0,8R

        plan.MarkInProgress();

        plan.EvGateReason.Should().NotBeNullOrWhiteSpace("lý do cũ vẫn còn trên kế hoạch");
        plan.Estimate!.EvR.Should().BeGreaterThan(0m);
        EvStatusClassifier.Classify(plan).Should().Be(EvStatus.Passed, "phân loại theo EV lúc khoá: lý do cũ là lý do lỗi thời");
    }

    [Fact]
    public void a_reason_with_ev_not_above_zero_or_missing_at_lock_stays_overridden()
    {
        var zero = Plan();
        Set(zero, nameof(TradePlan.EvGateReason), Reason);
        Set(zero, nameof(TradePlan.Estimate), new EstimateSnapshot { EvR = 0m, LockedAt = DateTime.UtcNow });
        EvStatusClassifier.Classify(zero).Should().Be(EvStatus.Overridden, "EV = 0 không phải EV > 0");

        var noEv = Plan();
        Set(noEv, nameof(TradePlan.EvGateReason), Reason);
        Set(noEv, nameof(TradePlan.Estimate), new EstimateSnapshot { EvR = null, LockedAt = DateTime.UtcNow });
        EvStatusClassifier.Classify(noEv).Should().Be(EvStatus.Overridden);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\n ")]
    public void a_blank_reason_set_directly_is_not_overridden_it_falls_through_to_no_gate_data(string blank)
    {
        var plan = Plan();
        Set(plan, nameof(TradePlan.EvGateReason), blank);

        EvStatusClassifier.Classify(plan).Should().Be(EvStatus.NoGateData, "chuỗi chỉ có khoảng trắng không phải lý do (IsNullOrEmpty sẽ sai)");
    }

    [Fact]
    public void a_blank_reason_with_a_positive_locked_ev_is_passed_and_with_a_non_positive_one_is_no_gate_data()
    {
        var pos = Plan();
        Set(pos, nameof(TradePlan.EvGateReason), "   ");
        Set(pos, nameof(TradePlan.Estimate), new EstimateSnapshot { EvR = 0.5m, LockedAt = DateTime.UtcNow });
        EvStatusClassifier.Classify(pos).Should().Be(EvStatus.Passed);

        var neg = Plan();
        Set(neg, nameof(TradePlan.EvGateReason), "   ");
        Set(neg, nameof(TradePlan.Estimate), new EstimateSnapshot { EvR = -0.5m, LockedAt = DateTime.UtcNow });
        EvStatusClassifier.Classify(neg).Should().Be(EvStatus.NoGateData);
    }

    [Fact]
    public void the_order_is_skipped_then_ev_above_zero_then_a_real_reason_then_no_gate_data()
    {
        var skippedWithPositiveEv = Plan();
        Set(skippedWithPositiveEv, nameof(TradePlan.EvGateSkipped), true);
        Set(skippedWithPositiveEv, nameof(TradePlan.Estimate), new EstimateSnapshot { EvR = 1m, LockedAt = DateTime.UtcNow });
        EvStatusClassifier.Classify(skippedWithPositiveEv).Should().Be(EvStatus.Skipped);

        var positiveWithReason = Plan();
        Set(positiveWithReason, nameof(TradePlan.EvGateReason), Reason);
        Set(positiveWithReason, nameof(TradePlan.Estimate), new EstimateSnapshot { EvR = 1m, LockedAt = DateTime.UtcNow });
        EvStatusClassifier.Classify(positiveWithReason).Should().Be(EvStatus.Passed);
    }

    [Fact]
    public void an_old_plan_without_estimate_or_flags_has_no_gate_data()
    {
        var plan = Plan();   // chưa từng qua chốt: không Estimate, không cờ, không lý do

        EvStatusClassifier.Classify(plan).Should().Be(EvStatus.NoGateData);
    }

    [Fact]
    public void a_whitespace_only_reason_does_not_count_as_a_reason()
    {
        var plan = Plan();
        plan.SetOutcomeScenarios(Positive());
        plan.MarkReady();
        plan.MarkInProgress();

        EvStatusClassifier.Classify(plan).Should().Be(EvStatus.Passed);
    }

    private static void Set(TradePlan plan, string property, object? value)
        => typeof(TradePlan).GetProperty(property)!.SetValue(plan, value);

    [Fact]
    public void the_order_is_pinned_skipped_beats_a_reason_when_both_flags_are_somehow_present()
    {
        var plan = Plan();
        Set(plan, nameof(TradePlan.EvGateSkipped), true);
        Set(plan, nameof(TradePlan.EvGateReason), Reason);

        EvStatusClassifier.Classify(plan).Should().Be(EvStatus.Skipped);
    }

    [Theory]
    [InlineData(0.01, EvStatus.Passed)]
    [InlineData(0.0, EvStatus.NoGateData)]
    [InlineData(-0.01, EvStatus.NoGateData)]
    public void the_ev_boundary_is_strictly_greater_than_zero_independent_of_how_the_flags_were_set(double ev, EvStatus expected)
    {
        var plan = Plan();
        Set(plan, nameof(TradePlan.Estimate), new EstimateSnapshot { EvR = (decimal)ev, LockedAt = DateTime.UtcNow });

        EvStatusClassifier.Classify(plan).Should().Be(expected);
    }

    [Fact]
    public void an_estimate_without_an_ev_value_is_not_passed()
    {
        var plan = Plan();
        Set(plan, nameof(TradePlan.Estimate), new EstimateSnapshot { EvR = null, LockedAt = DateTime.UtcNow });

        EvStatusClassifier.Classify(plan).Should().Be(EvStatus.NoGateData);
    }

    [Fact]
    public void the_enum_has_exactly_these_members()
        => Enum.GetNames<EvStatus>().Should().BeEquivalentTo("Passed", "Overridden", "Skipped", "NoGateData");
}
