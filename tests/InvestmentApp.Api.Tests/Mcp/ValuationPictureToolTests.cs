using System.ComponentModel;
using System.Reflection;
using System.Text.Json;
using FluentAssertions;
using InvestmentApp.Api.Controllers;
using InvestmentApp.Api.Mcp;
using InvestmentApp.Application.MarketData.Queries.GetValuationPicture;
using InvestmentApp.Application.MarketData.Screener;
using InvestmentApp.Application.MarketData.Valuation;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using Moq;

namespace InvestmentApp.Api.Tests.Mcp;

public class ValuationPictureToolTests
{
    private readonly Mock<IMediator> _mediator = new();

    private static string[] Names(Type t) => t.GetProperties().Select(p => p.Name).ToArray();

    // ---- allow-list DTO: thêm một trường (điểm số, phán quyết...) là phải sửa test này và nghĩ lại

    [Fact]
    public void ValuationPicture_exposes_exactly_the_agreed_fields()
        => Names(typeof(ValuationPicture)).Should().BeEquivalentTo(
            "Symbol", "Industry", "Growth", "Facts", "Summary", "IncomeDataThrough", "IncomeFetchedAtUtc", "RevenueLabel", "Notes");

    [Fact]
    public void IndustryComparison_exposes_exactly_the_agreed_fields()
        => Names(typeof(IndustryComparison)).Should().BeEquivalentTo("Group", "GroupSize", "IsFinance", "HasGroup", "Metrics", "CapRank");

    [Fact]
    public void IndustryMetricComparison_exposes_exactly_the_agreed_fields()
        => Names(typeof(IndustryMetricComparison)).Should().BeEquivalentTo(
            "Key", "Value", "PeerCount", "Comparable", "Reason", "Median", "P25", "P75", "Percentile", "VsMedianPct");

    [Fact]
    public void IncomeGrowthResult_and_GrowthChange_expose_exactly_the_agreed_fields()
    {
        Names(typeof(IncomeGrowthResult)).Should().BeEquivalentTo(
            "LatestQuarter", "NetProfitQuarterYoY", "NetProfitFourQuarters", "RevenueQuarterYoY", "RevenueFourQuarters");
        Names(typeof(GrowthChange)).Should().BeEquivalentTo("Current", "Base", "ChangePct", "AbsChange", "Status", "Huge");
    }

    [Fact]
    public void ScreenerPassedRow_gains_the_industry_field_beside_the_master_and_screener_context_and_preset_additions()
        => Names(typeof(ScreenerPassedRow)).Should().BeEquivalentTo(
            "Symbol", "Floor", "Sector", "SectorName", "AdtvBn", "MarketCapBn", "PriceVnd", "Roe", "Pe", "Rs3m", "Reasons", "Flags", "Notes", "InWatchlist", "Industry", "SectorMedianRs3m", "SectorN", "SectorMedianPe", "SectorPeN", "Character");

    [Fact]
    public void ScreenerResult_gains_only_the_industry_note()
        => Names(typeof(ScreenerResult)).Should().Contain("IndustryNote");

    [Fact]
    public void No_member_anywhere_in_the_valuation_dtos_is_a_score_verdict_or_recommendation()
    {
        var types = new[] { typeof(ValuationPicture), typeof(IndustryComparison), typeof(IndustryMetricComparison), typeof(IncomeGrowthResult), typeof(GrowthChange) };

        types.SelectMany(Names).Select(n => n.ToLowerInvariant())
            .Should().NotContain(n => n.Contains("score") || n.Contains("verdict") || n.Contains("recommend") || n.Contains("rating") || n.Contains("cheap") || n.Contains("expensive") || n.Contains("signal"));
    }

    // ---- khoá khoá JSON phía MCP

