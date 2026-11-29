using FluentAssertions;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Domain.Constants;
using InvestmentApp.Domain.Entities;
using InvestmentApp.Domain.ValueObjects;
using InvestmentApp.Infrastructure.Services.Flow;
using InvestmentApp.Infrastructure.Services.Screener;
using Moq;
using Xunit;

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

    private sealed class FixedClock(DateTime utc) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(utc, TimeSpan.Zero);
    }

    private static readonly DateTime Now = new(2026, 11, 30, 3, 0, 0, DateTimeKind.Utc);

    private static (FlowTrackedSymbols Sut, Mock<IFlowSymbolInterest> Interest) BuildWithInterest(
        IEnumerable<Watchlist> watchlists, IEnumerable<Trade> trades, params FlowInterest[] interest)
    {
        var w = new Mock<IWatchlistRepository>();
        w.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(watchlists);
        var t = new Mock<ITradeRepository>();
        t.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(trades);
        var i = new Mock<IFlowSymbolInterest>();
        i.Setup(x => x.GetRecentAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>())).ReturnsAsync(interest);
        return (new FlowTrackedSymbols(w.Object, t.Object, i.Object, new FixedClock(Now)), i);
    }

    private static FlowTrackedSymbols Build(IEnumerable<Watchlist> watchlists, IEnumerable<Trade> trades, params FlowInterest[] interest)
        => BuildWithInterest(watchlists, trades, interest).Sut;

    [Fact]
    public async Task Open_positions_come_first_then_watchlists_then_recent_interest_without_duplicates_and_without_the_vn30_basket()
    {
        var sut = Build(new[] { Watch(false, "ZZZ", "fpt", " aaa ") },
            new[] { T("QQQ", TradeType.BUY, 100), T("ZZZ", TradeType.BUY, 5) },
            new FlowInterest("VIEWED", Now.AddDays(-1), null), new FlowInterest("AAA", Now.AddDays(-1), null));

        var symbols = await sut.GetAsync(60);

        symbols.Select(s => s.Symbol).Should().Equal("QQQ", "ZZZ", "AAA", "FPT", "VIEWED");
        symbols.Select(s => s.Tier).Should().Equal(1, 1, 2, 2, 3);
        symbols.Select(s => s.Symbol).Should().NotContain(Vn30Basket.Symbols.Where(v => v != "FPT"), "rổ VN30 không còn được theo dõi mặc định");
    }

    [Fact]
    public async Task Recent_interest_is_ordered_most_recently_seen_first()
    {
        var sut = Build(Array.Empty<Watchlist>(), Array.Empty<Trade>(),
            new FlowInterest("OLDV", Now.AddDays(-10), null), new FlowInterest("NEWV", Now.AddDays(-1), null),
            new FlowInterest("REQQ", Now.AddDays(-12), Now.AddHours(-2)));

        (await sut.GetAsync(60)).Select(s => s.Symbol).Should().Equal("REQQ", "NEWV", "OLDV");
    }

    [Fact]
    public async Task The_store_is_asked_only_for_the_last_14_days()
    {
        var (sut, interest) = BuildWithInterest(Array.Empty<Watchlist>(), Array.Empty<Trade>());

        await sut.GetAsync(60);

        interest.Verify(i => i.GetRecentAsync(Now.AddDays(-14), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task A_symbol_requested_within_the_window_is_flagged_whatever_its_tier()
    {
        var sut = Build(new[] { Watch(false, "WWW") }, new[] { T("PPP", TradeType.BUY, 10) },
            new FlowInterest("PPP", Now.AddDays(-3), Now.AddHours(-1)), new FlowInterest("WWW", Now.AddDays(-3), null),
            new FlowInterest("OLDREQ", Now.AddDays(-20), Now.AddDays(-20)));

        var symbols = (await sut.GetAsync(60)).ToDictionary(s => s.Symbol);

        symbols["PPP"].Requested.Should().BeTrue();
        symbols["PPP"].Tier.Should().Be(1);
        symbols["WWW"].Requested.Should().BeFalse();
        symbols.Should().NotContainKey("OLDREQ", "mối quan tâm cũ hơn 14 ngày không còn được theo dõi");
    }

    [Fact]
    public async Task Deleted_watchlists_and_closed_positions_are_not_tracked()
    {
        var sut = Build(new[] { Watch(true, "DEL") },
            new[] { T("OLD", TradeType.BUY, 100), T("OLD", TradeType.SELL, 100), T("PART", TradeType.BUY, 100), T("PART", TradeType.SELL, 40) });

        var symbols = (await sut.GetAsync(60)).Select(s => s.Symbol).ToList();

        symbols.Should().NotContain(new[] { "DEL", "OLD" });
        symbols.Should().Contain("PART");
    }

    [Fact]
    public async Task The_result_is_capped_and_lower_tiers_are_cut_first()
    {
        var sut = Build(new[] { Watch(false, Enumerable.Range(0, 100).Select(i => $"W{i:000}").ToArray()) }, new[] { T("POS", TradeType.BUY, 5) },
            new FlowInterest("VIEWED", Now.AddDays(-1), null));

        var sixty = await sut.GetAsync(60);
        sixty.Should().HaveCount(60);
        sixty.First().Symbol.Should().Be("POS");
        sixty.Select(s => s.Symbol).Should().NotContain("VIEWED", "tầng ba bị cắt trước");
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
