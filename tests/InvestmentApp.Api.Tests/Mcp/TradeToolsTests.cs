using FluentAssertions;
using InvestmentApp.Api.Mcp;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.Portfolios.Queries.GetAllPortfolios;
using InvestmentApp.Application.Trades.Commands.CreateTrade;
using InvestmentApp.Application.Trades.Queries.GetLastTradeActivity;
using InvestmentApp.Application.Trades.Queries.GetTradesByPortfolio;
using InvestmentApp.Domain.Entities;
using InvestmentApp.Domain.ValueObjects;
using MediatR;
using Moq;

namespace InvestmentApp.Api.Tests.Mcp;

public class TradeToolsTests
{
    private readonly Mock<IMediator> _mediator = new();
    private readonly Mock<IFeeCalculationService> _fees = new();

    private void SetupFees()
    {
        _fees.Setup(f => f.GetFeesSummary(It.IsAny<Money>(), It.IsAny<SecurityType>(), It.IsAny<bool>(), It.IsAny<bool>()))
            .Returns(new TradingFeesSummary { TransactionFee = new Money(150000, "VND") });
        _fees.Setup(f => f.CalculateVAT(It.IsAny<Money>(), It.IsAny<string>())).Returns(new Money(15000, "VND"));
        _fees.Setup(f => f.CalculateSecuritiesTax(It.IsAny<Money>(), It.IsAny<SecurityType>(), It.IsAny<bool>()))
            .Returns((Money amt, SecurityType _, bool isBuy) => new Money(isBuy ? 0m : amt.Amount * 0.001m, "VND"));
    }

    [Fact]
    public void CalculateFees_ReturnsBrokerCostAndTax_Separately()
    {
        SetupFees();
        var r = TradeTools.CalculateFees("SELL", 100, 1000000, _fees.Object);
        r.TransactionFee.Should().Be(150000);
        r.Vat.Should().Be(15000);
        r.Breakdown.Tax.Should().Be(100000);
    }

    [Fact]
    public async Task CreateTrade_SinglePortfolio_AutoResolves_FeeExclTax()
    {
        _mediator.Setup(m => m.Send(It.IsAny<GetAllPortfoliosQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<PortfolioSummaryDto> { new() { Id = "only-p", Name = "Chính" } });
        SetupFees();
        McpTestContext.Capture<string, CreateTradeCommand>(_mediator, out var sent, "trade-1");

        var id = await TradeTools.CreateTrade("HHV", "SELL", 100, 1000000,
            _mediator.Object, _fees.Object, McpTestContext.WithUser("u-9"), CancellationToken.None);

        id.Should().Be("trade-1");
        sent()!.PortfolioId.Should().Be("only-p");
        sent()!.Origin.Should().Be("AI_AGENT");
        sent()!.Fee.Should().Be(165000);   // TransactionFee + Vat (excl tax)
        sent()!.Tax.Should().Be(100000);   // stored separately
        sent()!.UserId.Should().Be("u-9");
    }

    [Fact]
    public async Task CreateTrade_MultiplePortfolios_Throws()
    {
        _mediator.Setup(m => m.Send(It.IsAny<GetAllPortfoliosQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<PortfolioSummaryDto> { new() { Id = "a", Name = "A" }, new() { Id = "b", Name = "B" } });
        var act = async () => await TradeTools.CreateTrade("HHV", "BUY", 100, 1000,
            _mediator.Object, _fees.Object, McpTestContext.WithUser("u-9"), CancellationToken.None);
        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task ListTrades_SetsUserIdFromTheKey_AndForwardsEveryFilter()
    {
        McpTestContext.Capture<TradeListDto, GetTradesByPortfolioQuery>(_mediator, out var sent, new TradeListDto());

        await TradeTools.ListTrades("p1", _mediator.Object, McpTestContext.WithUser("u-1"), CancellationToken.None,
            symbol: "FPT", tradeType: "BUY", page: 3, pageSize: 50);

        var q = sent()!;
        (q.PortfolioId, q.UserId, q.Symbol, q.TradeType, q.Page, q.PageSize).Should().Be(("p1", "u-1", "FPT", "BUY", 3, 50));
    }

    [Fact]
    public async Task ListTrades_DefaultsToPage1Size20_AndClampsOutOfRangePaging()
    {
        McpTestContext.Capture<TradeListDto, GetTradesByPortfolioQuery>(_mediator, out var sent, new TradeListDto());
        var http = McpTestContext.WithUser("u-1");

        await TradeTools.ListTrades("p1", _mediator.Object, http, CancellationToken.None);
        (sent()!.Page, sent()!.PageSize).Should().Be((1, 20));

        await TradeTools.ListTrades("p1", _mediator.Object, http, CancellationToken.None, page: 0, pageSize: 0);
        (sent()!.Page, sent()!.PageSize).Should().Be((1, 1), "pageSize 0 làm TotalPages chia cho 0 và page 0 làm Skip âm");

        await TradeTools.ListTrades("p1", _mediator.Object, http, CancellationToken.None, page: -5, pageSize: 100000);
        (sent()!.Page, sent()!.PageSize).Should().Be((1, 100));
    }

    [Fact]
    public async Task GetLastTradeActivity_SetsUserIdFromTheKey()
    {
        McpTestContext.Capture<LastTradeActivityDto, GetLastTradeActivityQuery>(_mediator, out var sent, new LastTradeActivityDto());

        await TradeTools.GetLastTradeActivity(_mediator.Object, McpTestContext.WithUser("u-7"), CancellationToken.None);

        sent()!.UserId.Should().Be("u-7");
    }
}
