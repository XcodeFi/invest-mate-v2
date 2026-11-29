using FluentAssertions;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Flow;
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
    public async Task A_request_older_than_14_days_with_a_recent_view_is_not_flagged_as_requested()
    {
        var sut = Build(Array.Empty<Watchlist>(), Array.Empty<Trade>(), new FlowInterest("VIEW", Now.AddDays(-1), Now.AddDays(-20)));

        var symbols = await sut.GetAsync(60);

        symbols.Should().ContainSingle().Which.Requested.Should().BeFalse("yêu cầu cũ hơn 14 ngày không còn là yêu cầu, dù mã vừa được xem");
    }

    [Fact]
    public async Task The_14_day_window_includes_exactly_14_days_old_and_excludes_one_minute_older()
    {
        FlowInterestPolicy.WindowDays.Should().Be(14);
        var sut = Build(Array.Empty<Watchlist>(), Array.Empty<Trade>(),
            new FlowInterest("EDGE", Now.AddDays(-14), null), new FlowInterest("OUT", Now.AddDays(-14).AddMinutes(-1), null),
            new FlowInterest("REQEDGE", null, Now.AddDays(-14)), new FlowInterest("REQOUT", null, Now.AddDays(-14).AddMinutes(-1)));

        var symbols = (await sut.GetAsync(60)).Select(s => s.Symbol).ToList();

        symbols.Should().BeEquivalentTo(new[] { "EDGE", "REQEDGE" });
    }

    [Fact]
    public async Task The_window_counts_13_9_days_old_interest_and_not_14_1_days_old_with_literal_boundaries()
    {
        var sut = Build(Array.Empty<Watchlist>(), Array.Empty<Trade>(),
            new FlowInterest("IN139", Now.AddDays(-13.9), null), new FlowInterest("OUT141", Now.AddDays(-14.1), null),
            new FlowInterest("REQIN", null, Now.AddDays(-13.9)), new FlowInterest("REQOUT", null, Now.AddDays(-14.1)));

        var symbols = (await sut.GetAsync(60)).ToDictionary(s => s.Symbol);

        symbols.Keys.Should().BeEquivalentTo(new[] { "IN139", "REQIN" });
        symbols["REQIN"].Requested.Should().BeTrue("yêu cầu cách 13,9 ngày vẫn còn trong cửa sổ 14 ngày");
        symbols["IN139"].Requested.Should().BeFalse();
    }

    [Fact]
    public async Task With_equal_flags_the_most_recent_interest_comes_first_for_viewed_and_for_requested_alike()
    {
        var viewed = Build(Array.Empty<Watchlist>(), Array.Empty<Trade>(),
            new FlowInterest("OLDV", Now.AddDays(-9), null), new FlowInterest("NEWV", Now.AddDays(-1), null), new FlowInterest("MIDV", Now.AddDays(-4), null));
        (await viewed.GetAsync(60)).Select(s => s.Symbol).Should().Equal("NEWV", "MIDV", "OLDV");

        var requested = Build(Array.Empty<Watchlist>(), Array.Empty<Trade>(),
            new FlowInterest("OLDR", Now.AddDays(-2), Now.AddDays(-9)), new FlowInterest("NEWR", Now.AddDays(-2), Now.AddHours(-3)), new FlowInterest("MIDR", Now.AddDays(-2), Now.AddDays(-4)));
        (await requested.GetAsync(60)).Select(s => s.Symbol).Should().Equal("NEWR", "MIDR", "OLDR");
    }

    [Fact]
    public async Task A_dead_interest_store_costs_only_tier_three_positions_and_watchlists_are_still_tracked()
    {
        var (sut, interest) = BuildWithInterest(new[] { Watch(false, "WWW") }, new[] { T("PPP", TradeType.BUY, 10) });
        interest.Setup(i => i.GetRecentAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("db"));

        var symbols = await sut.GetAsync(60);

        symbols.Select(s => s.Symbol).Should().Equal("PPP", "WWW");
        symbols.Should().OnlyContain(s => !s.Requested);
    }

    [Fact]
    public async Task A_failing_trade_repository_is_not_swallowed_the_catch_covers_only_the_interest_store()
    {
        var w = new Mock<IWatchlistRepository>();
        w.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<Watchlist>());
        var t = new Mock<ITradeRepository>();
        t.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("trades down"));
        var i = new Mock<IFlowSymbolInterest>();
        i.Setup(x => x.GetRecentAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<FlowInterest>());
        var sut = new FlowTrackedSymbols(w.Object, t.Object, i.Object, new FixedClock(Now));

        await FluentActions.Awaiting(() => sut.GetAsync(60)).Should().ThrowAsync<InvalidOperationException>().WithMessage("trades down");
    }

    [Fact]
    public async Task A_cancelled_request_is_not_swallowed_by_the_interest_store_catch()
    {
        var (sut, interest) = BuildWithInterest(Array.Empty<Watchlist>(), Array.Empty<Trade>());
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        interest.Setup(i => i.GetRecentAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>())).ThrowsAsync(new OperationCanceledException(cts.Token));

        await FluentActions.Awaiting(() => sut.GetAsync(60, cts.Token)).Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task Interest_rows_with_an_empty_symbol_are_dropped_and_padded_lowercase_ones_are_normalised()
    {
        var sut = Build(Array.Empty<Watchlist>(), Array.Empty<Trade>(),
            new FlowInterest("", Now.AddDays(-1), null), new FlowInterest("   ", Now.AddDays(-1), Now.AddHours(-1)),
            new FlowInterest(" req ", Now.AddDays(-1), Now.AddHours(-1)));

        var symbols = await sut.GetAsync(60);

        symbols.Should().ContainSingle();
        symbols[0].Symbol.Should().Be("REQ");
        symbols[0].Requested.Should().BeTrue();
    }

    [Fact]
    public async Task Positions_and_watchlist_symbols_are_normalised_and_blank_ones_are_ignored()
    {
        var sut = Build(new[] { Watch(false, " fpt ", "  ", "") }, new[] { T(" vcb ", TradeType.BUY, 10), T("  ", TradeType.BUY, 10) });

        (await sut.GetAsync(60)).Select(s => s.Symbol).Should().Equal("VCB", "FPT");
    }

    [Fact]
    public async Task Interest_with_the_same_timestamp_is_ordered_by_symbol()
    {
        var sut = Build(Array.Empty<Watchlist>(), Array.Empty<Trade>(),
            new FlowInterest("CCC", Now.AddDays(-1), null), new FlowInterest("AAA", Now.AddDays(-1), null), new FlowInterest("BBB", Now.AddDays(-1), null));

        (await sut.GetAsync(60)).Select(s => s.Symbol).Should().Equal("AAA", "BBB", "CCC");
    }

    // ---------------- chỗ dành riêng cho mã được yêu cầu (tầng ba), kể cả khi tầng một và hai đã đầy

    private static string[] Many(string prefix, int n) => Enumerable.Range(0, n).Select(i => $"{prefix}{i:000}").ToArray();

    [Fact]
    public async Task A_requested_symbol_still_gets_a_slot_when_positions_and_watchlists_already_fill_the_cap()
    {
        var sut = Build(new[] { Watch(false, Many("W", 60)) }, Array.Empty<Trade>(), new FlowInterest("REQ", Now.AddHours(-1), Now.AddHours(-1)));

        var symbols = await sut.GetAsync(60);

        symbols.Should().HaveCount(60);
        symbols.Should().Contain(s => s.Symbol == "REQ" && s.Tier == 3 && s.Requested);
        symbols.Count(s => s.Tier == 2).Should().Be(59);
    }

    [Fact]
    public async Task With_nothing_requested_positions_and_watchlists_keep_all_60_slots_even_if_symbols_were_only_viewed()
    {
        var sut = Build(new[] { Watch(false, Many("W", 60)) }, Array.Empty<Trade>(), new FlowInterest("VIEWED", Now.AddHours(-1), null));

        var symbols = await sut.GetAsync(60);

        symbols.Should().HaveCount(60);
        symbols.Should().OnlyContain(s => s.Tier == 2, "không có yêu cầu thì không chừa chỗ");
    }

    [Fact]
    public async Task The_reserve_is_at_most_five_slots_and_goes_to_the_most_recent_requests()
    {
        var requests = Enumerable.Range(0, 7).Select(i => new FlowInterest($"REQ{i}", Now.AddDays(-1), Now.AddHours(-(i + 1)))).ToArray();
        var sut = Build(new[] { Watch(false, Many("W", 100)) }, Array.Empty<Trade>(), requests);

        var symbols = await sut.GetAsync(60);

        symbols.Should().HaveCount(60);
        symbols.Count(s => s.Tier == 2).Should().Be(55, "tối đa 5 chỗ dành cho yêu cầu");
        symbols.Where(s => s.Tier == 3).Select(s => s.Symbol).Should().Equal("REQ0", "REQ1", "REQ2", "REQ3", "REQ4");
    }

    [Fact]
    public async Task The_reserve_equals_the_number_of_requests_when_fewer_than_five_and_requests_already_in_a_tier_do_not_count()
    {
        var requests = new[] { new FlowInterest("REQA", Now.AddDays(-1), Now.AddHours(-1)), new FlowInterest("REQB", Now.AddDays(-1), Now.AddHours(-2)),
            new FlowInterest("W000", Now.AddDays(-1), Now.AddHours(-3)) };   // W000 đã nằm trong watchlist: không cần chỗ riêng
        var sut = Build(new[] { Watch(false, Many("W", 100)) }, Array.Empty<Trade>(), requests);

        var symbols = await sut.GetAsync(60);

        symbols.Count(s => s.Tier == 2).Should().Be(58, "chỉ REQA và REQB cần chỗ: 60 − 2");
        symbols.Where(s => s.Tier == 3).Select(s => s.Symbol).Should().Equal("REQA", "REQB");
    }

    [Fact]
    public async Task Requested_tier_three_symbols_come_before_merely_viewed_ones_even_if_viewed_more_recently()
    {
        var sut = Build(Array.Empty<Watchlist>(), Array.Empty<Trade>(),
            new FlowInterest("VIEW", Now.AddMinutes(-5), null), new FlowInterest("REQ", Now.AddDays(-2), Now.AddDays(-2)));

        (await sut.GetAsync(60)).Select(s => s.Symbol).Should().Equal("REQ", "VIEW");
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
