using FluentAssertions;
using InvestmentApp.Application.Common.Interfaces;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Domain.Entities;
using InvestmentApp.Infrastructure.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace InvestmentApp.Infrastructure.Tests.Services;

/// <summary>FIFO #25 PR-A: runner chạy sau job giá: bắn một lần, ghi lịch sử đúng chủ, ghi lần kiểm tra, cô lập lỗi từng người dùng.</summary>
public class AlertRuleRunnerTests
{
    private sealed class FakeTime(DateTimeOffset now) : TimeProvider { public override DateTimeOffset GetUtcNow() => now; }

    private readonly Mock<IAlertRuleRepository> _rules = new();
    private readonly Mock<IAlertEvaluationService> _eval = new();
    private readonly Mock<IAlertHistoryRepository> _history = new();
    private readonly List<AlertHistory> _written = new();
    private readonly List<(string Id, decimal Threshold, string Condition, bool Armed, AlertEvaluationState State)> _applied = new();
    private readonly List<string> _order = new();
    private bool _claimOk = true;
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 9, 30, 0, TimeSpan.Zero);

    public AlertRuleRunnerTests()
    {
        _history.Setup(h => h.AddAsync(It.IsAny<AlertHistory>(), It.IsAny<CancellationToken>())).Callback<AlertHistory, CancellationToken>((h, _) => { _written.Add(h); _order.Add("history"); }).Returns(Task.CompletedTask);
        _rules.Setup(r => r.TryApplyEvaluationAsync(It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<AlertEvaluationState>(), It.IsAny<CancellationToken>()))
            .Returns((string id, decimal t, string c, bool a, AlertEvaluationState st, CancellationToken _) => { _applied.Add((id, t, c, a, st)); _order.Add("claim"); return Task.FromResult(_claimOk); });
    }

    private AlertRuleRunner Sut() => new(_rules.Object, _eval.Object, _history.Object, NullLogger<AlertRuleRunner>.Instance, new FakeTime(Now));

    private static AlertRule Rule(string user, string symbol = "HHV") => new(user, $"{symbol} vượt", "PriceAlert", "Above", 12_500m, "InApp", symbol: symbol);

    private static AlertEvaluationResult Result(AlertRule rule, bool fired, string note = "ok") => new()
    {
        AlertRuleId = rule.Id, AlertType = rule.AlertType, Symbol = rule.Symbol, IsTriggered = fired, Note = note,
        Title = fired ? "Giá HHV vượt ngưỡng" : null!, Message = fired ? "HHV: 13.000 VNĐ. Giá cập nhật lúc job 30/11 16:05." : null!,
        CurrentValue = 13_000m, ThresholdValue = 12_500m
    };

    private void Active(params AlertRule[] rules) => _rules.Setup(r => r.GetActiveAsync(It.IsAny<CancellationToken>())).ReturnsAsync(rules);
    private void Evaluates(string user, params AlertEvaluationResult[] results) => _eval.Setup(e => e.EvaluateAllAsync(user, It.IsAny<CancellationToken>())).ReturnsAsync(results);

    [Fact]
    public async Task a_fired_rule_writes_one_history_row_for_its_owner_and_is_disarmed()
    {
        var rule = Rule("u1");
        Active(rule);
        Evaluates("u1", Result(rule, true));

        var summary = await Sut().RunAsync();

        _written.Should().ContainSingle();
        _written[0].UserId.Should().Be("u1");
        _written[0].AlertRuleId.Should().Be(rule.Id);
        _written[0].Title.Should().Be("Giá HHV vượt ngưỡng");
        _written[0].Message.Should().Contain("Giá cập nhật lúc job");
        _written[0].Symbol.Should().Be("HHV");
        _written[0].CurrentValue.Should().Be(13_000m);
        rule.IsArmed.Should().BeFalse();
        rule.LastTriggeredAt.Should().NotBeNull();
        var claim = _applied.Should().ContainSingle().Subject;
        claim.Id.Should().Be(rule.Id);
        claim.State.IsArmed.Should().BeFalse("bắn xong thì tắt đạn");
        claim.State.LastTriggeredAt.Should().Be(Now.UtcDateTime);
        claim.State.CheckedAt.Should().Be(Now.UtcDateTime);
        claim.State.Note.Should().Be("ok");
        _rules.Verify(r => r.UpdateAsync(It.IsAny<AlertRule>(), It.IsAny<CancellationToken>()), Times.Never, "không ghi đè cả tài liệu nữa");
        summary.Should().Be(new AlertRunSummary(1, 1, 1, 0));
    }

    [Fact]
    public async Task a_rule_that_did_not_fire_stays_armed_and_records_the_check_time_and_note()
    {
        var rule = Rule("u1");
        Active(rule);
        Evaluates("u1", Result(rule, false));

        await Sut().RunAsync();

        _written.Should().BeEmpty();
        rule.IsArmed.Should().BeTrue();
        rule.LastCheckedAt.Should().Be(Now.UtcDateTime);
        rule.LastCheckNote.Should().Be("ok");
        var claim = _applied.Should().ContainSingle().Subject;
        claim.State.IsArmed.Should().BeTrue();
        claim.State.LastTriggeredAt.Should().BeNull("không bắn thì không đổi mốc bắn");
        claim.State.CheckedAt.Should().Be(Now.UtcDateTime);
        claim.State.Note.Should().Be("ok");
        claim.Armed.Should().BeTrue();
    }

    [Fact]
    public async Task the_conditional_write_is_keyed_on_the_threshold_condition_and_armed_state_that_were_evaluated()
    {
        var rule = new AlertRule("u1", "r", "PriceAlert", "Below", 9_100m, "InApp", symbol: "HHV");
        Active(rule);
        Evaluates("u1", Result(rule, false));

        await Sut().RunAsync();

        var claim = _applied.Should().ContainSingle().Subject;
        claim.Threshold.Should().Be(9_100m);
        claim.Condition.Should().Be("Below");
        claim.Armed.Should().BeTrue();
    }

    [Fact]
    public async Task a_trigger_claims_the_rule_FIRST_and_writes_the_history_only_after_the_claim_matched()
    {
        var rule = Rule("u1");
        Active(rule);
        Evaluates("u1", Result(rule, true));

        await Sut().RunAsync();

        _order.Should().Equal("claim", "history");
    }

    [Fact]
    public async Task when_the_user_changed_the_rule_mid_run_the_claim_misses_so_nothing_is_written_and_nothing_overwritten()
    {
        var rule = Rule("u1");
        Active(rule);
        Evaluates("u1", Result(rule, true));
        _claimOk = false;   // người dùng đổi ngưỡng hoặc đặt lại giữa lúc job chạy: bộ lọc có điều kiện không khớp

        var summary = await Sut().RunAsync();

        _written.Should().BeEmpty("không ghi lịch sử khi không giành được quyền bắn");
        _rules.Verify(r => r.UpdateAsync(It.IsAny<AlertRule>(), It.IsAny<CancellationToken>()), Times.Never);
        rule.IsArmed.Should().BeTrue("bản trong bộ nhớ không bị coi là đã bắn");
        rule.LastTriggeredAt.Should().BeNull();
        summary.Triggered.Should().Be(0);
        _order.Should().Equal("claim");
    }

    [Fact]
    public async Task a_missed_claim_on_a_plain_check_is_skipped_quietly_and_the_run_goes_on()
    {
        var a = Rule("u1"); var b = Rule("u1", "VNM");
        Active(a, b);
        Evaluates("u1", Result(a, false), Result(b, true));
        _claimOk = false;

        var summary = await FluentActions.Awaiting(() => Sut().RunAsync()).Should().NotThrowAsync();

        _applied.Should().HaveCount(2, "quy tắc sau vẫn được thử dù quy tắc trước trượt");
        _written.Should().BeEmpty();
    }

    [Fact]
    public async Task a_stale_price_is_recorded_as_a_note_and_counted_but_never_fires()
    {
        var rule = Rule("u1");
        Active(rule);
        Evaluates("u1", Result(rule, false, "stale"));

        var summary = await Sut().RunAsync();

        rule.LastCheckNote.Should().Be("stale");
        rule.IsArmed.Should().BeTrue();
        _written.Should().BeEmpty();
        summary.Stale.Should().Be(1);
    }

    [Fact]
    public async Task fire_once_a_second_run_does_not_fire_again_until_rearmed()
    {
        var rule = Rule("u1");
        Active(rule);
        Evaluates("u1", Result(rule, true));
        var sut = Sut();

        await sut.RunAsync();
        await sut.RunAsync();   // lần 2: quy tắc đã tắt đạn nên GetActiveAsync trả về nhưng runner bỏ qua

        _written.Should().ContainSingle("bắn một lần, không lặp");
        _eval.Verify(e => e.EvaluateAllAsync("u1", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task after_rearming_the_rule_can_fire_again()
    {
        var rule = Rule("u1");
        Active(rule);
        Evaluates("u1", Result(rule, true));
        var sut = Sut();
        await sut.RunAsync();

        rule.Rearm();
        await sut.RunAsync();

        _written.Should().HaveCount(2);
    }

    [Fact]
    public async Task every_user_is_evaluated_with_their_own_id_and_history_never_crosses_users()
    {
        var a = Rule("u1"); var b = Rule("u2", "VNM");
        Active(a, b);
        Evaluates("u1", Result(a, true));
        Evaluates("u2", Result(b, true));

        var summary = await Sut().RunAsync();

        _eval.Verify(e => e.EvaluateAllAsync("u1", It.IsAny<CancellationToken>()), Times.Once);
        _eval.Verify(e => e.EvaluateAllAsync("u2", It.IsAny<CancellationToken>()), Times.Once);
        _written.Single(h => h.AlertRuleId == a.Id).UserId.Should().Be("u1");
        _written.Single(h => h.AlertRuleId == b.Id).UserId.Should().Be("u2");
        summary.Users.Should().Be(2);
        summary.Triggered.Should().Be(2);
    }

    [Fact]
    public async Task a_result_for_a_rule_of_another_user_is_never_applied_to_this_users_rules()
    {
        var mine = Rule("u1"); var theirs = Rule("u2", "VNM");
        Active(mine, theirs);
        Evaluates("u1", Result(theirs, true));   // dịch vụ trả nhầm kết quả của quy tắc người khác cho u1
        Evaluates("u2");

        await Sut().RunAsync();

        _written.Should().BeEmpty("kết quả không khớp một quy tắc của chính u1 thì bị bỏ qua");
        theirs.IsArmed.Should().BeTrue();
        mine.IsArmed.Should().BeTrue();
    }

    [Fact]
    public async Task a_failure_for_one_user_does_not_stop_the_others()
    {
        var a = Rule("u1"); var b = Rule("u2", "VNM");
        Active(a, b);
        _eval.Setup(e => e.EvaluateAllAsync("u1", It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("mongo"));
        Evaluates("u2", Result(b, true));

        await FluentActions.Awaiting(() => Sut().RunAsync()).Should().NotThrowAsync();

        _written.Should().ContainSingle().Which.UserId.Should().Be("u2");
    }

    [Fact]
    public async Task a_failing_history_write_leaves_the_rule_armed_so_the_alert_is_retried_not_lost()
    {
        var rule = Rule("u1");
        Active(rule);
        Evaluates("u1", Result(rule, true));
        _history.Setup(h => h.AddAsync(It.IsAny<AlertHistory>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("mongo"));

        await Sut().RunAsync();

        rule.IsArmed.Should().BeTrue();
        rule.LastTriggeredAt.Should().BeNull();
        _applied.Should().HaveCount(2, "đã giành quyền bắn rồi mới lỗi ghi lịch sử: phải trả đạn lại ngay");
        _applied[0].State.IsArmed.Should().BeFalse();
        _applied[1].State.IsArmed.Should().BeTrue("bù lại: lên đạn lại để lần chạy sau thử lại");
        _applied[1].Armed.Should().BeFalse("bù lại chỉ khớp quy tắc đang ở trạng thái đã tắt đạn do chính lượt này");
        _applied[1].State.LastTriggeredAt.Should().BeNull();
    }

    [Fact]
    public async Task a_cancellation_after_the_claim_still_hands_the_shot_back_and_is_rethrown()
    {
        var rule = Rule("u1");
        Active(rule);
        Evaluates("u1", Result(rule, true));
        using var cts = new CancellationTokenSource();
        _history.Setup(h => h.AddAsync(It.IsAny<AlertHistory>(), It.IsAny<CancellationToken>()))
            .Returns((AlertHistory _, CancellationToken ct) => { cts.Cancel(); ct.ThrowIfCancellationRequested(); return Task.CompletedTask; });

        await FluentActions.Awaiting(() => Sut().RunAsync(cts.Token)).Should().ThrowAsync<OperationCanceledException>();

        _applied.Should().HaveCount(2);
        _applied[1].State.IsArmed.Should().BeTrue();
    }

    [Fact]
    public async Task a_cancellation_while_evaluating_the_LAST_user_is_rethrown_not_swallowed_as_a_per_user_failure()
    {
        var a = Rule("u1"); var b = Rule("u2", "VNM");
        Active(a, b);
        using var cts = new CancellationTokenSource();
        Evaluates("u1", Result(a, false));
        _eval.Setup(e => e.EvaluateAllAsync("u2", It.IsAny<CancellationToken>()))
            .Returns((string _, CancellationToken ct) => { cts.Cancel(); ct.ThrowIfCancellationRequested(); return Task.FromResult<IReadOnlyList<AlertEvaluationResult>>(Array.Empty<AlertEvaluationResult>()); });

        await FluentActions.Awaiting(() => Sut().RunAsync(cts.Token)).Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task a_cancelled_run_is_not_swallowed()
    {
        var rule = Rule("u1");
        Active(rule);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await FluentActions.Awaiting(() => Sut().RunAsync(cts.Token)).Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task inactive_deleted_and_disarmed_rules_are_never_sent_for_evaluation()
    {
        var off = Rule("u1"); off.Update(isActive: false);
        var gone = Rule("u1"); gone.SoftDelete();
        var fired = Rule("u1"); fired.MarkTriggered();
        Active(off, gone, fired);

        var summary = await Sut().RunAsync();

        summary.Should().Be(new AlertRunSummary(0, 0, 0, 0));
        _eval.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task no_rules_is_a_quiet_no_op()
    {
        Active();

        (await Sut().RunAsync()).Should().Be(new AlertRunSummary(0, 0, 0, 0));
    }
}