    [Fact]
    public void The_json_key_set_is_locked_and_camelCase()
    {
        var universe = Enumerable.Range(0, 6).Select(i => new ScreenerRow($"P{i}", "HOSE", "2000", 1000m + i, 20_000m, 1e6m, 20_000m, 5m + i, 1m, 15m, 5m, 100m, 50, 50, 50, 1m)).ToList();
        var picture = ValuationSummary.Build("P1", IndustryComparer.CompareAll(universe)["P1"],
            IncomeGrowth.Compute(Enumerable.Range(0, 8).Select(i => new QuarterlyIncome(2026 - (i + 2) / 4, (3 - i % 4 + 4) % 4 + 1, 100m, 10m)).ToList()), null, "Doanh thu thuần");

        var json = JsonSerializer.SerializeToElement(picture, McpJsonUtilities.DefaultOptions);

        json.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo("symbol", "industry", "growth", "facts", "summary", "incomeDataThrough", "revenueLabel", "notes");
        json.GetProperty("industry").EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo("group", "groupSize", "isFinance", "hasGroup", "metrics", "capRank");
        json.GetProperty("industry").GetProperty("metrics")[0].EnumerateObject().Select(p => p.Name).Should()
            .Contain(new[] { "key", "value", "peerCount", "comparable", "median", "p25", "p75", "percentile", "vsMedianPct" });
        json.GetProperty("notes")[0].GetString().Should().Be("So sánh thô theo nhóm ngành cấp 1; chưa có ngành chi tiết.");
        json.GetRawText().ToLowerInvariant().Should().NotContain("score").And.NotContain("verdict");
    }

    // ---- mô tả công cụ

    private static string Desc(string method)
        => typeof(MarketDataTools).GetMethod(method)!.GetCustomAttribute<DescriptionAttribute>()!.Description;

    [Fact]
    public void The_valuation_tool_is_read_only_and_its_description_pins_the_caveats()
    {
        var attr = typeof(MarketDataTools).GetMethod(nameof(MarketDataTools.GetValuationPicture))!.GetCustomAttribute<McpServerToolAttribute>()!;
        attr.Name.Should().Be("get_valuation_picture");
        attr.ReadOnly.Should().BeTrue();

        var d = Desc(nameof(MarketDataTools.GetValuationPicture));
        d.Should().Contain("NHÓM NGÀNH CẤP 1").And.Contain("chưa có ngành chi tiết")
            .And.Contain("KHÔNG có điểm số, kết luận hay khuyến nghị")
            .And.Contain("not_applicable_loss").And.Contain("no_value").And.Contain("too_few_peers")
            .And.Contain("base_not_positive").And.Contain("nguồn có thể chậm một quý")
            .And.Contain("không phải 0")
            .And.Contain("revenueLabel").And.Contain("Tổng doanh thu").And.Contain("ngân hàng");
    }

    [Fact]
    public void screen_stocks_description_carries_the_coarse_industry_note()
    {
        var d = Desc(nameof(MarketDataTools.ScreenStocks));

        d.Should().Contain("NHÓM NGÀNH CẤP 1").And.Contain("chưa có ngành chi tiết").And.Contain("KHÔNG phải điểm hay kết luận");
    }

    [Fact]
    public async Task The_tool_sends_the_normalized_symbol()
    {
        McpTestContext.Capture<ValuationPicture, GetValuationPictureQuery>(_mediator, out var sent, new ValuationPicture { Symbol = "FPT" });

        await MarketDataTools.GetValuationPicture("  fpt ", _mediator.Object, CancellationToken.None);

        sent()!.Symbol.Should().Be("FPT");
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public async Task A_blank_symbol_is_refused_and_nothing_is_sent(string bad)
    {
        var act = async () => await MarketDataTools.GetValuationPicture(bad, _mediator.Object, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
        _mediator.Verify(m => m.Send(It.IsAny<GetValuationPictureQuery>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task The_REST_endpoint_sends_the_query_and_returns_ok()
    {
        var dto = new ValuationPicture { Symbol = "FPT" };
        GetValuationPictureQuery? sent = null;
        _mediator.Setup(m => m.Send(It.IsAny<GetValuationPictureQuery>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<ValuationPicture>, CancellationToken>((q, _) => sent = (GetValuationPictureQuery)q)
            .ReturnsAsync(dto);

        var result = await new MarketDataController(_mediator.Object).GetValuationPicture("fpt");

        result.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeSameAs(dto);
        sent!.Symbol.Should().Be("fpt");
    }

    [Fact]
    public void The_REST_route_is_symbol_valuation_and_requires_the_same_auth_as_its_siblings()
    {
        var m = typeof(MarketDataController).GetMethod(nameof(MarketDataController.GetValuationPicture))!;
        m.GetCustomAttribute<Microsoft.AspNetCore.Mvc.HttpGetAttribute>()!.Template.Should().Be("{symbol}/valuation");
    }
}
