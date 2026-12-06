using FluentAssertions;
using InvestmentApp.Api.Mcp;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.CompanyDossiers.Queries.GetDossiersNeedingReview;
using InvestmentApp.Application.CompanyDossiers.Queries.GetSuggestedInvalidationRules;
using InvestmentApp.Application.Currency.Queries.ConvertCurrency;
using InvestmentApp.Application.Currency.Queries.GetExchangeRates;
using InvestmentApp.Application.DailyRoutines.Dtos;
using InvestmentApp.Application.DailyRoutines.Queries.GetRoutineHistory;
using InvestmentApp.Application.DailyRoutines.Queries.GetRoutineTemplates;
using InvestmentApp.Application.DailyRoutines.Queries.GetSuggestedTemplate;
using InvestmentApp.Application.MarketData.Queries.GetBatchPrices;
using InvestmentApp.Application.MarketData.Queries.GetMarketIndex;
using InvestmentApp.Application.MarketData.Queries.GetStockDetail;
using InvestmentApp.Application.MarketData.Queries.GetTopFluctuation;
using InvestmentApp.Application.MarketData.Queries.GetTradingHistorySummary;
using InvestmentApp.Application.MarketEvents.Queries.GetMarketEvents;
using InvestmentApp.Application.PersonalFinance.Dtos;
using InvestmentApp.Application.PersonalFinance.Queries.GetFinancialProfile;
using InvestmentApp.Application.PersonalFinance.Queries.GetGoldPrices;
using InvestmentApp.Application.Risk.Queries.GetStressTest;
using MediatR;
using Moq;

namespace InvestmentApp.Api.Tests.Mcp;

/// <summary>FIFO #27 lát R3a: tiện ích đọc chỉ đi qua MediatR (thị trường, hồ sơ, routine, tài chính cá nhân, tiền tệ, stress test).</summary>
public class ReferenceReadToolsTests
{
    private readonly Mock<IMediator> _mediator = new();
    private static readonly CancellationToken Ct = CancellationToken.None;

    // ---------- Market data ----------

    [Fact]
    public async Task GetBatchPrices_SendsTrimmedSymbols()
    {
        McpTestContext.Capture<List<BatchPriceDto>, GetBatchPricesQuery>(_mediator, out var sent, new List<BatchPriceDto>());
        await MarketDataTools.GetBatchPrices(new List<string> { " FPT ", "VNM", "", "FPT" }, _mediator.Object, Ct);
        sent()!.Symbols.Should().Equal("FPT", "VNM");
    }

