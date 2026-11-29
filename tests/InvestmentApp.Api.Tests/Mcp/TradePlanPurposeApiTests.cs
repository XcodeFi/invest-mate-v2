using System.Text.Json;
using FluentAssertions;
using InvestmentApp.Api.Mcp;
using InvestmentApp.Application.TradePlans.Commands.CreateTradePlan;
using InvestmentApp.Application.TradePlans.Commands.UpdateTradePlan;
using InvestmentApp.Application.TradePlans.Commands.UpdateTradePlanStatus;
using InvestmentApp.Application.TradePlans.Queries.GetTradePlans;
using MediatR;
using ModelContextProtocol;
using Moq;

namespace InvestmentApp.Api.Tests.Mcp;

public class TradePlanPurposeApiTests
{
    private readonly Mock<IMediator> _mediator = new();

    [Fact]
    public async Task create_forwards_purpose_and_hypothesis()
    {
        McpTestContext.Capture<string, CreateTradePlanCommand>(_mediator, out var sent, "p1");

        await TradePlanTools.CreateTradePlan("VNM", 80000, 75000, 95000, 100, _mediator.Object, McpTestContext.WithUser("u"), CancellationToken.None,
            purpose: "Experiment", hypothesis: "Thử xem vào lệnh theo nến đảo chiều có hiệu quả không");

        sent()!.Purpose.Should().Be("Experiment");
        sent()!.Hypothesis.Should().Be("Thử xem vào lệnh theo nến đảo chiều có hiệu quả không");
        sent()!.Status.Should().BeNull("MCP luôn tạo ở Nháp");
    }

    [Fact]
    public async Task create_without_purpose_sends_null_so_the_default_core_applies()
    {
        McpTestContext.Capture<string, CreateTradePlanCommand>(_mediator, out var sent, "p1");

        await TradePlanTools.CreateTradePlan("VNM", 80000, 75000, 95000, 100, _mediator.Object, McpTestContext.WithUser("u"), CancellationToken.None);

        sent()!.Purpose.Should().BeNull();
        sent()!.Hypothesis.Should().BeNull();
    }

    [Fact]
    public async Task update_forwards_purpose_and_hypothesis()
    {
        McpTestContext.Capture<Unit, UpdateTradePlanCommand>(_mediator, out var sent, Unit.Value);

        await TradePlanTools.UpdateTradePlan("p1", _mediator.Object, McpTestContext.WithUser("u"), CancellationToken.None, purpose: "Core");

        sent()!.Purpose.Should().Be("Core");
        sent()!.Hypothesis.Should().BeNull();
    }

    [Fact]
    public async Task set_status_ready_forwards_purpose_and_hypothesis()
    {
        McpTestContext.Capture<Unit, UpdateTradePlanStatusCommand>(_mediator, out var sent, Unit.Value);

        await TradePlanTools.SetTradePlanStatus("p1", "ready", _mediator.Object, McpTestContext.WithUser("u"), CancellationToken.None,
            purpose: "Experiment", hypothesis: "Giả thuyết thử nghiệm đủ mười ký tự");

        sent()!.Purpose.Should().Be("Experiment");
        sent()!.Hypothesis.Should().Be("Giả thuyết thử nghiệm đủ mười ký tự");
    }

    [Fact]
    public async Task a_domain_refusal_such_as_a_locked_purpose_reaches_the_agent_as_a_tool_error_not_a_crash()
    {
        _mediator.Setup(m => m.Send(It.IsAny<UpdateTradePlanCommand>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Không đổi được mục đích của kế hoạch sau lần khớp đầu tiên"));

        var act = () => TradePlanTools.UpdateTradePlan("p1", _mediator.Object, McpTestContext.WithUser("u"), CancellationToken.None, purpose: "Experiment", hypothesis: "Giả thuyết đủ mười ký tự rồi");

        (await act.Should().ThrowAsync<McpException>()).Which.Message.Should().Contain("khớp");
    }

    [Fact]
    public void the_tool_descriptions_state_the_lock_and_the_kelly_exclusion()
    {
        var method = typeof(TradePlanTools).GetMethod(nameof(TradePlanTools.SetTradePlanStatus))!;
        var p = method.GetParameters().Single(x => x.Name == "purpose");
        var d = ((System.ComponentModel.DescriptionAttribute)Attribute.GetCustomAttribute(p, typeof(System.ComponentModel.DescriptionAttribute))!).Description;

        d.Should().Contain("Khoá ở lần khớp đầu tiên").And.Contain("Half-Kelly").And.Contain("hypothesis");
        p.HasDefaultValue.Should().BeTrue();
        method.GetParameters().Single(x => x.Name == "hypothesis").HasDefaultValue.Should().BeTrue();
    }

    [Fact]
    public void the_json_a_client_reads_carries_the_new_keys_and_omits_the_unset_ones()
    {
        var dto = new TradePlanDto
        {
            Purpose = "Experiment", Hypothesis = "Giả thuyết đủ mười ký tự rồi", MoodAtReady = "Fomo",
            KellyAtLock = new KellyAtLockDto { N = 25, SuggestionFraction = 0.1m, WilsonLowerBound = 0.4m }, SnapshotLockedAt = new DateTime(2026, 11, 30, 3, 0, 0, DateTimeKind.Utc)
        };
        var old = new TradePlanDto();

        var json = JsonSerializer.SerializeToElement(dto, McpJsonUtilities.DefaultOptions);
        var oldJson = JsonSerializer.SerializeToElement(old, McpJsonUtilities.DefaultOptions);

        json.GetProperty("purpose").GetString().Should().Be("Experiment");
        json.GetProperty("moodAtReady").GetString().Should().Be("Fomo");
        json.GetProperty("kellyAtLock").EnumerateObject().Select(x => x.Name).Should().BeEquivalentTo("n", "suggestionFraction", "wilsonLowerBound");
        json.TryGetProperty("snapshotLockedAt", out _).Should().BeTrue();
        oldJson.GetProperty("purpose").GetString().Should().Be("Core");
        oldJson.TryGetProperty("kellyAtLock", out _).Should().BeFalse("kế hoạch cũ: vắng mặt, không phải 0");
        oldJson.TryGetProperty("moodAtReady", out _).Should().BeFalse();
        oldJson.TryGetProperty("hypothesis", out _).Should().BeFalse();
    }

    [Fact]
    public void a_rest_body_with_purpose_binds_to_the_commands()
    {
        var create = JsonSerializer.Deserialize<CreateTradePlanCommand>("""{"symbol":"VNM","purpose":"Experiment","hypothesis":"Giả thuyết đủ mười ký tự rồi"}""", new JsonSerializerOptions(JsonSerializerDefaults.Web));
        var status = JsonSerializer.Deserialize<UpdateTradePlanStatusCommand>("""{"status":"ready","purpose":"Core"}""", new JsonSerializerOptions(JsonSerializerDefaults.Web));

        create!.Purpose.Should().Be("Experiment");
        create.Hypothesis.Should().Be("Giả thuyết đủ mười ký tự rồi");
        status!.Purpose.Should().Be("Core");
    }
}
