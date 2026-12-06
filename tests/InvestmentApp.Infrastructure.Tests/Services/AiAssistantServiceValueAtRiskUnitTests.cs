using FluentAssertions;
using InvestmentApp.Application.Common.Interfaces;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Domain.Entities;
using InvestmentApp.Infrastructure.Services;
using MediatR;
using Moq;

namespace InvestmentApp.Infrastructure.Tests.Services;

/// <summary>
/// VaR 95% do <c>RiskCalculationService</c> trả về là PHẦN TRĂM của giá trị danh mục
/// ((μ − 1,645σ) × 100 trên lợi suất ngày), không phải tiền. Hai context gửi mô hình AI
/// từng dán nhãn "VND" cho số này nên mô hình đọc "2 VND" thay vì "2,35% giá trị danh mục".
/// </summary>
public class AiAssistantServiceValueAtRiskUnitTests
{
    private const string Caller = "user-1";
    private const string PortfolioId = "pf-1";

    private static AiAssistantService BuildService(Mock<IRiskCalculationService> risk, Portfolio portfolio)
    {
        var portfolios = new Mock<IPortfolioRepository>();
        portfolios.Setup(r => r.GetByIdAsync(PortfolioId, It.IsAny<CancellationToken>())).ReturnsAsync(portfolio);

        return new AiAssistantService(
            new Mock<IAiSettingsRepository>().Object,
            new Mock<IAiKeyEncryptionService>().Object,
            new Mock<IAiChatServiceFactory>().Object,
            new Mock<IJournalEntryRepository>().Object,
            new Mock<ITradeRepository>().Object,
            portfolios.Object,
            new Mock<IPnLService>().Object,
            new Mock<ITradePlanRepository>().Object,
            new Mock<IFundamentalDataProvider>().Object,
            new Mock<IStockInfoProvider>().Object,
            new Mock<ITechnicalIndicatorService>().Object,
            risk.Object,
            new Mock<IRiskProfileRepository>().Object,
            new Mock<IWatchlistRepository>().Object,
            new Mock<IComprehensiveStockDataProvider>().Object,
            new Mock<IFinancialProfileRepository>().Object,
            new PositionSizingService(),
            new Mock<IMarketDataProvider>().Object,
            new Mock<ICapitalFlowRepository>().Object,
            new Mock<IMarketClosureRepository>().Object,
            Microsoft.Extensions.Options.Options.Create(
                new InvestmentApp.Application.Common.SettlementOptions()),
            new Mock<IMediator>().Object);
    }

    private static (Mock<IRiskCalculationService> risk, Portfolio portfolio) Arrange(decimal var95)
    {
        var portfolio = new Portfolio(Caller, "Danh mục thử", 100_000_000m);
        typeof(Portfolio).GetProperty(nameof(Portfolio.Id))!.SetValue(portfolio, PortfolioId);

        var risk = new Mock<IRiskCalculationService>();
        risk.Setup(r => r.GetPortfolioRiskSummaryAsync(PortfolioId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PortfolioRiskSummary
            {
                PortfolioId = PortfolioId,
                TotalValue = 100_000_000m,
                ValueAtRisk95 = var95,
                MaxDrawdown = 4.2m,
                LargestPositionPercent = 30m,
                PositionCount = 2
            });
        return (risk, portfolio);
    }

    private static Task<AiContextResult> Context(AiAssistantService svc, string useCase) =>
        svc.BuildContextAsync(
            useCase: useCase, userId: Caller, portfolioId: PortfolioId,
            tradePlanId: null, symbol: null, question: null, year: null, month: null,
            message: null, history: null);

    [Theory]
    [InlineData("portfolio-review")]
    [InlineData("risk-assessment")]
    public async Task VaR95_IsSentAsPercentOfPortfolio_NotVnd(string useCase)
    {
        var (risk, portfolio) = Arrange(2.345m);

        var result = await Context(BuildService(risk, portfolio), useCase);

        result.ErrorMessage.Should().BeNull();
        var text = result.UserMessage ?? string.Empty;
        text.Should().Contain("2.35%", "VaR là phần trăm, hai chữ số thập phân");
        text.Should().NotContain("2 VND", "số 2,345 là phần trăm, không phải 2 đồng");
        text.Should().NotMatchRegex(@"(value_at_risk_95|var_95)>[^<]*VND");
    }
}
