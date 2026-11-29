using FluentAssertions;
using InvestmentApp.Application.Alerts.Commands.UpdateAlertRule;
using InvestmentApp.Application.Alerts.Queries.GetAlertRules;
using InvestmentApp.Application.Common;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Domain.Entities;
using Moq;

namespace InvestmentApp.Application.Tests.Alerts;

public class AlertRulePrAApplicationTests
{
    // ---------- phiên giao dịch gần nhất đã kết thúc (giờ VN)

    private static DateTime Vn(int y, int mo, int d, int h, int mi) => new DateTime(y, mo, d, h, mi, 0, DateTimeKind.Utc).AddHours(-7);

    [Theory]
    [InlineData(2026, 11, 30, 15, 30, 2026, 11, 30)]   // thứ Hai đúng 15:30: hôm nay đã xong
    [InlineData(2026, 11, 30, 15, 29, 2026, 11, 27)]   // 15:29: vẫn là thứ Sáu
    [InlineData(2026, 11, 30, 9, 0, 2026, 11, 27)]
    [InlineData(2026, 11, 30, 0, 0, 2026, 11, 27)]
    [InlineData(2026, 12, 1, 8, 0, 2026, 11, 30)]      // thứ Ba sáng: thứ Hai
    [InlineData(2026, 11, 27, 23, 59, 2026, 11, 27)]   // thứ Sáu tối
    [InlineData(2026, 11, 28, 11, 0, 2026, 11, 27)]    // thứ Bảy
    [InlineData(2026, 11, 29, 20, 0, 2026, 11, 27)]    // chủ nhật
    public void last_completed_session_follows_the_vietnam_close_at_15_30_and_skips_weekends(int y, int mo, int d, int h, int mi, int ey, int em, int ed)
        => VietnamDate.LastCompletedSessionDate(Vn(y, mo, d, h, mi)).Should().Be(new DateTime(ey, em, ed));

    [Fact]
    public void the_vietnam_date_is_used_not_the_utc_date()
    {
        // 30/11 22:00 UTC = 01/12 05:00 giờ VN (thứ Ba sáng): phiên đã xong gần nhất là thứ Hai 30/11
        VietnamDate.LastCompletedSessionDate(new DateTime(2026, 11, 30, 22, 0, 0, DateTimeKind.Utc)).Should().Be(new DateTime(2026, 11, 30));
    }

    // ---------- cập nhật: theo dõi lại + chủ sở hữu

    private readonly Mock<IAlertRuleRepository> _rules = new();
    private readonly Mock<IPortfolioRepository> _portfolios = new();

    private UpdateAlertRuleCommandHandler Update => new(_rules.Object, _portfolios.Object);

    private AlertRule Fired(string user = "u1")
    {
        var r = new AlertRule(user, "HHV vượt", "PriceAlert", "Above", 12_500m, "InApp", symbol: "HHV");
        r.MarkTriggered();
        _rules.Setup(x => x.GetByIdAsync(r.Id, It.IsAny<CancellationToken>())).ReturnsAsync(r);
        return r;
    }

    [Fact]
    public async Task rearm_loads_a_fired_rule_again_for_its_owner()
    {
        var rule = Fired();

        await Update.Handle(new UpdateAlertRuleCommand { Id = rule.Id, UserId = "u1", Rearm = true }, default);

        rule.IsArmed.Should().BeTrue();
        _rules.Verify(r => r.UpdateAsync(rule, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task rearm_by_someone_else_is_refused_and_changes_nothing()
    {
        var rule = Fired("u1");

        var act = () => Update.Handle(new UpdateAlertRuleCommand { Id = rule.Id, UserId = "u2", Rearm = true }, default);

        await act.Should().ThrowAsync<UnauthorizedAccessException>();
        rule.IsArmed.Should().BeFalse();
        _rules.Verify(r => r.UpdateAsync(It.IsAny<AlertRule>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(null)]
    public async Task rearm_false_or_missing_does_not_load_the_rule(bool? rearm)
    {
        var rule = Fired();

        await Update.Handle(new UpdateAlertRuleCommand { Id = rule.Id, UserId = "u1", Rearm = rearm, Name = "tên mới" }, default);

        rule.IsArmed.Should().BeFalse();
    }

    [Fact]
    public async Task choosing_email_through_the_api_is_stored_as_inapp()
    {
        var rule = Fired();

        await Update.Handle(new UpdateAlertRuleCommand { Id = rule.Id, UserId = "u1", Channel = "Email" }, default);

        rule.Channel.Should().Be("InApp");
    }

    // ---------- đọc: DTO

    [Fact]
    public async Task the_list_shows_armed_state_last_check_and_an_effective_channel_never_email()
    {
        var legacy = new AlertRule("u1", "cũ", "PriceAlert", "Above", 1m, "InApp", symbol: "AAA");
        typeof(AlertRule).GetProperty(nameof(AlertRule.Channel))!.SetValue(legacy, "Email");   // tài liệu cũ lưu Email
        var checkedRule = new AlertRule("u1", "mới", "PriceAlert", "Above", 1m, "InApp", symbol: "BBB");
        var at = new DateTime(2026, 11, 30, 9, 0, 0, DateTimeKind.Utc);
        checkedRule.RecordCheck(at, "stale");
        var fired = new AlertRule("u1", "đã bắn", "PriceAlert", "Above", 1m, "InApp", symbol: "CCC");
        fired.MarkTriggered();
        _rules.Setup(r => r.GetByUserIdAsync("u1", It.IsAny<CancellationToken>())).ReturnsAsync(new[] { legacy, checkedRule, fired });

        var dtos = (await new GetAlertRulesQueryHandler(_rules.Object).Handle(new GetAlertRulesQuery { UserId = "u1" }, default)).ToList();

        dtos[0].Channel.Should().Be("InApp");
        dtos[0].IsArmed.Should().BeTrue();
        dtos[0].LastCheckedAt.Should().BeNull();
        dtos[1].LastCheckedAt.Should().Be(at);
        dtos[1].LastCheckNote.Should().Be("stale");
        dtos[2].IsArmed.Should().BeFalse();
        dtos[2].LastTriggeredAt.Should().NotBeNull();
    }

    [Fact]
    public void the_rule_dto_exposes_exactly_the_agreed_fields()
        => typeof(AlertRuleDto).GetProperties().Select(p => p.Name).Should().BeEquivalentTo(
            "Id", "Name", "AlertType", "Condition", "Threshold", "PortfolioId", "Symbol", "Channel", "IsActive", "LastTriggeredAt", "CreatedAt",
            "IsArmed", "LastCheckedAt", "LastCheckNote");
}
