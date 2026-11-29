using FluentAssertions;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Flow;
using InvestmentApp.Application.MarketData.Queries.GetTechnicalSeries;
using Moq;
using Xunit;

namespace InvestmentApp.Application.Tests.MarketData;

/// <summary>
/// Theo dõi theo mối quan tâm (FIFO #18 F2, ADR-0023): xem một mã thì ghi "đã xem" (tối đa một lần mỗi ngày), mã chưa có dữ liệu dòng tiền thì ghi "yêu cầu" (một lần mỗi ngày VN)
/// và trả trạng thái "pending". KHÔNG gọi nguồn trong request: lượt làm mới kế tiếp mới lấy.
/// </summary>
public class FlowInterestTests
{
    private static readonly DateTime Now = new(2026, 11, 30, 3, 0, 0, DateTimeKind.Utc);

    // ---------------- chính sách ghi (hàm thuần)

    [Theory]
    [InlineData(null, true)]
    [InlineData(-3600, false)]                  // 1 giờ trước
    [InlineData(-86400, false)]                 // đúng 1 ngày: chưa "cũ hơn 1 ngày"
    [InlineData(-86401, true)]
    public void viewed_is_written_only_when_the_stored_value_is_older_than_one_day(int? secondsAgo, bool expected)
    {
        DateTime? stored = secondsAgo is { } s ? Now.AddSeconds(s) : null;

        FlowInterestPolicy.ShouldTouchViewed(stored, Now).Should().Be(expected);
    }

    [Fact]
    public void a_request_is_written_once_per_vietnam_calendar_day()
    {
        FlowInterestPolicy.ShouldRequest(null, Now).Should().BeTrue();
        FlowInterestPolicy.ShouldRequest(Now.AddHours(-2), Now).Should().BeFalse("cùng ngày Việt Nam");
        FlowInterestPolicy.ShouldRequest(Now.AddHours(-30), Now).Should().BeTrue("ngày hôm qua");
    }

    [Fact]
    public void the_request_day_boundary_is_vietnam_midnight_not_utc_midnight()
    {
        // 16:59Z ngày 29/11 là 23:59 ngày 29 (VN); 17:00Z là 00:00 ngày 30 (VN).
        var before = new DateTime(2026, 11, 29, 16, 59, 0, DateTimeKind.Utc);
        var after = new DateTime(2026, 11, 29, 17, 0, 0, DateTimeKind.Utc);

        FlowInterestPolicy.ShouldRequest(before, after).Should().BeTrue();
        FlowInterestPolicy.ShouldRequest(after, after.AddHours(5)).Should().BeFalse();
    }

    [Theory]
    [InlineData("FPT", true)]
    [InlineData("fpt ", true)]
    [InlineData("AB", false)]
    [InlineData("", false)]
    [InlineData("ABCDEFGHIJK", false)]
    [InlineData("F-T", false)]
    public void only_plausible_symbols_are_recorded(string symbol, bool expected)
        => FlowInterestPolicy.IsValidSymbol(symbol).Should().Be(expected);

    // ---------------- bộ xử lý chuỗi kỹ thuật

