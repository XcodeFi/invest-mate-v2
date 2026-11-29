using System.ComponentModel;
using System.Reflection;
using System.Text.Json;
using FluentAssertions;
using InvestmentApp.Api.Mcp;
using InvestmentApp.Application.TradePlans.Queries.GetStrategyExpectancy;
using ModelContextProtocol;

namespace InvestmentApp.Api.Tests.Mcp;

public class EvStatusExpectancyToolTests
{
    private static StrategyExpectancyDto Sample() => new()
    {
        Total = new ExpectancyStatsDto { N = 4 },
        EvStatus = new EvStatusBreakdownDto
        {
            Passed = new EvStatusBucketDto { N = 3, Wins = 2, Losses = 1, WinRate = 0.6667m, AvgR = 1.33m, TotalR = 4m },
            Overridden = new EvStatusBucketDto { N = 1, Losses = 1, WinRate = 0m, AvgR = -1m, TotalR = -1m },
            OverrideReasons = { new OverrideReasonDto { PlanId = "p1", Symbol = "VNM", Reason = "Lý do vượt cổng đủ dài", RealizedR = -1m } }
        }
    };

    [Fact]
    public void the_json_an_agent_reads_has_the_locked_camelCase_keys()
    {
        var json = JsonSerializer.SerializeToElement(Sample(), McpJsonUtilities.DefaultOptions);

        var ev = json.GetProperty("evStatus");
        ev.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo("passed", "overridden", "skipped", "noGateData", "overrideReasons");
        ev.GetProperty("passed").EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo("n", "wins", "losses", "draws", "winRate", "avgR", "totalR");
        ev.GetProperty("overrideReasons")[0].EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo("planId", "symbol", "reason", "realizedR");
        ev.GetProperty("passed").GetProperty("totalR").GetDecimal().Should().Be(4m);
    }

    [Fact]
    public void an_empty_bucket_omits_win_rate_and_r_instead_of_writing_zero()
    {
        var json = JsonSerializer.SerializeToElement(Sample(), McpJsonUtilities.DefaultOptions);

        var skipped = json.GetProperty("evStatus").GetProperty("skipped");
        skipped.GetProperty("n").GetInt32().Should().Be(0);
        skipped.TryGetProperty("winRate", out _).Should().BeFalse();
        skipped.TryGetProperty("avgR", out _).Should().BeFalse();
        skipped.TryGetProperty("totalR", out _).Should().BeFalse();
    }

    [Fact]
    public void no_member_of_the_breakdown_is_a_score_or_a_verdict()
    {
        var names = new[] { typeof(EvStatusBreakdownDto), typeof(EvStatusBucketDto), typeof(OverrideReasonDto) }
            .SelectMany(t => t.GetProperties()).Select(p => p.Name.ToLowerInvariant());

        names.Should().NotContain(n => n.Contains("score") || n.Contains("verdict") || n.Contains("quality") || n.Contains("recommend") || n.Contains("grade"));
    }

    [Fact]
    public void the_tool_description_explains_the_buckets_and_warns_against_reading_a_verdict()
    {
        var d = typeof(RiskTools).GetMethod(nameof(RiskTools.GetStrategyExpectancy))!.GetCustomAttribute<DescriptionAttribute>()!.Description;

        d.Should().Contain("evStatus").And.Contain("passed").And.Contain("overridden").And.Contain("skipped").And.Contain("noGateData")
            .And.Contain("overrideReasons").And.Contain("total.n").And.Contain("KHÔNG phải kết luận").And.Contain("vắng mặt");
        d.Should().Contain("EV > 0 lúc khoá, kể cả khi còn lý do cũ lỗi thời").And.Contain("EV ≤ 0 hoặc chưa ước lượng lúc khoá và người dùng đã ghi lý do");
    }
}
