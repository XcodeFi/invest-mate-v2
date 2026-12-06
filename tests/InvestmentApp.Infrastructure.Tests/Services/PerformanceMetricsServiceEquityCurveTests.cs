using FluentAssertions;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Domain.Entities;
using InvestmentApp.Infrastructure.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace InvestmentApp.Infrastructure.Tests.Services;

public class PerformanceMetricsServiceEquityCurveTests
{
    [Fact]
    public async Task EquityCurve_points_carry_cash_invested_and_unrealized_so_the_snapshot_table_loses_nothing()
    {
        var snapshotRepo = new Mock<IPortfolioSnapshotRepository>();
        var older = new PortfolioSnapshotEntity("pf-1", new DateTime(2026, 8, 13), 50_000_000m, 10_000_000m, 40_000_000m, 1_000_000m, 0m, 0m, 0m);
        var newer = new PortfolioSnapshotEntity("pf-1", new DateTime(2026, 8, 14), 49_878_795m, 9_000_000m, 40_878_795m, -121_205m, 0m, -0.2424m, -0.2424m);
        snapshotRepo.Setup(r => r.GetByPortfolioIdAsync("pf-1", It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { newer, older });
        var sut = new PerformanceMetricsService(
            Mock.Of<IPortfolioRepository>(), snapshotRepo.Object, Mock.Of<ITradeRepository>(), Mock.Of<ICapitalFlowRepository>(),
            Mock.Of<IPnLService>(), Mock.Of<IRiskCalculationService>(), Mock.Of<ICashFlowAdjustedReturnService>(),
            NullLogger<PerformanceMetricsService>.Instance);

        var curve = await sut.GetEquityCurveAsync("pf-1");

        curve.Points.Select(p => p.Date).Should().BeInAscendingOrder();
        var last = curve.Points[^1];
        last.CashBalance.Should().Be(9_000_000m);
        last.InvestedValue.Should().Be(40_878_795m);
        last.UnrealizedPnL.Should().Be(-121_205m);
        last.DailyReturn.Should().Be(-0.2424m);
        curve.Points[0].UnrealizedPnL.Should().Be(1_000_000m);
    }
}
