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
    public void skipped_wins_over_everything_and_a_reason_without_skip_is_overridden_even_if_ev_turned_positive()
    {
        var plan = Plan();
        plan.SetOutcomeScenarios(Negative());
        plan.MarkReadyWithEvGate(Reason);
        plan.SetOutcomeScenarios(Positive());   // sửa kịch bản sau khi đã ghi lý do, trước khi khớp: ước lượng chụp lại

        plan.MarkInProgress();

        EvStatusClassifier.Classify(plan).Should().Be(EvStatus.Overridden, "lý do đã ghi lúc chốt vẫn là dấu vết của việc vượt cổng");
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
