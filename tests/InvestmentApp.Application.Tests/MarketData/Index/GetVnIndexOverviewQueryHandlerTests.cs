using FluentAssertions;
using InvestmentApp.Application;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Queries.GetVnIndexOverview;
using InvestmentApp.Application.MarketData.Screener;
using InvestmentApp.Domain.Entities;
using Moq;
using Xunit;

namespace InvestmentApp.Application.Tests.MarketData.Index;

public class GetVnIndexOverviewQueryHandlerTests
{
    private sealed class FixedTime(DateTime utc) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(utc, TimeSpan.Zero);
    }

    private static readonly DateTime Now = new(2026, 12, 5, 12, 0, 0, DateTimeKind.Utc);

    private readonly Mock<IMarketContextService> _market = new();
    private readonly Mock<IMarketEventRepository> _events = new();

    private GetVnIndexOverviewQueryHandler Sut() => new(_market.Object, _events.Object, new FixedTime(Now));

    private void Context(MarketContext ctx) => _market.Setup(m => m.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync(ctx);

    private static MarketContext Good() => new() { Available = true, State = MarketContext.StateAdverse, StateLabel = "Thị trường nghịch", Rule = "r", Banner = "b", AsOf = new DateTime(2026, 12, 4), Close = 1650m };

    [Fact]
    public async Task returns_the_market_context_and_the_recent_index_events_newest_first()
    {
        Context(Good());
        _events.Setup(e => e.GetBySymbolAsync("VNINDEX", It.IsAny<DateTime?>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[]
            {
                new MarketEvent("VNINDEX", MarketEventType.Macro, "Cũ", new DateTime(2026, 11, 20), "mô tả cũ", "nguồn A"),
                new MarketEvent("VNINDEX", MarketEventType.News, "Mới", new DateTime(2026, 12, 3), null, null)
            });

        var r = await Sut().Handle(new GetVnIndexOverviewQuery(), default);

        r.Context.State.Should().Be("nghich");
        r.Events.Select(e => e.Title).Should().Equal("Mới", "Cũ");
        r.Events[1].EventType.Should().Be("Macro");
        r.Events[1].Source.Should().Be("nguồn A");
        r.EventsNote.Should().BeNull("có sự kiện thì không cần ghi chú thiếu nguồn");
    }

    [Fact]
    public async Task asks_the_store_for_the_last_30_days_and_caps_the_list_at_10()
    {
        Context(Good());
        DateTime? from = null, to = null;
        _events.Setup(e => e.GetBySymbolAsync("VNINDEX", It.IsAny<DateTime?>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .Callback<string, DateTime?, DateTime?, CancellationToken>((_, f, t, _) => { from = f; to = t; })
            .ReturnsAsync(Enumerable.Range(0, 15).Select(i => new MarketEvent("VNINDEX", MarketEventType.News, $"e{i}", new DateTime(2026, 11, 10).AddDays(i))).ToList());

        var r = await Sut().Handle(new GetVnIndexOverviewQuery(), default);

        from.Should().Be(Now.AddDays(-30));
        to.Should().Be(Now);
        r.Events.Should().HaveCount(10);
        r.Events[0].Title.Should().Be("e14");
    }

    [Fact]
    public async Task no_events_says_there_is_no_index_news_source_instead_of_an_empty_silence()
    {
        Context(Good());
        _events.Setup(e => e.GetBySymbolAsync(It.IsAny<string>(), It.IsAny<DateTime?>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<MarketEvent>());

        var r = await Sut().Handle(new GetVnIndexOverviewQuery(), default);

        r.Events.Should().BeEmpty();
        r.EventsNote.Should().Be("Chưa có sự kiện nào ghi cho VN-Index trong 30 ngày; nguồn tin sự kiện hiện chỉ có theo mã cổ phiếu, chưa có cho chỉ số.");
    }

    [Fact]
    public async Task an_event_store_failure_does_not_break_the_context()
    {
        Context(Good());
        _events.Setup(e => e.GetBySymbolAsync(It.IsAny<string>(), It.IsAny<DateTime?>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("db"));

        var r = await Sut().Handle(new GetVnIndexOverviewQuery(), default);

        r.Context.Available.Should().BeTrue();
        r.Events.Should().BeEmpty();
        r.EventsNote.Should().NotBeNull();
    }

    [Fact]
    public async Task an_unavailable_context_is_passed_through_never_defaulted_to_a_state()
    {
        Context(MarketContext.Unavailable("stale"));
        _events.Setup(e => e.GetBySymbolAsync(It.IsAny<string>(), It.IsAny<DateTime?>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<MarketEvent>());

        var r = await Sut().Handle(new GetVnIndexOverviewQuery(), default);

        r.Context.Available.Should().BeFalse();
        r.Context.State.Should().BeNull();
        r.Context.UnavailableCode.Should().Be("stale");
    }

    [Fact]
    public async Task cancellation_is_not_swallowed()
    {
        Context(Good());
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        _events.Setup(e => e.GetBySymbolAsync(It.IsAny<string>(), It.IsAny<DateTime?>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException(cts.Token));

        var act = () => Sut().Handle(new GetVnIndexOverviewQuery(), cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }
}
