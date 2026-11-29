using FluentAssertions;
using InvestmentApp.Api.Mcp;
using InvestmentApp.Application.DailyRoutines.Queries.GetDailyRoutineForAgent;
using MediatR;
using Moq;
using Xunit;

namespace InvestmentApp.Api.Tests.Mcp;

public class RoutineToolsTests
{
    private readonly Mock<IMediator> _mediator = new();

    [Fact]
    public async Task GetDailyRoutine_dispatches_the_read_only_query_with_the_callers_id()
    {
        var dto = new DailyRoutineForAgentDto { Date = "2026-11-30", Exists = false, TemplateId = "swing-trading", TemplateName = "x" };
        McpTestContext.Capture<DailyRoutineForAgentDto, GetDailyRoutineForAgentQuery>(_mediator, out var sent, dto);

        var result = await RoutineTools.GetDailyRoutine(_mediator.Object, McpTestContext.WithUser("u-9"), CancellationToken.None);

        sent()!.UserId.Should().Be("u-9");
        result.Should().BeSameAs(dto);
    }

    [Fact]
    public void The_tool_takes_no_caller_supplied_parameters_so_nothing_can_widen_the_read()
    {
        var m = typeof(RoutineTools).GetMethod(nameof(RoutineTools.GetDailyRoutine))!;

        m.GetParameters().Select(p => p.ParameterType).Should().Equal(typeof(IMediator), typeof(Microsoft.AspNetCore.Http.IHttpContextAccessor), typeof(CancellationToken));
    }

    [Fact]
    public void The_description_says_it_never_creates_the_day_and_that_auto_check_is_not_completion()
    {
        var m = typeof(RoutineTools).GetMethod(nameof(RoutineTools.GetDailyRoutine))!;
        var desc = ((System.ComponentModel.DescriptionAttribute)Attribute.GetCustomAttribute(m, typeof(System.ComponentModel.DescriptionAttribute))!).Description;

        desc.Should().Contain("không tạo gì").And.Contain("tự xác nhận không làm mục thành hoàn thành").And.Contain("Chỉ đọc")
            .And.Contain("chỉ mục bắt buộc tính vào tiến độ và chuỗi");
    }
}
