using FluentAssertions;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Queries.GetValuationPicture;
using InvestmentApp.Application.MarketData.Screener;
using InvestmentApp.Application.MarketData.Valuation;
using Moq;

namespace InvestmentApp.Application.Tests.MarketData.Valuation;

public class ValuationQueryAndScreenerTests
{
    [Theory]
    [InlineData("")]
    [InlineData("AB")]
    [InlineData("ABCDEFGHIJK")]
    [InlineData("F&T")]
    public async Task The_handler_refuses_an_invalid_symbol_before_calling_anything(string bad)
    {
        var svc = new Mock<IValuationPictureService>();

        var act = async () => await new GetValuationPictureQueryHandler(svc.Object).Handle(new GetValuationPictureQuery { Symbol = bad }, default);

        await act.Should().ThrowAsync<ArgumentException>();
        svc.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task The_handler_normalises_the_symbol_and_returns_the_picture()
    {
        var svc = new Mock<IValuationPictureService>();
        var picture = new ValuationPicture { Symbol = "FPT" };
        svc.Setup(s => s.GetAsync("FPT", It.IsAny<CancellationToken>())).ReturnsAsync(picture);

        (await new GetValuationPictureQueryHandler(svc.Object).Handle(new GetValuationPictureQuery { Symbol = " fpt " }, default)).Should().BeSameAs(picture);
    }

    [Fact]
    public async Task An_unknown_symbol_is_a_not_found_not_a_server_error()
    {
        var svc = new Mock<IValuationPictureService>();
        svc.Setup(s => s.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync((ValuationPicture?)null);

        var act = async () => await new GetValuationPictureQueryHandler(svc.Object).Handle(new GetValuationPictureQuery { Symbol = "ZZZ" }, default);

        await act.Should().ThrowAsync<KeyNotFoundException>();
    }

    [Fact]
    public async Task A_symbol_truly_outside_the_universe_says_it_is_not_in_the_screener_data()
    {
        var svc = new Mock<IValuationPictureService>();
        svc.Setup(s => s.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync((ValuationPicture?)null);

        var act = async () => await new GetValuationPictureQueryHandler(svc.Object).Handle(new GetValuationPictureQuery { Symbol = "ZZZ" }, default);

        (await act.Should().ThrowAsync<KeyNotFoundException>()).Which.Message.Should().Be("Mã ZZZ không có trong dữ liệu sàng lọc.");
    }

    [Fact]
    public async Task An_unavailable_screener_is_not_turned_into_a_not_found_and_keeps_its_retry_wording()
    {
        var svc = new Mock<IValuationPictureService>();
        svc.Setup(s => s.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvestmentApp.Application.Common.DataSourceUnavailableException("Dữ liệu sàng lọc tạm thời chưa có, thử lại sau."));

        var act = async () => await new GetValuationPictureQueryHandler(svc.Object).Handle(new GetValuationPictureQuery { Symbol = "FPT" }, default);

        var ex = (await act.Should().ThrowAsync<InvestmentApp.Application.Common.DataSourceUnavailableException>()).Which;
        ex.Message.Should().Be("Dữ liệu sàng lọc tạm thời chưa có, thử lại sau.");
        ex.Message.Should().NotContain("không có trong dữ liệu sàng lọc");
    }

    private static ScreenerRow R(string sym, string group, decimal pe, decimal roe = 20m)
        => new(sym, "HOSE", group, 2_000m, 20_000m, 1_000_000m, 20_000m, pe, 1m, roe, 5m, 100m, 60, 60, 60, 1m);

    [Fact]
    public void Every_passed_row_gets_its_own_industry_comparison_with_no_extra_source_call()
    {
        var rows = Enumerable.Range(0, 6).Select(i => R($"S{i}", "2000", 5m + i)).ToList();
        var snapshot = new ScreenerSnapshot { Rows = rows, AsOf = DateTimeOffset.UtcNow, Hose = new HoseLists(Array.Empty<HoseStatusEntry>(), Array.Empty<HoseDelisting>()) };

        var result = ScreenerRules.Evaluate(snapshot, new ScreenerCriteria().Clamped());

        result.Passed.Should().HaveCount(6);
        var s0 = result.Passed.Single(p => p.Symbol == "S0");
        s0.Industry.Should().NotBeNull();
        s0.Industry!.Group.Should().Be("2000");
        s0.Industry.GroupSize.Should().Be(6);
        s0.Industry.Metrics.Single(m => m.Key == "pe4q").Percentile.Should().Be(8);
        result.IndustryNote.Should().Be(ValuationPicture.GranularityNote);
    }

    [Fact]
    public void The_comparison_covers_the_WHOLE_universe_not_only_the_rows_that_passed_the_criteria()
    {
        // 3 mã đạt, 3 mã bị loại vì ROE thấp: nhóm so sánh vẫn là 6 mã
        var rows = Enumerable.Range(0, 3).Select(i => R($"OK{i}", "2000", 5m + i, 20m))
            .Concat(Enumerable.Range(0, 3).Select(i => R($"LOW{i}", "2000", 20m + i, 2m))).ToList();
        var snapshot = new ScreenerSnapshot { Rows = rows, AsOf = DateTimeOffset.UtcNow, Hose = new HoseLists(Array.Empty<HoseStatusEntry>(), Array.Empty<HoseDelisting>()) };

        var result = ScreenerRules.Evaluate(snapshot, new ScreenerCriteria().Clamped());

        result.Passed.Should().HaveCount(3);
        result.Passed[0].Industry!.GroupSize.Should().Be(6);
        result.Passed[0].Industry!.Metrics.Single(m => m.Key == "pe4q").PeerCount.Should().Be(6);
    }

    [Fact]
    public void HOSE_rows_held_back_as_unverified_also_carry_their_industry_comparison()
    {
        var rows = Enumerable.Range(0, 6).Select(i => R($"S{i}", "2000", 5m + i)).ToList();
        // Chưa kiểm được danh sách diện đặc biệt (Hose = null): mọi mã HOSE đạt tiêu chí nằm ở unverifiedHose, không ở passed.
        var snapshot = new ScreenerSnapshot { Rows = rows, AsOf = DateTimeOffset.UtcNow, Hose = null };

        var result = ScreenerRules.Evaluate(snapshot, new ScreenerCriteria().Clamped());

        result.Passed.Should().BeEmpty();
        result.UnverifiedHose.Should().HaveCount(6);
        var s0 = result.UnverifiedHose.Single(p => p.Symbol == "S0");
        s0.Industry.Should().NotBeNull();
        s0.Industry!.Group.Should().Be("2000");
        s0.Industry.GroupSize.Should().Be(6);
        s0.Industry.Metrics.Single(m => m.Key == "pe4q").Percentile.Should().Be(8);
    }

    [Fact]
    public void An_unavailable_snapshot_still_returns_without_industry_work()
    {
        var result = ScreenerRules.Evaluate(new ScreenerSnapshot { UnavailableReason = "x" }, new ScreenerCriteria().Clamped());

        result.Status.Should().Be("unavailable");
        result.Passed.Should().BeEmpty();
    }
}
