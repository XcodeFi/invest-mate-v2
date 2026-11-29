using System.ComponentModel;
using System.Reflection;
using System.Text.Json;
using FluentAssertions;
using InvestmentApp.Api.Mcp;
using InvestmentApp.Application.Alerts.Queries.GetAlertRules;
using ModelContextProtocol;

namespace InvestmentApp.Api.Tests.Mcp;

public class AlertRulesToolDescriptionTests
{
    [Fact]
    public void the_tool_description_is_honest_about_when_rules_are_checked_and_that_they_fire_once()
    {
        var d = typeof(AlertTools).GetMethod(nameof(AlertTools.ListAlertRules))!.GetCustomAttribute<DescriptionAttribute>()!.Description;

        d.Should().Contain("KHÔNG theo dõi giá theo thời gian thực").And.Contain("mỗi lần job giá chạy")
            .And.Contain("MỘT lần").And.Contain("isArmed").And.Contain("rearm").And.Contain("lastCheckNote").And.Contain("stale")
            .And.Contain("InApp").And.Contain("24hmoney")
            .And.Contain("bằng giá đã lưu của phiên gần nhất, và giá cũ thì không bắn");
    }

    [Fact]
    public void the_json_an_agent_reads_has_the_new_camelCase_keys_and_omits_unset_ones()
    {
        var json = JsonSerializer.SerializeToElement(new AlertRuleDto { Id = "r", Name = "n", AlertType = "PriceAlert", Condition = "Above", Channel = "InApp", IsArmed = false, LastCheckNote = "stale", LastCheckedAt = new DateTime(2026, 11, 30, 9, 0, 0, DateTimeKind.Utc) }, McpJsonUtilities.DefaultOptions);

        json.GetProperty("isArmed").GetBoolean().Should().BeFalse();
        json.GetProperty("lastCheckNote").GetString().Should().Be("stale");
        json.TryGetProperty("lastCheckedAt", out _).Should().BeTrue();
        var fresh = JsonSerializer.SerializeToElement(new AlertRuleDto { Id = "r", Name = "n", AlertType = "PriceAlert", Condition = "Above", Channel = "InApp" }, McpJsonUtilities.DefaultOptions);
        fresh.GetProperty("isArmed").GetBoolean().Should().BeTrue();
        fresh.TryGetProperty("lastCheckedAt", out _).Should().BeFalse("chưa kiểm tra: vắng mặt, không phải mốc giả");
        fresh.TryGetProperty("lastCheckNote", out _).Should().BeFalse();
    }
}
