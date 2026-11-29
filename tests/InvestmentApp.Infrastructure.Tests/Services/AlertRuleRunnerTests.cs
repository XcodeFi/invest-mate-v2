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
    private readonly List<AlertRule> _updated = new();
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 9, 30, 0, TimeSpan.Zero);

    public AlertRuleRunnerTests()
    {
        _history.Setup(h => h.AddAsync(It.IsAny<AlertHistory>(), It.IsAny<CancellationToken>())).Callback<AlertHistory, CancellationToken>((h, _) => _written.Add(h)).Returns(Task.CompletedTask);
        _rules.Setup(r => r.UpdateAsync(It.IsAny<AlertRule>(), It.IsAny<CancellationToken>())).Callback<AlertRule, CancellationToken>((r, _) => _updated.Add(r)).Returns(Task.CompletedTask);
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
        _updated.Should().Contain(rule);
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
        _updated.Should().Contain(rule);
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
