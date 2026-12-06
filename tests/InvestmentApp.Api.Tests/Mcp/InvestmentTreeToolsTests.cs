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
}
