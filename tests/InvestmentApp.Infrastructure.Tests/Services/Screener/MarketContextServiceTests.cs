using FluentAssertions;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Infrastructure.Services.Screener;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace InvestmentApp.Infrastructure.Tests.Services.Screener;

public class MarketContextServiceTests
{
    private sealed class FixedTime(DateTime utc) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(utc, TimeSpan.Zero);
    }

    private static readonly DateTime Now = new(2026, 11, 29, 12, 0, 0, DateTimeKind.Utc);

    private readonly Mock<IMarketDataProvider> _provider = new();
    private readonly Mock<ILogger<MarketContextService>> _logger = new();

    private MarketContextService Sut() => new(_provider.Object, new FixedTime(Now), _logger.Object);

    private static List<StockPriceData> Bars(int count, decimal lastRaw)
    {
        var last = new DateTime(2026, 11, 27);
        return Enumerable.Range(0, count).Select(i => new StockPriceData
        {
            Symbol = "VNINDEX", Date = last.AddDays(-(count - 1 - i)), Open = 1_000_000m, High = 1_000_000m, Low = 1_000_000m,
            Close = i == count - 1 ? lastRaw : 1_000_000m, Volume = 1, IsAdjusted = true
        }).ToList();
    }

    private void Returns(List<StockPriceData> bars) =>
        _provider.Setup(p => p.GetHistoricalPricesAsync("VNINDEX", It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>())).ReturnsAsync(bars);

    private void VerifyLogged(LogLevel level, Times times) =>
        _logger.Verify(l => l.Log(level, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(), It.IsAny<Exception?>(), It.IsAny<Func<It.IsAnyType, Exception?, string>>()), times);

    [Fact]
    public async Task the_probe_fixture_1653900_is_read_as_1653_9_points()
    {
        Returns(Bars(60, 1_653_900m));

        var c = await Sut().GetAsync();

        c.Available.Should().BeTrue();
        c.Close.Should().Be(1653.9m);
        VerifyLogged(LogLevel.Warning, Times.Never());
    }

    [Theory]
    [InlineData(10)]
    [InlineData(9_000_000)]
    public async Task a_scale_that_moved_fails_closed_and_logs_a_warning(long lastRaw)
    {
        Returns(Bars(60, lastRaw));

        var c = await Sut().GetAsync();

        c.Available.Should().BeFalse();
        c.UnavailableReason.Should().Be("Chưa có dữ liệu VN-Index");
        c.UnavailableCode.Should().Be("scale-out-of-range");
        VerifyLogged(LogLevel.Warning, Times.Once());
    }

    [Fact]
    public async Task it_asks_the_provider_for_the_vnindex_symbol_once_with_a_window_that_ends_now()
    {
        DateTime? from = null, to = null;
        _provider.Setup(p => p.GetHistoricalPricesAsync("VNINDEX", It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .Callback<string, DateTime, DateTime, CancellationToken>((_, f, t, _) => { from = f; to = t; })
            .ReturnsAsync(Bars(60, 1_650_000m));

        await Sut().GetAsync();

        _provider.Verify(p => p.GetHistoricalPricesAsync("VNINDEX", It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Once);
        to.Should().Be(Now);
        (to!.Value - from!.Value).TotalDays.Should().BeGreaterThan(100);
    }

    [Fact]
    public async Task a_provider_failure_gives_no_data_not_an_exception_and_not_a_default_state()
    {
        _provider.Setup(p => p.GetHistoricalPricesAsync(It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("down"));

        var c = await Sut().GetAsync();

        c.Available.Should().BeFalse();
        c.State.Should().BeNull();
        c.UnavailableCode.Should().Be("error");
        VerifyLogged(LogLevel.Warning, Times.Once());
    }

    [Fact]
    public async Task an_empty_or_short_series_is_no_data()
    {
        Returns(new List<StockPriceData>());
        (await Sut().GetAsync()).UnavailableCode.Should().Be("no-data");

        Returns(Bars(30, 1_650_000m));
        (await Sut().GetAsync()).UnavailableCode.Should().Be("short-history");
        VerifyLogged(LogLevel.Warning, Times.Never());
    }

    [Fact]
    public async Task a_cancelled_call_is_not_swallowed()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        _provider.Setup(p => p.GetHistoricalPricesAsync(It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException(cts.Token));

        var act = () => Sut().GetAsync(cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    // ---- GetSnapshotAsync: cùng MỘT lần đọc nến cho bối cảnh và cho phép so sánh mã với thị trường (không đọc nguồn lần hai)

    [Fact]
    public async Task the_snapshot_carries_the_context_and_the_same_bars_in_points_from_one_provider_read()
    {
        Returns(Bars(60, 1_653_900m));

        var snap = await Sut().GetSnapshotAsync();

        snap.Context.Available.Should().BeTrue();
        snap.Context.Close.Should().Be(1653.9m);
        snap.Bars.Should().HaveCount(60);
        snap.Bars[^1].Close.Should().Be(1653.9m, "cùng quy tắc chia hệ số với bối cảnh");
        snap.Bars[0].Close.Should().Be(1000m);
        _provider.Verify(p => p.GetHistoricalPricesAsync("VNINDEX", It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task an_unavailable_context_has_no_bars_so_a_comparison_fails_closed_too()
    {
        Returns(Bars(30, 1_650_000m));   // short-history
        var snap = await Sut().GetSnapshotAsync();
        snap.Context.UnavailableCode.Should().Be("short-history");
        snap.Bars.Should().BeEmpty();

        Returns(Bars(60, 1_653m));       // sai hệ số
        (await Sut().GetSnapshotAsync()).Bars.Should().BeEmpty();

        _provider.Setup(p => p.GetHistoricalPricesAsync(It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("down"));
        var failed = await Sut().GetSnapshotAsync();
        failed.Context.UnavailableCode.Should().Be("error");
        failed.Bars.Should().BeEmpty();
    }

    [Fact]
    public async Task get_async_is_the_snapshot_context()
    {
        Returns(Bars(60, 1_653_900m));

        var c = await Sut().GetAsync();

        c.Close.Should().Be(1653.9m);
    }

    [Fact]
    public void the_live_probe_and_the_service_use_the_same_symbol()
    {
        MarketContextService.IndexSymbol.Should().Be("VNINDEX");
    }
}
