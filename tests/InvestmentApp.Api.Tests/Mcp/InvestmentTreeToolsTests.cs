using FluentAssertions;
using InvestmentApp.Api.Mcp;
using InvestmentApp.Application.InvestmentTree;
using MediatR;
using Moq;

namespace InvestmentApp.Api.Tests.Mcp;

public class InvestmentTreeToolsTests
{
    private readonly Mock<IMediator> _mediator = new();

    [Fact]
    public async Task GetInvestmentTree_SetsUserIdFromApiKey()
    {
        McpTestContext.Capture<InvestmentTreeDto, GetInvestmentTreeQuery>(_mediator, out var sent, new InvestmentTreeDto());

        await InvestmentTreeTools.GetInvestmentTree(_mediator.Object, McpTestContext.WithUser("u-9"), CancellationToken.None);

        sent()!.UserId.Should().Be("u-9");
    }

    [Fact]
    public async Task GetInvestmentTree_CarriesSuspectFlags_WithTheRawValues()
    {
        McpTestContext.Capture<InvestmentTreeDto, GetInvestmentTreeQuery>(_mediator, out _,
            new InvestmentTreeDto { MtdReturn = -324.7m, MtdSuspect = true, Twr12m = 8m, Twr12mSuspect = false });

        var dto = await InvestmentTreeTools.GetInvestmentTree(_mediator.Object, McpTestContext.WithUser("u-9"), CancellationToken.None);

        dto.MtdReturn.Should().Be(-324.7m);
        dto.MtdSuspect.Should().BeTrue();
        dto.Twr12mSuspect.Should().BeFalse();
    }

    [Fact]
    public void GetInvestmentTree_DescriptionExplainsSuspectFlags()
    {
        var desc = typeof(InvestmentTreeTools).GetMethod(nameof(InvestmentTreeTools.GetInvestmentTree))!
            .GetCustomAttributes(typeof(System.ComponentModel.DescriptionAttribute), false)
            .Cast<System.ComponentModel.DescriptionAttribute>().Single().Description;

        desc.Should().Contain("MtdSuspect").And.Contain("Twr12mSuspect");
    }
}
