using FluentAssertions;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Domain.Entities;
using InvestmentApp.Infrastructure.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace InvestmentApp.Infrastructure.Tests.Services;

public class CashFlowAdjustedReturnServiceWindowTests
{
    private const string UserId = "user-1";
    private static readonly DateTime From = new(2025, 11, 30);
    private static readonly DateTime To = new(2026, 11, 30);

    private readonly Mock<ICapitalFlowRepository> _flowRepo = new();
    private readonly Mock<IPortfolioRepository> _portfolioRepo = new();
    private readonly Mock<IPortfolioSnapshotRepository> _snapshotRepo = new();
    private readonly CashFlowAdjustedReturnService _sut;
    private readonly List<Portfolio> _portfolios = new();

    public CashFlowAdjustedReturnServiceWindowTests()
    {
        _sut = new CashFlowAdjustedReturnService(
            _flowRepo.Object, _portfolioRepo.Object, _snapshotRepo.Object,
            new Mock<IPnLService>().Object, new Mock<ITradeRepository>().Object,
            NullLogger<CashFlowAdjustedReturnService>.Instance);
        _portfolioRepo.Setup(r => r.GetByUserIdAsync(UserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => _portfolios.ToList());
    }

    private void AddPortfolio(string id, DateTime createdAt, params (DateTime date, decimal value)[] snaps)
    {
        var p = new Portfolio(UserId, $"PF-{id}", 100_000_000m);
        typeof(Portfolio).GetProperty("Id")!.SetValue(p, id);
        typeof(Portfolio).GetProperty("CreatedAt")!.SetValue(p, createdAt);
        _portfolios.Add(p);
        var list = snaps.Select(s => new PortfolioSnapshotEntity(id, s.date, s.value, 0, 0, 0, 0, 0, 0)).ToList();
        _snapshotRepo.Setup(r => r.GetByPortfolioIdAsync(id, It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(list);
        _flowRepo.Setup(r => r.GetByPortfolioIdAsync(id, It.IsAny<CancellationToken>())).ReturnsAsync(new List<CapitalFlow>());
    }

    private void SetFlows(string id, params CapitalFlow[] flows)
        => _flowRepo.Setup(r => r.GetByPortfolioIdAsync(id, It.IsAny<CancellationToken>())).ReturnsAsync(flows.ToList());

    private static CapitalFlow Deposit(string id, decimal amount, DateTime date)
        => new(id, UserId, CapitalFlowType.Deposit, amount, flowDate: date);

    [Fact]
    public async Task GrowthWithoutFlows_ReturnsPercent()
    {
        AddPortfolio("a", new DateTime(2025, 1, 1),
            (From, 100_000_000m), (new DateTime(2026, 5, 31), 104_000_000m), (To, 108_000_000m));

        var r = await _sut.GetHouseholdReturnForWindowAsync(UserId, From, To);

        r.ReturnPercent.Should().Be(8m);
        r.FirstPoint.Should().Be(From);
        r.LastPoint.Should().Be(To);
    }

    [Fact]
    public async Task FlatValueWithDepositInsideWindow_ReturnsZero()
    {
        AddPortfolio("a", new DateTime(2025, 1, 1),
            (From, 100_000_000m), (new DateTime(2026, 5, 31), 150_000_000m), (To, 150_000_000m));
        SetFlows("a", Deposit("a", 50_000_000m, new DateTime(2026, 5, 20)));

        var r = await _sut.GetHouseholdReturnForWindowAsync(UserId, From, To);

        r.ReturnPercent.Should().Be(0m);
    }

    [Fact]
    public async Task PortfolioWithoutBaseline_EntersAsSyntheticInflow()
    {
        AddPortfolio("a", new DateTime(2025, 1, 1), (From, 100_000_000m), (new DateTime(2026, 5, 31), 100_000_000m), (To, 100_000_000m));
        AddPortfolio("b", new DateTime(2026, 5, 1), (new DateTime(2026, 5, 31), 50_000_000m), (To, 50_000_000m));

        var r = await _sut.GetHouseholdReturnForWindowAsync(UserId, From, To);

        r.ReturnPercent.Should().Be(0m, "the 50M that appears with P2 is a flow, not a return");
    }

    [Fact]
    public async Task CarryForward_PortfolioMissingADay_DoesNotDropAggregate()
    {
        AddPortfolio("a", new DateTime(2025, 1, 1), (From, 100_000_000m), (new DateTime(2026, 6, 30), 100_000_000m), (To, 100_000_000m));
        AddPortfolio("b", new DateTime(2025, 1, 1), (From, 50_000_000m), (To, 50_000_000m));

        var r = await _sut.GetHouseholdReturnForWindowAsync(UserId, From, To);

        r.ReturnPercent.Should().Be(0m);
    }

    [Fact]
    public async Task NoSnapshotBeforeFrom_StartsAtFirstWindowSnapshot()
    {
        AddPortfolio("a", new DateTime(2026, 1, 1),
            (new DateTime(2026, 1, 31), 100_000_000m), (To, 110_000_000m));

        var r = await _sut.GetHouseholdReturnForWindowAsync(UserId, From, To);

        r.ReturnPercent.Should().Be(10m);
        r.FirstPoint.Should().Be(new DateTime(2026, 1, 31));
    }

    [Fact]
    public async Task FewerThanTwoPoints_ReturnsNull()
    {
        AddPortfolio("a", new DateTime(2026, 1, 1), (new DateTime(2026, 11, 20), 100_000_000m));

        var r = await _sut.GetHouseholdReturnForWindowAsync(UserId, From, To);

        r.ReturnPercent.Should().BeNull();
    }

    [Fact]
    public async Task NoPortfolios_ReturnsNull()
    {
        var r = await _sut.GetHouseholdReturnForWindowAsync(UserId, From, To);

        r.ReturnPercent.Should().BeNull();
        r.FirstPoint.Should().BeNull();
    }

    [Fact]
    public async Task SnapshotsAfterTo_AreIgnored()
    {
        AddPortfolio("a", new DateTime(2025, 1, 1),
            (From, 100_000_000m), (To, 110_000_000m), (new DateTime(2026, 12, 5), 50_000_000m));

        var r = await _sut.GetHouseholdReturnForWindowAsync(UserId, From, To);

        r.ReturnPercent.Should().Be(10m);
    }

    [Fact]
    public async Task FullRangeWindow_MatchesHouseholdSummaryTwr()
    {
        var d0 = new DateTime(2026, 1, 1);
        AddPortfolio("a", new DateTime(2025, 1, 1), (d0, 100_000_000m), (new DateTime(2026, 2, 1), 103_000_000m), (new DateTime(2026, 3, 1), 99_000_000m));
        AddPortfolio("b", new DateTime(2025, 1, 1), (d0, 40_000_000m), (new DateTime(2026, 3, 1), 44_000_000m));

        var summary = await _sut.GetHouseholdReturnSummaryAsync(UserId);
        var window = await _sut.GetHouseholdReturnForWindowAsync(UserId, d0.AddDays(-1), new DateTime(2026, 3, 1));

        window.ReturnPercent.Should().Be(summary.TimeWeightedReturn);
    }
}
