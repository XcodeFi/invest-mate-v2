using System.Text.Json;
using System.Text.RegularExpressions;
using FluentAssertions;
using InvestmentApp.Api.Mcp;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Index;
using InvestmentApp.Application.MarketData.Queries.GetSymbolVsMarket;
using InvestmentApp.Application.MarketData.Queries.GetVnIndexOverview;
using InvestmentApp.Application.MarketData.Screener;
using MediatR;
using ModelContextProtocol;
using Moq;

namespace InvestmentApp.Api.Tests.Mcp;

/// <summary>get_vnindex_overview và get_symbol_vs_market (FIFO #30 PR-A): chỉ đọc, bọc đúng query của REST, không lời khuyên.</summary>
public class VnIndexToolsTests
{
    private readonly Mock<IMediator> _mediator = new();

    [Fact]
    public async Task get_symbol_vs_market_sends_the_normalized_symbol()
    {
        McpTestContext.Capture<SymbolVsMarket, GetSymbolVsMarketQuery>(_mediator, out var sent, new SymbolVsMarket { Symbol = "FPT" });

        await MarketDataTools.GetSymbolVsMarket("  fpt ", _mediator.Object, CancellationToken.None);

        sent()!.Symbol.Should().Be("FPT");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task blank_symbol_is_refused_with_a_clear_message_and_nothing_is_sent(string bad)
    {
        var act = async () => await MarketDataTools.GetSymbolVsMarket(bad, _mediator.Object, CancellationToken.None);

        (await act.Should().ThrowAsync<ArgumentException>()).Which.Message.Should().Contain("symbol");
        _mediator.Verify(m => m.Send(It.IsAny<GetSymbolVsMarketQuery>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task get_vnindex_overview_sends_the_overview_query()
    {
        McpTestContext.Capture<VnIndexOverview, GetVnIndexOverviewQuery>(_mediator, out var sent, new VnIndexOverview { Context = MarketContext.Unavailable("stale") });

        var r = await MarketDataTools.GetVnIndexOverview(_mediator.Object, CancellationToken.None);

        sent().Should().NotBeNull();
        r.Context.UnavailableCode.Should().Be("stale");
    }

    [Fact]
    public void an_unavailable_comparison_serializes_without_numbers_not_with_zeros()
    {
        var dto = SymbolVsMarketCalculator.Compute("FPT", new List<StockPriceData>(),
            new MarketSnapshot(MarketContext.Unavailable("stale"), Array.Empty<StockPriceData>()), null);

        var json = JsonSerializer.Serialize(dto, McpJsonUtilities.DefaultOptions);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        root.GetProperty("available").GetBoolean().Should().BeFalse();
        root.GetProperty("unavailableCode").GetString().Should().Be("market-unavailable");
        root.GetProperty("correlation").TryGetProperty("value", out _).Should().BeFalse("vắng mặt nghĩa là chưa đủ dữ liệu, không phải 0");
        root.GetProperty("return20").TryGetProperty("differencePoints", out _).Should().BeFalse();
        root.TryGetProperty("situation", out _).Should().BeFalse();
    }

    [Fact]
    public void descriptions_carry_the_not_a_recommendation_line_and_never_say_buy_sell_or_wait()
    {
        var banned = new Regex(@"(?<![\p{L}])(mua|bán|chờ|đợi|nên)(?![\p{L}])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        var tools = McpToolDiscoveryTests.Tools().Where(t => t.ProtocolTool.Name is "get_vnindex_overview" or "get_symbol_vs_market").ToList();

        tools.Should().HaveCount(2);
        foreach (var t in tools)
        {
            t.ProtocolTool.Description.Should().NotBeNullOrWhiteSpace();
            banned.IsMatch(t.ProtocolTool.Description!).Should().BeFalse(t.ProtocolTool.Name);
            t.ProtocolTool.Description.Should().Contain("không phải khuyến nghị", t.ProtocolTool.Name);
        }
    }
}
