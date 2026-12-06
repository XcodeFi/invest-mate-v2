using FluentAssertions;
using InvestmentApp.Application.Common;
using InvestmentApp.Domain.Entities;
using Xunit;

namespace InvestmentApp.Application.Tests.Common;

public class PositionBuilderRealizedEventsTests
{
    private static readonly DateTime Far = new(2026, 12, 31);

    private static Trade Buy(string symbol, decimal qty, decimal price, DateTime date, string portfolio = "p1")
        => new(portfolio, symbol, TradeType.BUY, qty, price, tradeDate: date);

    private static Trade Sell(string symbol, decimal qty, decimal price, DateTime date, decimal fee = 0, decimal tax = 0)
        => new("p1", symbol, TradeType.SELL, qty, price, fee, tax, date);

    [Fact]
    public void BuyThenPartialSell_EmitsOneEvent_IncludingFeeAndTax()
    {
        var sell = Sell("HPG", 40, 12, new DateTime(2026, 3, 2), fee: 5, tax: 3);
        var trades = new[] { Buy("HPG", 100, 10, new DateTime(2026, 1, 5)), sell };

        var result = PositionBuilder.BuildWithEvents(trades, Array.Empty<CorporateAction>(), Far);

        var ev = result.Events.Should().ContainSingle().Subject;
        ev.RealizedPnL.Should().Be(40 * 2 - 8);
        ev.TradeId.Should().Be(sell.Id);
        ev.PortfolioId.Should().Be("p1");
        ev.Symbol.Should().Be("HPG");
        ev.Date.Should().Be(new DateTime(2026, 3, 2));
        ev.TradeDate.Should().Be(sell.TradeDate);
    }

    [Fact]
    public void SumOfEvents_EqualsRealizedPnL_PerSymbol()
    {
        var trades = new[]
        {
            Buy("HPG", 100, 10, new DateTime(2026, 1, 5)),
            Buy("FPT", 50, 100, new DateTime(2026, 1, 6)),
            Sell("HPG", 30, 12, new DateTime(2026, 2, 1), fee: 2, tax: 1),
            Sell("FPT", 20, 90, new DateTime(2026, 2, 2), fee: 4, tax: 2),
            Sell("HPG", 70, 9, new DateTime(2026, 3, 1), fee: 3, tax: 1),
        };

        var result = PositionBuilder.BuildWithEvents(trades, Array.Empty<CorporateAction>(), Far);

        foreach (var p in result.Positions)
            result.Events.Where(e => e.Symbol == p.Symbol).Sum(e => e.RealizedPnL).Should().Be(p.RealizedPnL, p.Symbol);
        result.Events.Should().HaveCount(3);
    }

    [Fact]
    public void AfterStockDividend_UsesReducedAverageCost_AndStillReconciles()
    {
        var ex = new DateTime(2026, 6, 10);
        var settled = new DateTime(2026, 6, 20);
        var action = CorporateAction.StockDividend("p1", "u1", "HPG", 100, 130, ex, settled);
        action.MarkSettled(settled);
        var trades = new[] { Buy("HPG", 1000, 25_000, new DateTime(2026, 1, 5)), Sell("HPG", 650, 30_000, new DateTime(2026, 7, 1), fee: 100, tax: 50) };

        var result = PositionBuilder.BuildWithEvents(trades, new[] { action }, Far);

        var pos = result.Positions.Single();
        result.Events.Single().RealizedPnL.Should().Be(pos.RealizedPnL);
        result.Events.Single().RealizedPnL.Should().BeGreaterThan(650 * (30_000 - 25_000) - 150, "average cost fell after the bonus shares");
    }

    [Fact]
    public void Oversold_UsesClampedQty_AndFullyOversoldSellEmitsNoEvent()
    {
        var trades = new[]
        {
            Buy("HHV", 50, 10, new DateTime(2026, 1, 5)),
            Sell("HHV", 80, 12, new DateTime(2026, 2, 1)),
            Sell("HHV", 10, 12, new DateTime(2026, 3, 1)),
        };

        var result = PositionBuilder.BuildWithEvents(trades, Array.Empty<CorporateAction>(), Far);

        result.Events.Should().ContainSingle().Which.RealizedPnL.Should().Be(50 * 2);
        result.Events.Sum(e => e.RealizedPnL).Should().Be(result.Positions.Single().RealizedPnL);
    }

    [Fact]
    public void Build_And_BuildWithEvents_ReturnSamePositions()
    {
        var trades = new[] { Buy("HPG", 100, 10, new DateTime(2026, 1, 5)), Sell("HPG", 40, 12, new DateTime(2026, 3, 2), fee: 5) };

        PositionBuilder.Build(trades, Array.Empty<CorporateAction>(), Far)
            .Should().BeEquivalentTo(PositionBuilder.BuildWithEvents(trades, Array.Empty<CorporateAction>(), Far).Positions);
    }
}