    private sealed class FixedClock(DateTime utc) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(utc, TimeSpan.Zero);
    }

    private static TechnicalSeriesResult Prices(string symbol = "FPT", int days = 2)
        => new() { Symbol = symbol, Dates = Enumerable.Range(0, days).Select(i => new DateTime(2026, 11, 23).AddDays(i)).ToList() };

    private static (GetTechnicalSeriesQueryHandler H, Mock<IDailyFlowStore> Store, Mock<IFlowSymbolInterest> Interest) Setup(
        TechnicalSeriesResult prices, DailyFlowSeries? stored, bool storeThrows = false)
    {
        var service = new Mock<ITechnicalIndicatorService>();
        service.Setup(s => s.GetSeriesAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(prices);
        var store = new Mock<IDailyFlowStore>();
        if (storeThrows) store.Setup(s => s.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("kho chết"));
        else store.Setup(s => s.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(stored);
        var interest = new Mock<IFlowSymbolInterest>();
        interest.Setup(i => i.RequestAsync(It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        return (new GetTechnicalSeriesQueryHandler(service.Object, store.Object, interest.Object, new FixedClock(Now)), store, interest);
    }

    private static DailyFlowSeries Stored() => new("FPT", Now, new[] { new DailyFlowBar { Date = new DateTime(2026, 11, 23), ForeignNetVal = 1m } });

    [Fact]
    public async Task serving_a_valid_symbol_records_that_it_was_viewed_with_the_clock_time()
    {
        var (h, _, interest) = Setup(Prices(), Stored());

        await h.Handle(new GetTechnicalSeriesQuery { Symbol = "fpt" }, default);

        interest.Verify(i => i.TouchViewedAsync("FPT", Now, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task a_symbol_with_no_flow_data_is_requested_and_reported_pending_with_a_note()
    {
        var (h, _, interest) = Setup(Prices(), null);

        var r = await h.Handle(new GetTechnicalSeriesQuery { Symbol = "FPT" }, default);

        r.FlowStatus.Should().Be("pending");
        r.FlowNote.Should().Contain("Đang lấy").And.Contain("15 phút");
        r.ForeignNetVal.Should().OnlyContain(v => v == null).And.HaveCount(2);
        interest.Verify(i => i.RequestAsync("FPT", Now, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task the_pending_note_has_exactly_the_agreed_wording()
    {
        var (h, _, _) = Setup(Prices(), null);

        var r = await h.Handle(new GetTechnicalSeriesQuery { Symbol = "FPT" }, default);

        r.FlowNote.Should().Be("Đang lấy dữ liệu dòng tiền, có sau lượt làm mới kế tiếp (tối đa ~15 phút trong giờ làm việc).");
    }

    [Fact]
    public async Task when_the_request_could_not_be_recorded_the_status_stays_none_and_no_pending_note_is_shown()
    {
        var (h, _, interest) = Setup(Prices(), null);
        interest.Setup(i => i.RequestAsync(It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var r = await h.Handle(new GetTechnicalSeriesQuery { Symbol = "FPT" }, default);

        r.FlowStatus.Should().Be("none");
        (r.FlowNote ?? string.Empty).Should().NotContain("Đang lấy");
    }

    [Fact]
    public async Task a_symbol_that_already_has_flow_data_is_never_requested()
    {
        var (h, _, interest) = Setup(Prices(), Stored());

        var r = await h.Handle(new GetTechnicalSeriesQuery { Symbol = "FPT" }, default);

        r.FlowStatus.Should().Be("ok");
        interest.Verify(i => i.RequestAsync(It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task stored_but_without_a_matching_day_stays_none_and_is_not_requested()
    {
        var stored = new DailyFlowSeries("FPT", Now, new[] { new DailyFlowBar { Date = new DateTime(2020, 1, 2), ForeignNetVal = 1m } });
        var (h, _, interest) = Setup(Prices(), stored);

        var r = await h.Handle(new GetTechnicalSeriesQuery { Symbol = "FPT" }, default);

        r.FlowStatus.Should().Be("none");
        interest.Verify(i => i.RequestAsync(It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task an_unavailable_store_is_not_a_request_and_stays_unavailable()
    {
        var (h, _, interest) = Setup(Prices(), null, storeThrows: true);

        var r = await h.Handle(new GetTechnicalSeriesQuery { Symbol = "FPT" }, default);

        r.FlowStatus.Should().Be("unavailable");
        interest.Verify(i => i.RequestAsync(It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task a_symbol_without_a_price_series_is_neither_viewed_nor_requested()
    {
        var (h, _, interest) = Setup(Prices(days: 0), null);

        var r = await h.Handle(new GetTechnicalSeriesQuery { Symbol = "FPT" }, default);

        r.FlowStatus.Should().Be("none");
        interest.Verify(i => i.TouchViewedAsync(It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
        interest.Verify(i => i.RequestAsync(It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task an_implausible_symbol_is_not_recorded()
    {
        var (h, _, interest) = Setup(Prices("AB"), null);

        var r = await h.Handle(new GetTechnicalSeriesQuery { Symbol = "AB" }, default);

        r.FlowStatus.Should().Be("none");
        interest.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task a_failing_interest_store_never_breaks_the_series_and_the_status_is_not_pending()
    {
        var (h, _, interest) = Setup(Prices(), null);
        interest.Setup(i => i.TouchViewedAsync(It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("db"));
        interest.Setup(i => i.RequestAsync(It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("db"));

        var r = await h.Handle(new GetTechnicalSeriesQuery { Symbol = "FPT" }, default);

        r.Dates.Should().HaveCount(2);
        r.FlowStatus.Should().Be("none", "không ghi nhận được yêu cầu thì không được nói là đang lấy");
    }

    [Fact]
    public async Task cancellation_is_not_swallowed()
    {
        var (h, _, interest) = Setup(Prices(), Stored());
        interest.Setup(i => i.TouchViewedAsync(It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>())).ThrowsAsync(new OperationCanceledException());
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = () => h.Handle(new GetTechnicalSeriesQuery { Symbol = "FPT" }, cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task without_an_interest_store_the_old_behaviour_is_unchanged()
    {
        var service = new Mock<ITechnicalIndicatorService>();
        service.Setup(s => s.GetSeriesAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(Prices());
        var store = new Mock<IDailyFlowStore>();
        store.Setup(s => s.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync((DailyFlowSeries?)null);

        var r = await new GetTechnicalSeriesQueryHandler(service.Object, store.Object).Handle(new GetTechnicalSeriesQuery { Symbol = "FPT" }, default);

        r.FlowStatus.Should().Be("none");
    }
}
