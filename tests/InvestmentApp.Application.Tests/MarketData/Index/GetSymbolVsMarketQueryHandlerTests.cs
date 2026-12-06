using FluentAssertions;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Queries.GetCompanyFundamentals;
using InvestmentApp.Application.MarketData.Queries.GetSymbolVsMarket;
using InvestmentApp.Application.MarketData.Screener;
using MediatR;
using Moq;
using Xunit;

namespace InvestmentApp.Application.Tests.MarketData.Index;

public class GetSymbolVsMarketQueryHandlerTests
{
    private sealed class FixedTime(DateTime utc) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(utc, TimeSpan.Zero);
    }

    private static readonly DateTime Last = new(2026, 12, 4);
    private static readonly DateTime Now = new(2026, 12, 5, 12, 0, 0, DateTimeKind.Utc);

    private readonly Mock<IMarketContextService> _market = new();
    private readonly Mock<IMarketDataProvider> _prices = new();
    private readonly Mock<IMediator> _mediator = new();

    private GetSymbolVsMarketQueryHandler Sut() => new(_market.Object, _prices.Object, _mediator.Object, new FixedTime(Now));

    private static List<StockPriceData> Bars(string symbol, decimal start, int n, decimal step) =>
        Enumerable.Range(0, n).Select(i => new StockPriceData
        {
            Symbol = symbol, Date = Last.AddDays(-(n - 1 - i)), Open = start, High = start, Low = start,
            Close = start + i * step + (i % 3) * step / 2, Volume = 1, IsAdjusted = true
        }).ToList();

    private void Market(bool available = true)
    {
        var bars = available ? Bars("VNINDEX", 1500m, 80, 2m) : new List<StockPriceData>();
        var ctx = available
            ? new MarketContext { Available = true, State = MarketContext.StateFavourable, StateLabel = "Thị trường thuận", AsOf = Last, Banner = "b" }
            : MarketContext.Unavailable("stale");
        _market.Setup(m => m.GetSnapshotAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new MarketSnapshot(ctx, bars));
    }

    private void Stock(string symbol = "FPT") =>
        _prices.Setup(p => p.GetHistoricalPricesAsync(symbol, It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Bars(symbol, 100_000m, 80, 300m));

    private void Beta(decimal? beta) =>
        _mediator.Setup(m => m.Send(It.IsAny<GetCompanyFundamentalsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CompanyFundamentalsDto { Symbol = "FPT", Indicators = new FinanceIndicators { Beta = beta } });

    [Fact]
    public async Task compares_the_normalised_symbol_using_the_snapshot_bars_and_the_provider_beta()
    {
        Market(); Stock(); Beta(1.31m);

        var r = await Sut().Handle(new GetSymbolVsMarketQuery { Symbol = " fpt " }, default);

        r.Symbol.Should().Be("FPT");
        r.Available.Should().BeTrue();
        r.Beta.Value.Should().Be(1.31m);
        r.AlignedSessions.Should().Be(80);
        r.Market.State.Should().Be("thuan");
        _prices.Verify(p => p.GetHistoricalPricesAsync("FPT", It.IsAny<DateTime>(), It.Is<DateTime>(d => d == Now), It.IsAny<CancellationToken>()), Times.Once);
        _mediator.Verify(m => m.Send(It.Is<GetCompanyFundamentalsQuery>(q => q.Symbol == "FPT"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task asks_the_provider_for_400_calendar_days_of_stock_bars_ending_now()
    {
        Market(); Stock(); Beta(1m);

        await Sut().Handle(new GetSymbolVsMarketQuery { Symbol = "FPT" }, default);

        _prices.Verify(p => p.GetHistoricalPricesAsync("FPT", Now.AddDays(-400), Now, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task reads_the_index_once_through_the_snapshot_never_a_second_index_fetch()
    {
        Market(); Stock(); Beta(1m);

        await Sut().Handle(new GetSymbolVsMarketQuery { Symbol = "FPT" }, default);

        _market.Verify(m => m.GetSnapshotAsync(It.IsAny<CancellationToken>()), Times.Once);
        _market.Verify(m => m.GetAsync(It.IsAny<CancellationToken>()), Times.Never);
        _prices.Verify(p => p.GetHistoricalPricesAsync("VNINDEX", It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task a_beta_that_cannot_be_fetched_does_not_break_the_comparison()
    {
        Market(); Stock();
        _mediator.Setup(m => m.Send(It.IsAny<GetCompanyFundamentalsQuery>(), It.IsAny<CancellationToken>())).ThrowsAsync(new KeyNotFoundException("x"));

        var r = await Sut().Handle(new GetSymbolVsMarketQuery { Symbol = "FPT" }, default);

        r.Available.Should().BeTrue();
        r.Beta.Value.Should().BeNull();
        r.Beta.Note.Should().Be("chưa có");
    }

    [Fact]
    public async Task an_unavailable_market_skips_the_stock_price_fetch_and_stays_closed()
    {
        Market(available: false); Beta(0.9m);

        var r = await Sut().Handle(new GetSymbolVsMarketQuery { Symbol = "FPT" }, default);

        r.Available.Should().BeFalse();
        r.UnavailableCode.Should().Be("market-unavailable");
        _prices.Verify(p => p.GetHistoricalPricesAsync(It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task a_stock_price_failure_is_no_data_not_an_exception()
    {
        Market(); Beta(1m);
        _prices.Setup(p => p.GetHistoricalPricesAsync("FPT", It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>())).ThrowsAsync(new HttpRequestException("down"));

        var r = await Sut().Handle(new GetSymbolVsMarketQuery { Symbol = "FPT" }, default);

        r.Available.Should().BeFalse();
        r.UnavailableCode.Should().Be("no-stock-data");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("VNINDEX")]
    [InlineData("vn-index")]
    public async Task an_empty_symbol_or_the_index_itself_is_rejected_before_any_fetch(string symbol)
    {
        var act = () => Sut().Handle(new GetSymbolVsMarketQuery { Symbol = symbol }, default);

        await act.Should().ThrowAsync<ArgumentException>();
        _market.Verify(m => m.GetSnapshotAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task cancellation_is_not_swallowed()
    {
        Market(); Stock();
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        _mediator.Setup(m => m.Send(It.IsAny<GetCompanyFundamentalsQuery>(), It.IsAny<CancellationToken>())).ThrowsAsync(new OperationCanceledException(cts.Token));

        var act = () => Sut().Handle(new GetSymbolVsMarketQuery { Symbol = "FPT" }, cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }
}
