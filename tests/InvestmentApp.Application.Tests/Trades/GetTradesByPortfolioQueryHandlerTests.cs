using FluentAssertions;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.Trades.Queries.GetTradesByPortfolio;
using InvestmentApp.Domain.Entities;
using Moq;

namespace InvestmentApp.Application.Tests.Trades;

/// <summary>Công cụ MCP list_trades dùng đúng truy vấn này, nên quyền sở hữu danh mục phải được ghim ở đây.</summary>
public class GetTradesByPortfolioQueryHandlerTests
{
    private readonly Mock<IPortfolioRepository> _portfolios = new();
    private readonly Mock<ITradeRepository> _trades = new();

    private GetTradesByPortfolioQueryHandler Handler() => new(_portfolios.Object, _trades.Object);

    private Portfolio Own(string userId = "user-1")
    {
        var p = new Portfolio(userId, "Chính", 100_000_000m);
        _portfolios.Setup(r => r.GetByIdAsync(p.Id, It.IsAny<CancellationToken>())).ReturnsAsync(p);
        return p;
    }

    private static Trade T(string portfolioId, string symbol, TradeType type, int day)
        => new(portfolioId, symbol, type, 100, 10_000m, 0, 0, new DateTime(2026, 11, day, 3, 0, 0, DateTimeKind.Utc));

    [Fact]
    public async Task A_portfolio_of_another_user_returns_an_empty_list_and_never_reads_trades()
    {
        var foreign = Own("someone-else");

        var result = await Handler().Handle(new GetTradesByPortfolioQuery { PortfolioId = foreign.Id, UserId = "user-1" }, CancellationToken.None);

        result.Items.Should().BeEmpty();
        result.TotalCount.Should().Be(0);
        _trades.Verify(r => r.GetByPortfolioIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        _trades.Verify(r => r.GetByPortfolioIdAndSymbolAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task An_unknown_portfolio_returns_an_empty_list()
    {
        var result = await Handler().Handle(new GetTradesByPortfolioQuery { PortfolioId = "khong-co", UserId = "user-1" }, CancellationToken.None);

        result.Items.Should().BeEmpty();
        result.TotalCount.Should().Be(0);
    }

    [Fact]
    public async Task Own_trades_come_newest_first_and_page_with_total_pages()
    {
        var p = Own();
        _trades.Setup(r => r.GetByPortfolioIdAsync(p.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { T(p.Id, "AAA", TradeType.BUY, 1), T(p.Id, "BBB", TradeType.SELL, 3), T(p.Id, "CCC", TradeType.BUY, 2) });

        var page1 = await Handler().Handle(new GetTradesByPortfolioQuery { PortfolioId = p.Id, UserId = "user-1", Page = 1, PageSize = 2 }, CancellationToken.None);
        var page2 = await Handler().Handle(new GetTradesByPortfolioQuery { PortfolioId = p.Id, UserId = "user-1", Page = 2, PageSize = 2 }, CancellationToken.None);

        page1.Items.Select(i => i.Symbol).Should().Equal("BBB", "CCC");
        page2.Items.Select(i => i.Symbol).Should().Equal("AAA");
        (page1.TotalCount, page1.TotalPages).Should().Be((3, 2));
    }

    [Fact]
    public async Task Symbol_and_trade_type_filters_apply_and_a_bad_trade_type_is_ignored()
    {
        var p = Own();
        _trades.Setup(r => r.GetByPortfolioIdAndSymbolAsync(p.Id, "AAA", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { T(p.Id, "AAA", TradeType.BUY, 1), T(p.Id, "AAA", TradeType.SELL, 2) });

        var sells = await Handler().Handle(new GetTradesByPortfolioQuery { PortfolioId = p.Id, UserId = "user-1", Symbol = "AAA", TradeType = "sell" }, CancellationToken.None);
        var bad = await Handler().Handle(new GetTradesByPortfolioQuery { PortfolioId = p.Id, UserId = "user-1", Symbol = "AAA", TradeType = "xyz" }, CancellationToken.None);

        sells.Items.Should().ContainSingle().Which.TradeType.Should().Be("SELL");
        bad.Items.Should().HaveCount(2);
    }
}
