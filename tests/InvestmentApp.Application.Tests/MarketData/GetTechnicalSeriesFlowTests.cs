using FluentAssertions;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Queries.GetTechnicalSeries;
using Moq;

namespace InvestmentApp.Application.Tests.MarketData;

/// <summary>FIFO #18 F2a: ba chuỗi dòng tiền (khối ngoại ròng, tự doanh ròng, thoả thuận) ghép vào chuỗi kỹ thuật theo ngày, chỉ đọc từ kho.</summary>
public class GetTechnicalSeriesFlowTests
{
    private static readonly DateTime D0 = new(2026, 11, 23); // Thứ Hai

    private static TechnicalSeriesResult Prices(params DateTime[] dates) => new() { Symbol = "FPT", Dates = dates.ToList() };

    private static DailyFlowBar Bar(DateTime d, decimal? foreign = null, decimal? prop = null, decimal? put = null)
        => new() { Date = d, ForeignNetVal = foreign, PropNetVal = prop, PutThroughVal = put };

    private static (GetTechnicalSeriesQueryHandler handler, Mock<IDailyFlowStore> store) Setup(TechnicalSeriesResult prices, DailyFlowSeries? stored)
    {
        var service = new Mock<ITechnicalIndicatorService>();
        service.Setup(s => s.GetSeriesAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(prices);
        var store = new Mock<IDailyFlowStore>();
        store.Setup(s => s.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(stored);
        return (new GetTechnicalSeriesQueryHandler(service.Object, store.Object), store);
    }

    private static DailyFlowSeries Stored(params DailyFlowBar[] bars) => new("FPT", DateTime.UtcNow, bars);

    [Fact]
    public async Task Joins_flow_to_prices_by_date_and_keeps_unadjusted_full_dong_values()
    {
        var (h, _) = Setup(Prices(D0, D0.AddDays(1), D0.AddDays(2)),
            Stored(Bar(D0, 1_500_000_000m, -200_000_000m, 3_000_000_000m), Bar(D0.AddDays(2), -4_000_000_000m, 7_000_000_000m, 0m)));

        var r = await h.Handle(new GetTechnicalSeriesQuery { Symbol = "FPT" }, default);

        r.ForeignNetVal.Should().Equal(1_500_000_000m, null, -4_000_000_000m);
        r.PropNetVal.Should().Equal(-200_000_000m, null, 7_000_000_000m);
        r.PutThroughVal.Should().Equal(3_000_000_000m, null, 0m);
    }

    [Fact]
    public async Task A_day_missing_on_either_side_is_null_never_zero()
    {
        // Giá có 24/11 mà dòng tiền không có; dòng tiền có 26/11 mà giá không có.
        var (h, _) = Setup(Prices(D0, D0.AddDays(1)), Stored(Bar(D0, 5m), Bar(D0.AddDays(3), 9m)));

        var r = await h.Handle(new GetTechnicalSeriesQuery { Symbol = "FPT" }, default);

        r.ForeignNetVal.Should().Equal(5m, null);
        r.ForeignNetVal.Should().HaveCount(r.Dates.Count);
    }

    [Fact]
    public async Task The_join_is_by_calendar_day_whatever_time_of_day_either_side_carries()
    {
        var (h, _) = Setup(Prices(D0.AddHours(7), D0.AddDays(1)), Stored(Bar(D0.AddHours(15), 5m), Bar(D0.AddDays(1).AddHours(2), 6m)));

        var r = await h.Handle(new GetTechnicalSeriesQuery { Symbol = "FPT" }, default);

        r.ForeignNetVal.Should().Equal(5m, 6m);
    }

    [Fact]
    public async Task A_null_field_on_a_stored_day_stays_null()
    {
        var (h, _) = Setup(Prices(D0), Stored(Bar(D0, foreign: null, prop: 8m, put: null)));

        var r = await h.Handle(new GetTechnicalSeriesQuery { Symbol = "FPT" }, default);

        r.ForeignNetVal.Should().Equal(new decimal?[] { null });
        r.PropNetVal.Should().Equal(8m);
        r.PutThroughVal.Should().Equal(new decimal?[] { null });
    }

    [Fact]
    public async Task Stored_data_gives_status_ok_the_as_of_date_and_the_caveat_note()
    {
        var (h, _) = Setup(Prices(D0, D0.AddDays(1)), Stored(Bar(D0, 1m), Bar(D0.AddDays(1), 2m)));

        var r = await h.Handle(new GetTechnicalSeriesQuery { Symbol = "FPT" }, default);

        r.FlowStatus.Should().Be("ok");
        r.FlowAsOf.Should().Be(D0.AddDays(1));
        r.FlowNote.Should().Contain("ETF").And.Contain("tạo lập").And.Contain("không phải bằng chứng").And.Contain("đồng đầy đủ");
    }

    /// <summary>Agent trích nguyên văn câu này nên MỘT chữ đổi là phải đỏ (cả REST lẫn MCP đều lấy từ đây).</summary>
    private const string Verbatim = "Sự thật đã công bố (đồng đầy đủ, chưa điều chỉnh): khối ngoại ròng và tự doanh ròng, dương = mua ròng; thoả thuận không chia hướng mua bán. Đây là AI đã giao dịch, không phải ai đúng, và không phải bằng chứng về ý định hay tín hiệu mua. Khối ngoại ròng thường lẫn việc tạo lập/hoàn trả chứng chỉ quỹ ETF và cơ cấu lại chỉ số (cơ học, không phải quan điểm); tự doanh có thể là tạo lập thị trường hoặc phòng hộ cho ETF và chứng quyền có bảo đảm.";

    [Fact]
    public async Task The_flow_note_is_pinned_verbatim_in_the_REST_result_and_in_the_handler_constant()
    {
        var (h, _) = Setup(Prices(D0), Stored(Bar(D0, 1m)));

        var r = await h.Handle(new GetTechnicalSeriesQuery { Symbol = "FPT" }, default);

        r.FlowNote.Should().Be(Verbatim);
        GetTechnicalSeriesQueryHandler.FlowCaveat.Should().Be(Verbatim);
    }

    [Fact]
    public async Task A_symbol_with_no_stored_flow_says_none_with_aligned_null_arrays()
    {
        var (h, _) = Setup(Prices(D0, D0.AddDays(1)), null);

        var r = await h.Handle(new GetTechnicalSeriesQuery { Symbol = "FPT" }, default);

        r.FlowStatus.Should().Be("none");
        r.FlowAsOf.Should().BeNull();
        r.FlowNote.Should().BeNull();
        r.ForeignNetVal.Should().Equal(new decimal?[] { null, null });
        r.PropNetVal.Should().HaveCount(2);
        r.PutThroughVal.Should().HaveCount(2);
    }

    [Fact]
    public async Task Stored_days_that_never_meet_the_price_dates_count_as_none()
    {
        var (h, _) = Setup(Prices(D0), Stored(Bar(D0.AddDays(30), 1m)));

        var r = await h.Handle(new GetTechnicalSeriesQuery { Symbol = "FPT" }, default);

        r.FlowStatus.Should().Be("none");
        r.ForeignNetVal.Should().Equal(new decimal?[] { null });
    }

    [Fact]
    public async Task A_dead_store_never_breaks_the_series_and_reports_unavailable()
    {
        var service = new Mock<ITechnicalIndicatorService>();
        service.Setup(s => s.GetSeriesAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(Prices(D0));
        var store = new Mock<IDailyFlowStore>();
        store.Setup(s => s.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ThrowsAsync(new TimeoutException("mongo"));
        var h = new GetTechnicalSeriesQueryHandler(service.Object, store.Object);

        var r = await h.Handle(new GetTechnicalSeriesQuery { Symbol = "FPT" }, default);

        r.FlowStatus.Should().Be("unavailable");
        r.Dates.Should().HaveCount(1);
        r.ForeignNetVal.Should().Equal(new decimal?[] { null });
    }

    [Fact]
    public async Task Cancellation_is_not_swallowed()
    {
        var service = new Mock<ITechnicalIndicatorService>();
        service.Setup(s => s.GetSeriesAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(Prices(D0));
        var store = new Mock<IDailyFlowStore>();
        store.Setup(s => s.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ThrowsAsync(new OperationCanceledException());
        var h = new GetTechnicalSeriesQueryHandler(service.Object, store.Object);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = () => h.Handle(new GetTechnicalSeriesQuery { Symbol = "FPT" }, cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task Reads_the_store_only_with_the_normalised_symbol_and_never_when_there_are_no_price_dates()
    {
        var (h, store) = Setup(Prices(D0), Stored(Bar(D0, 1m)));
        await h.Handle(new GetTechnicalSeriesQuery { Symbol = " fpt " }, default);
        store.Verify(s => s.GetAsync("FPT", It.IsAny<CancellationToken>()), Times.Once);

        var (h2, store2) = Setup(Prices(), Stored(Bar(D0, 1m)));
        var r = await h2.Handle(new GetTechnicalSeriesQuery { Symbol = "FPT" }, default);
        store2.Verify(s => s.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        r.FlowStatus.Should().Be("none");
    }

    [Fact]
    public async Task Without_a_store_wired_the_handler_still_works_and_says_none()
    {
        var service = new Mock<ITechnicalIndicatorService>();
        service.Setup(s => s.GetSeriesAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(Prices(D0));
        var h = new GetTechnicalSeriesQueryHandler(service.Object);

        var r = await h.Handle(new GetTechnicalSeriesQuery { Symbol = "FPT" }, default);

        r.FlowStatus.Should().Be("none");
    }
}
