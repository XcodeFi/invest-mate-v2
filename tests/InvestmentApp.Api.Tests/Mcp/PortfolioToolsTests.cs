using FluentAssertions;
using InvestmentApp.Api.Mcp;
using InvestmentApp.Application.Portfolios.Queries.GetAllPortfolios;
using InvestmentApp.Application.Portfolios.Queries.GetPortfolio;
using InvestmentApp.Application.TradePlans.Queries.GetActivePositions;
using MediatR;
using Moq;

namespace InvestmentApp.Api.Tests.Mcp;

public class PortfolioToolsTests
{
    private readonly Mock<IMediator> _mediator = new();

    [Fact]
    public async Task ListPortfolios_SetsUserId()
    {
        McpTestContext.Capture<List<PortfolioSummaryDto>, GetAllPortfoliosQuery>(
            _mediator, out var sent, new List<PortfolioSummaryDto>());
        await PortfolioTools.ListPortfolios(_mediator.Object, McpTestContext.WithUser("u-1"), CancellationToken.None);
        sent()!.UserId.Should().Be("u-1");
    }

    [Fact]
    public async Task ListPositions_SetsUserId_AndPortfolioId()
    {
        McpTestContext.Capture<List<ActivePositionDto>, GetActivePositionsQuery>(
            _mediator, out var sent, new List<ActivePositionDto>());
        await PortfolioTools.ListPositions(_mediator.Object, McpTestContext.WithUser("u-2"), CancellationToken.None, portfolioId: "p1");
        sent()!.UserId.Should().Be("u-2");
        sent()!.PortfolioId.Should().Be("p1");
    }

    [Fact]
    public async Task GetPortfolio_SetsUserIdFromTheKey_AndForwardsTheId()
    {
        McpTestContext.Capture<PortfolioDto?, GetPortfolioQuery>(_mediator, out var sent, null);

        var result = await PortfolioTools.GetPortfolio("p9", _mediator.Object, McpTestContext.WithUser("u-3"), CancellationToken.None);

        result.Should().BeNull("danh mục không tồn tại hoặc không thuộc chủ khóa thì null, giống REST 404");
        (sent()!.Id, sent()!.UserId).Should().Be(("p9", "u-3"));
    }
}