    [Fact]
    public async Task GetBatchPrices_AcceptsExactlyFiftyDistinctSymbols()
    {
        McpTestContext.Capture<List<BatchPriceDto>, GetBatchPricesQuery>(_mediator, out var sent, new List<BatchPriceDto>());
        var symbols = Enumerable.Range(0, 50).Select(i => $"S{i}").ToList();
        await MarketDataTools.GetBatchPrices(symbols, _mediator.Object, Ct);
        sent()!.Symbols.Should().HaveCount(50);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(51)]
    public async Task GetBatchPrices_RejectsEmptyOrTooMany(int count)
    {
        var symbols = Enumerable.Range(0, count).Select(i => $"S{i}").ToList();
        var act = () => MarketDataTools.GetBatchPrices(symbols, _mediator.Object, Ct);
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task GetMarketIndex_SendsIndexSymbol()
    {
        McpTestContext.Capture<MarketIndexDto, GetMarketIndexQuery>(_mediator, out var sent, null!);
        await MarketDataTools.GetMarketIndex("VNINDEX", _mediator.Object, Ct);
        sent()!.IndexSymbol.Should().Be("VNINDEX");
    }

    [Fact]
    public async Task GetStockDetail_SendsSymbol()
    {
        McpTestContext.Capture<StockDetailDto, GetStockDetailQuery>(_mediator, out var sent, null!);
        await MarketDataTools.GetStockDetail("FPT", _mediator.Object, Ct);
        sent()!.Symbol.Should().Be("FPT");
    }

    [Fact]
    public async Task GetTradingHistorySummary_SendsSymbol()
    {
        McpTestContext.Capture<TradingHistorySummaryDto, GetTradingHistorySummaryQuery>(_mediator, out var sent, null!);
        await MarketDataTools.GetTradingHistorySummary("FPT", _mediator.Object, Ct);
        sent()!.Symbol.Should().Be("FPT");
    }

    [Theory]
    [InlineData(" fpt ", "FPT")]
    [InlineData("vnindex", "VNINDEX")]
    public async Task SymbolTools_NormalizeSymbolBeforeQuery(string raw, string expected)
    {
        McpTestContext.Capture<MarketIndexDto, GetMarketIndexQuery>(_mediator, out var index, null!);
        await MarketDataTools.GetMarketIndex(raw, _mediator.Object, Ct);
        index()!.IndexSymbol.Should().Be(expected);

        McpTestContext.Capture<StockDetailDto, GetStockDetailQuery>(_mediator, out var detail, null!);
        await MarketDataTools.GetStockDetail(raw, _mediator.Object, Ct);
        detail()!.Symbol.Should().Be(expected);

        McpTestContext.Capture<TradingHistorySummaryDto, GetTradingHistorySummaryQuery>(_mediator, out var summary, null!);
        await MarketDataTools.GetTradingHistorySummary(raw, _mediator.Object, Ct);
        summary()!.Symbol.Should().Be(expected);

        McpTestContext.Capture<List<MarketEventDto>, GetMarketEventsQuery>(_mediator, out var events, new List<MarketEventDto>());
        await MarketDataTools.GetMarketEvents(raw, _mediator.Object, Ct);
        events()!.Symbol.Should().Be(expected);
    }

    [Theory]
    [InlineData(null, "10")]
    [InlineData("02", "02")]
    [InlineData(" 02 ", "02")]
    public async Task GetTopFluctuation_DefaultsToFloor10LikeRest(string? floor, string expected)
    {
        McpTestContext.Capture<List<TopFluctuationDto>, GetTopFluctuationQuery>(_mediator, out var sent, new List<TopFluctuationDto>());
        await MarketDataTools.GetTopFluctuation(_mediator.Object, Ct, floor);
        sent()!.Floor.Should().Be(expected);
    }

    [Fact]
    public async Task GetMarketEvents_SendsSymbolAndRange_AndRejectsBlankSymbol()
    {
        McpTestContext.Capture<List<MarketEventDto>, GetMarketEventsQuery>(_mediator, out var sent, new List<MarketEventDto>());
        await MarketDataTools.GetMarketEvents("FPT", _mediator.Object, Ct, "2026-01-01", "2026-02-01");
        sent()!.Symbol.Should().Be("FPT");
        sent()!.From.Should().Be(new DateTime(2026, 1, 1));
        sent()!.To.Should().Be(new DateTime(2026, 2, 1));

        var act = () => MarketDataTools.GetMarketEvents(" ", _mediator.Object, Ct);
        await act.Should().ThrowAsync<ArgumentException>();
    }

    // ---------- Company dossier ----------

    [Fact]
    public async Task ListDossiersNeedingReview_UsesCallerUserId()
    {
        McpTestContext.Capture<List<DossierReviewItemDto>, GetDossiersNeedingReviewQuery>(_mediator, out var sent, new List<DossierReviewItemDto>());
        await CompanyDossierTools.ListDossiersNeedingReview(_mediator.Object, McpTestContext.WithUser("u-1"), Ct);
        sent()!.UserId.Should().Be("u-1");
    }

    [Fact]
    public async Task GetSuggestedInvalidationRules_UsesCallerUserIdAndSymbol()
    {
        McpTestContext.Capture<List<SuggestedInvalidationRuleDto>, GetSuggestedInvalidationRulesQuery>(_mediator, out var sent, new List<SuggestedInvalidationRuleDto>());
        await CompanyDossierTools.GetSuggestedInvalidationRules("FPT", _mediator.Object, McpTestContext.WithUser("u-2"), Ct);
        sent()!.UserId.Should().Be("u-2");
        sent()!.Symbol.Should().Be("FPT");
    }

    // ---------- Daily routine ----------

    [Theory]
    [InlineData(null, 30)]
    [InlineData(0, 1)]
    [InlineData(9999, 365)]
    [InlineData(14, 14)]
    public async Task GetRoutineHistory_ClampsDays(int? days, int expected)
    {
        McpTestContext.Capture<RoutineHistoryDto, GetRoutineHistoryQuery>(_mediator, out var sent, null!);
        await RoutineTools.GetRoutineHistory(_mediator.Object, McpTestContext.WithUser("u-3"), Ct, days);
        sent()!.UserId.Should().Be("u-3");
        sent()!.Days.Should().Be(expected);
    }

    [Fact]
    public async Task ListRoutineTemplates_UsesCallerUserId()
    {
        McpTestContext.Capture<IEnumerable<RoutineTemplateDto>, GetRoutineTemplatesQuery>(_mediator, out var sent, new List<RoutineTemplateDto>());
        await RoutineTools.ListRoutineTemplates(_mediator.Object, McpTestContext.WithUser("u-4"), Ct);
        sent()!.UserId.Should().Be("u-4");
    }

    [Fact]
    public async Task GetSuggestedRoutineTemplate_PassesLocalDate()
    {
        McpTestContext.Capture<RoutineTemplateDto?, GetSuggestedTemplateQuery>(_mediator, out var sent, null);
        await RoutineTools.GetSuggestedRoutineTemplate(_mediator.Object, McpTestContext.WithUser("u-5"), Ct, "2026-12-05");
        sent()!.UserId.Should().Be("u-5");
        sent()!.LocalDate.Should().Be("2026-12-05");
    }

    // ---------- Personal finance ----------

    [Fact]
    public async Task GetFinancialProfile_UsesCallerUserId()
    {
        McpTestContext.Capture<FinancialProfileDto?, GetFinancialProfileQuery>(_mediator, out var sent, null);
        await PersonalFinanceTools.GetFinancialProfile(_mediator.Object, McpTestContext.WithUser("u-6"), Ct);
        sent()!.UserId.Should().Be("u-6");
    }

    [Fact]
    public async Task GetGoldPrices_SendsQuery()
    {
        McpTestContext.Capture<IReadOnlyList<GoldPriceDto>, GetGoldPricesQuery>(_mediator, out var sent, new List<GoldPriceDto>());
        await PersonalFinanceTools.GetGoldPrices(_mediator.Object, Ct);
        sent().Should().NotBeNull();
    }

    // ---------- Currency ----------

    [Theory]
    [InlineData(null, "USD", "USD")]
    [InlineData("eur", "eur", "EUR")]
    [InlineData(" eur ", "eur", "EUR")]
    public async Task GetExchangeRates_DefaultsToUsd_TrimsQuery_UppercasesResult(string? baseCurrency, string expectedQuery, string expectedResult)
    {
        McpTestContext.Capture<Dictionary<string, decimal>, GetExchangeRatesQuery>(_mediator, out var sent, new Dictionary<string, decimal>());
        var result = await CurrencyTools.GetExchangeRates(_mediator.Object, Ct, baseCurrency);
        sent()!.BaseCurrency.Should().Be(expectedQuery);
        result.BaseCurrency.Should().Be(expectedResult);
    }

    [Fact]
    public async Task ConvertCurrency_SendsArgs_AndRejectsNonPositiveAmount()
    {
        McpTestContext.Capture<ConvertCurrencyResult, ConvertCurrencyQuery>(_mediator, out var sent, null!);
        await CurrencyTools.ConvertCurrency(100m, "USD", "VND", _mediator.Object, Ct);
        sent()!.Amount.Should().Be(100m);
        sent()!.FromCurrency.Should().Be("USD");
        sent()!.ToCurrency.Should().Be("VND");

        var act = () => CurrencyTools.ConvertCurrency(0m, "USD", "VND", _mediator.Object, Ct);
        await act.Should().ThrowAsync<ArgumentException>();
    }

    // ---------- Stress test ----------

    [Fact]
    public async Task GetStressTest_UsesCallerUserIdPortfolioAndPercent()
    {
        McpTestContext.Capture<StressTestResult, GetStressTestQuery>(_mediator, out var sent, null!);
        await RiskTools.GetStressTest("p1", -20m, _mediator.Object, McpTestContext.WithUser("u-7"), Ct);
        sent()!.UserId.Should().Be("u-7");
        sent()!.PortfolioId.Should().Be("p1");
        sent()!.MarketChangePercent.Should().Be(-20m);
    }
}
