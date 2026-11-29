using FluentAssertions;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Domain.Constants;
using InvestmentApp.Domain.Entities;
using InvestmentApp.Domain.ValueObjects;
using InvestmentApp.Infrastructure.Services.Flow;
using InvestmentApp.Infrastructure.Services.Screener;
using Moq;

namespace InvestmentApp.Infrastructure.Tests.Services.Flow;

public class FlowTrackedSymbolsAndSessionTests
{
    private static Watchlist Watch(bool deleted, params string[] symbols)
    {
        var w = new Watchlist("u1", "w");
        foreach (var s in symbols) w.Items.Add(new WatchlistItem { Symbol = s });
        if (deleted) typeof(Watchlist).GetProperty(nameof(Watchlist.IsDeleted))!.SetValue(w, true);
        return w;
    }

    private static Trade T(string symbol, TradeType type, decimal qty) => new("p1", symbol, type, qty, 10m);

    private static FlowTrackedSymbols Build(IEnumerable<Watchlist> watchlists, IEnumerable<Trade> trades)
    {
        var w = new Mock<IWatchlistRepository>();
        w.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(watchlists);
        var t = new Mock<ITradeRepository>();
        t.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(trades);
        return new FlowTrackedSymbols(w.Object, t.Object);
    }

    [Fact]
    public async Task Vn30_comes_first_then_watchlist_then_open_positions_without_duplicates()
    {
        var sut = Build(new[] { Watch(false, "ZZZ", "fpt", " aaa ") },
            new[] { T("QQQ", TradeType.BUY, 100), T("ZZZ", TradeType.BUY, 5) });

        var symbols = await sut.GetAsync(60);

        symbols.Take(30).Should().Equal(Vn30Basket.Symbols);
        symbols.Skip(30).Should().Equal("AAA", "ZZZ", "QQQ");
    }

    [Fact]
    public async Task Deleted_watchlists_and_closed_positions_are_not_tracked()
    {
        var sut = Build(new[] { Watch(true, "DEL") },
            new[] { T("OLD", TradeType.BUY, 100), T("OLD", TradeType.SELL, 100), T("PART", TradeType.BUY, 100), T("PART", TradeType.SELL, 40) });

        var symbols = await sut.GetAsync(60);

        symbols.Should().NotContain(new[] { "DEL", "OLD" });
        symbols.Should().Contain("PART");
    }

    [Fact]
    public async Task The_result_is_capped()
    {
        var sut = Build(new[] { Watch(false, Enumerable.Range(0, 100).Select(i => $"W{i:000}").ToArray()) }, Array.Empty<Trade>());

        (await sut.GetAsync(60)).Should().HaveCount(60);
        (await sut.GetAsync(10)).Should().HaveCount(10);
        (await sut.GetAsync(0)).Should().BeEmpty();
    }

    private static DateTimeOffset Vn(int d, int h, int mi = 0, int s = 0) => new(2026, 11, d, h, mi, s, TimeSpan.FromHours(7));   // 23/11 là thứ Hai
    private static readonly TimeOnly Close = new(15, 30);

    [Theory]
    [InlineData(23, 15, 29, 59, true)]
    [InlineData(23, 15, 30, 0, false)]
    [InlineData(23, 9, 0, 0, true)]
    [InlineData(23, 0, 0, 0, true)]
    [InlineData(28, 10, 0, 0, false)]    // thứ Bảy
    [InlineData(29, 8, 0, 0, false)]     // chủ nhật
    public void IsTradingDayBeforeClose_boundary(int day, int h, int m, int s, bool expected)
        => ScreenerSession.IsTradingDayBeforeClose(Vn(day, h, m, s), Close).Should().Be(expected);

    [Theory]
    [InlineData(24, 15, 30, 0, 24, 15, 30)]   // thứ Ba đúng 15:30: chính nó
    [InlineData(24, 15, 29, 59, 23, 15, 30)]  // một giây trước: hôm qua
    [InlineData(24, 20, 0, 0, 24, 15, 30)]
    [InlineData(23, 8, 0, 0, 20, 15, 30)]     // thứ Hai trước mở cửa: thứ Sáu tuần trước
    [InlineData(28, 10, 0, 0, 27, 15, 30)]    // thứ Bảy: thứ Sáu
    [InlineData(29, 23, 0, 0, 27, 15, 30)]    // chủ nhật: thứ Sáu
    public void LastCloseAtOrBefore_boundary(int d, int h, int m, int s, int ed, int eh, int em)
        => ScreenerSession.LastCloseAtOrBefore(Vn(d, h, m, s), Close).Should().Be(Vn(ed, eh, em));
}
