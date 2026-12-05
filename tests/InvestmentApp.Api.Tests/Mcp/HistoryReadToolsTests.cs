using FluentAssertions;
using InvestmentApp.Api.Mcp;
using InvestmentApp.Application.Backtests.Queries.GetBacktest;
using InvestmentApp.Application.Backtests.Queries.GetBacktests;
using InvestmentApp.Application.Common.Interfaces;
using InvestmentApp.Application.Snapshots.Queries.CompareSnapshots;
using InvestmentApp.Application.Snapshots.Queries.GetSnapshotAtDate;
using InvestmentApp.Application.Snapshots.Queries.GetSnapshotRange;
using InvestmentApp.Application.Strategies.Queries.CompareStrategies;
using InvestmentApp.Application.Strategies.Queries.GetStrategies;
using InvestmentApp.Application.Strategies.Queries.GetStrategyPerformance;
using InvestmentApp.Domain.Entities;
using MediatR;
using ModelContextProtocol;
using Moq;

namespace InvestmentApp.Api.Tests.Mcp;

/// <summary>FIFO #27 lát R2: đọc ảnh chụp danh mục, chiến lược, back-test. Mọi tool lấy UserId từ claim, không từ tham số.</summary>
public class HistoryReadToolsTests
{
    private readonly Mock<IMediator> _mediator = new();
    private static readonly CancellationToken Ct = CancellationToken.None;

    private static SnapshotDto Snap(int day) => new() { Id = $"s{day}", PortfolioId = "p1", SnapshotDate = new DateTime(2026, 1, 1).AddDays(day) };

    // ---------- Snapshots ----------

    [Fact]
    public async Task GetSnapshotAtDate_SendsUserPortfolioAndDate()
    {
        McpTestContext.Capture<SnapshotDto?, GetSnapshotAtDateQuery>(_mediator, out var sent, Snap(1));
        var date = new DateTime(2026, 3, 5);

        await SnapshotTools.GetSnapshotAtDate("p1", date, _mediator.Object, McpTestContext.WithUser("u-1"), Ct);

        sent()!.UserId.Should().Be("u-1");
        sent()!.PortfolioId.Should().Be("p1");
        sent()!.Date.Should().Be(date);
    }

    [Fact]
    public async Task GetSnapshotRange_DefaultsToThreeMonthsLikeRest_AndCapsToLastN()
    {
        var all = Enumerable.Range(0, 200).Select(Snap).ToList();
        McpTestContext.Capture<List<SnapshotDto>, GetSnapshotRangeQuery>(_mediator, out var sent, all);

        var result = await SnapshotTools.GetSnapshotRange("p1", _mediator.Object, McpTestContext.WithUser("u-2"), Ct);

        sent()!.UserId.Should().Be("u-2");
        sent()!.PortfolioId.Should().Be("p1");
        sent()!.To.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(1));
        sent()!.From.Should().BeCloseTo(DateTime.UtcNow.AddMonths(-3), TimeSpan.FromMinutes(1));
        result.Total.Should().Be(200);
        result.Returned.Should().Be(120, "mặc định chỉ trả 120 ảnh chụp gần nhất để không tràn ngữ cảnh của agent");
        result.Snapshots.Last().Id.Should().Be("s199");
        result.Snapshots.First().Id.Should().Be("s80");
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-5, 1)]
    [InlineData(5000, 366)]
    [InlineData(10, 10)]
    public async Task GetSnapshotRange_ClampsLastN(int lastN, int expected)
    {
        var all = Enumerable.Range(0, 500).Select(Snap).ToList();
        McpTestContext.Capture<List<SnapshotDto>, GetSnapshotRangeQuery>(_mediator, out _, all);

        var result = await SnapshotTools.GetSnapshotRange("p1", _mediator.Object, McpTestContext.WithUser("u"), Ct, lastN: lastN);

        result.Returned.Should().Be(expected);
    }

    [Fact]
    public async Task GetSnapshotRange_ExplicitFromTo_AreForwarded()
    {
        McpTestContext.Capture<List<SnapshotDto>, GetSnapshotRangeQuery>(_mediator, out var sent, new List<SnapshotDto>());
        var from = new DateTime(2000, 1, 1);
        var to = new DateTime(2026, 6, 1);

        await SnapshotTools.GetSnapshotRange("p1", _mediator.Object, McpTestContext.WithUser("u"), Ct, from, to);

        sent()!.From.Should().Be(from);
        sent()!.To.Should().Be(to);
    }

    [Fact]
    public async Task CompareSnapshots_SendsBothDates()
    {
        McpTestContext.Capture<SnapshotComparisonDto, CompareSnapshotsQuery>(_mediator, out var sent, new SnapshotComparisonDto());
        var d1 = new DateTime(2026, 1, 2);
        var d2 = new DateTime(2026, 2, 3);

        await SnapshotTools.CompareSnapshots("p9", d1, d2, _mediator.Object, McpTestContext.WithUser("u-3"), Ct);

        sent()!.UserId.Should().Be("u-3");
        sent()!.PortfolioId.Should().Be("p9");
        sent()!.Date1.Should().Be(d1);
        sent()!.Date2.Should().Be(d2);
    }

    // ---------- Strategies ----------

    [Fact]
    public async Task ListStrategies_SendsCallerUserId()
    {
        McpTestContext.Capture<IEnumerable<StrategyDto>, GetStrategiesQuery>(_mediator, out var sent, new List<StrategyDto>());

        await StrategyTools.ListStrategies(_mediator.Object, McpTestContext.WithUser("u-4"), Ct);

        sent()!.UserId.Should().Be("u-4");
    }

    [Fact]
    public async Task GetStrategy_ReturnsTheMatch_AndNullWhenAbsent()
    {
        var list = new List<StrategyDto> { new() { Id = "a", Name = "A" }, new() { Id = "b", Name = "B" } };
        McpTestContext.Capture<IEnumerable<StrategyDto>, GetStrategiesQuery>(_mediator, out var sent, list);

        (await StrategyTools.GetStrategy("b", _mediator.Object, McpTestContext.WithUser("u-5"), Ct))!.Name.Should().Be("B");
        (await StrategyTools.GetStrategy("zzz", _mediator.Object, McpTestContext.WithUser("u-5"), Ct)).Should().BeNull();
        sent()!.UserId.Should().Be("u-5", "chiến lược được lọc từ danh sách của chính người gọi, không tra theo id toàn cục");
    }

    [Fact]
    public async Task GetStrategyPerformance_SendsStrategyIdAndUser()
    {
        McpTestContext.Capture<StrategyPerformanceSummary, GetStrategyPerformanceQuery>(_mediator, out var sent, new StrategyPerformanceSummary());

        await StrategyTools.GetStrategyPerformance("s1", _mediator.Object, McpTestContext.WithUser("u-6"), Ct);

        sent()!.StrategyId.Should().Be("s1");
        sent()!.UserId.Should().Be("u-6");
    }

    [Fact]
    public async Task CompareStrategies_SendsDistinctIdsAndUser()
    {
        McpTestContext.Capture<IEnumerable<StrategyComparisonItem>, CompareStrategiesQuery>(_mediator, out var sent, new List<StrategyComparisonItem>());

        await StrategyTools.CompareStrategies(new List<string> { "a", "b", "a", " b " }, _mediator.Object, McpTestContext.WithUser("u-7"), Ct);

        sent()!.UserId.Should().Be("u-7");
        sent()!.StrategyIds.Should().Equal("a", "b");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public async Task CompareStrategies_RejectsEmptyOrTooManyIds(int count)
    {
        var ids = Enumerable.Range(0, count).Select(i => $"s{i}").ToList();

        var act = () => StrategyTools.CompareStrategies(ids, _mediator.Object, McpTestContext.WithUser("u"), Ct);

        await act.Should().ThrowAsync<ArgumentException>();
        _mediator.Verify(m => m.Send(It.IsAny<IRequest<IEnumerable<StrategyComparisonItem>>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ---------- Backtests ----------

    private static Backtest Done(string user = "u-8", int curvePoints = 3, int trades = 3)
    {
        var b = new Backtest(user, "strat-1", "BT 1", new DateTime(2025, 1, 1), new DateTime(2025, 12, 31), 100_000_000m);
        var curve = Enumerable.Range(0, curvePoints).Select(i => new EquityCurvePoint { Date = new DateTime(2025, 1, 1).AddDays(i), PortfolioValue = 1m + i }).ToList();
        var sim = Enumerable.Range(0, trades).Select(i => new SimulatedTrade { Symbol = $"S{i}", PnL = i }).ToList();
        b.Complete(new BacktestResult { TotalReturn = 12.5m, TotalTrades = trades, EquityCurve = curve }, sim);
        return b;
    }

    [Fact]
    public async Task ListBacktests_ProjectsLikeRest_WithoutResultBody()
    {
        var done = Done();
        var pending = new Backtest("u-8", "strat-1", "BT 2", new DateTime(2025, 1, 1), new DateTime(2025, 6, 1), 1m);
        McpTestContext.Capture<IEnumerable<Backtest>, GetBacktestsQuery>(_mediator, out var sent, new[] { done, pending });

        var list = (await BacktestTools.ListBacktests(_mediator.Object, McpTestContext.WithUser("u-8"), Ct)).ToList();

        sent()!.UserId.Should().Be("u-8");
        list.Should().HaveCount(2);
        list[0].Status.Should().Be("Completed");
        list[0].HasResult.Should().BeTrue();
        list[1].Status.Should().Be("Pending");
        list[1].HasResult.Should().BeFalse();
    }

    [Fact]
    public async Task GetBacktest_ReturnsSummaryWithCountsButNoCurveOrTrades()
    {
        var b = Done(curvePoints: 400, trades: 50);
        McpTestContext.Capture<Backtest?, GetBacktestQuery>(_mediator, out var sent, b);

        var detail = await BacktestTools.GetBacktest(b.Id, _mediator.Object, McpTestContext.WithUser("u-8"), Ct);

        sent()!.BacktestId.Should().Be(b.Id);
        sent()!.UserId.Should().Be("u-8");
        detail!.Status.Should().Be("Completed");
        detail.Result!.TotalReturn.Should().Be(12.5m);
        detail.EquityCurvePoints.Should().Be(400);
        detail.SimulatedTrades.Should().Be(50);
    }

    [Fact]
    public async Task GetBacktest_NotFoundOrForeign_ReturnsNull()
    {
        McpTestContext.Capture<Backtest?, GetBacktestQuery>(_mediator, out _, null);

        (await BacktestTools.GetBacktest("nope", _mediator.Object, McpTestContext.WithUser("u-9"), Ct)).Should().BeNull();
    }

    [Fact]
    public async Task GetBacktestEquityCurve_TakesTheLastNPoints_AndReportsTotals()
    {
        var b = Done(curvePoints: 500);
        McpTestContext.Capture<Backtest?, GetBacktestQuery>(_mediator, out var sent, b);

        var r = await BacktestTools.GetBacktestEquityCurve(b.Id, _mediator.Object, McpTestContext.WithUser("u-8"), Ct, lastN: 100);

        sent()!.UserId.Should().Be("u-8");
        r!.Total.Should().Be(500);
        r.Returned.Should().Be(100);
        r.EquityCurve.Last().PortfolioValue.Should().Be(500m);
    }

    [Fact]
    public async Task GetBacktestEquityCurve_NoResultYet_ReturnsStatusAndEmptyCurve()
    {
        var pending = new Backtest("u-8", "strat-1", "BT", new DateTime(2025, 1, 1), new DateTime(2025, 6, 1), 1m);
        McpTestContext.Capture<Backtest?, GetBacktestQuery>(_mediator, out _, pending);

        var r = await BacktestTools.GetBacktestEquityCurve(pending.Id, _mediator.Object, McpTestContext.WithUser("u-8"), Ct);

        r!.Status.Should().Be("Pending");
        r.EquityCurve.Should().BeEmpty();
    }

    [Theory]
    [InlineData(null, 200)]
    [InlineData(0, 1)]
    [InlineData(99999, 1000)]
    public async Task GetBacktestTrades_DefaultsAndClampsTheLimit(int? limit, int expected)
    {
        var b = Done(trades: 1500);
        McpTestContext.Capture<Backtest?, GetBacktestQuery>(_mediator, out _, b);

        var r = await BacktestTools.GetBacktestTrades(b.Id, _mediator.Object, McpTestContext.WithUser("u-8"), Ct, limit);

        r!.Total.Should().Be(1500);
        r.Returned.Should().Be(expected);
    }

    [Fact]
    public async Task GetBacktestTrades_NotFoundOrForeign_ReturnsNull()
    {
        McpTestContext.Capture<Backtest?, GetBacktestQuery>(_mediator, out _, null);

        (await BacktestTools.GetBacktestTrades("nope", _mediator.Object, McpTestContext.WithUser("u-9"), Ct)).Should().BeNull();
    }

    // ---------- r1 test gaps (PR #256 review) ----------

    [Fact]
    public async Task GetBacktestTrades_SendsCallerUserId_AndForeignOwnerGetsNull()
    {
        var b = Done(user: "owner");
        // Giả lập handler thật: chỉ trả back-test khi UserId trong query là chủ sở hữu.
        GetBacktestQuery? seen = null;
        _mediator.Setup(m => m.Send(It.IsAny<GetBacktestQuery>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Backtest?>, CancellationToken>((q, _) => seen = (GetBacktestQuery)q)
            .ReturnsAsync((IRequest<Backtest?> q, CancellationToken _) => ((GetBacktestQuery)q).UserId == "owner" ? b : null);

        var own = await BacktestTools.GetBacktestTrades(b.Id, _mediator.Object, McpTestContext.WithUser("owner"), Ct);
        seen!.UserId.Should().Be("owner");
        seen.BacktestId.Should().Be(b.Id);
        own.Should().NotBeNull();

        var foreign = await BacktestTools.GetBacktestTrades(b.Id, _mediator.Object, McpTestContext.WithUser("intruder"), Ct);
        seen!.UserId.Should().Be("intruder");
        foreign.Should().BeNull("back-test của người khác không lộ ra, cùng kết quả với id không tồn tại");
    }

    [Fact]
    public async Task GetBacktestTrades_ReturnsTheFirstLimitTrades_NotTheLast()
    {
        var b = Done(trades: 50);
        McpTestContext.Capture<Backtest?, GetBacktestQuery>(_mediator, out _, b);

        var r = await BacktestTools.GetBacktestTrades(b.Id, _mediator.Object, McpTestContext.WithUser("u-8"), Ct, limit: 5);

        r!.Trades.Select(t => t.Symbol).Should().Equal("S0", "S1", "S2", "S3", "S4");
    }

    [Theory]
    [InlineData(null, 250)]
    [InlineData(5000, 2000)]
    [InlineData(0, 1)]
    [InlineData(-3, 1)]
    public async Task GetBacktestEquityCurve_DefaultsAndClampsLastN(int? lastN, int expected)
    {
        var b = Done(curvePoints: 3000);
        McpTestContext.Capture<Backtest?, GetBacktestQuery>(_mediator, out _, b);

        var r = await BacktestTools.GetBacktestEquityCurve(b.Id, _mediator.Object, McpTestContext.WithUser("u-8"), Ct, lastN);

        r!.Total.Should().Be(3000);
        r.Returned.Should().Be(expected);
    }

    [Fact]
    public async Task CompareStrategies_AcceptsExactlyTenIds()
    {
        McpTestContext.Capture<IEnumerable<StrategyComparisonItem>, CompareStrategiesQuery>(_mediator, out var sent, new List<StrategyComparisonItem>());
        var ids = Enumerable.Range(0, 10).Select(i => $"s{i}").ToList();

        await StrategyTools.CompareStrategies(ids, _mediator.Object, McpTestContext.WithUser("u"), Ct);

        sent()!.StrategyIds.Should().HaveCount(10);
    }

    [Fact]
    public async Task CompareStrategies_DropsBlankIds_AndRejectsNullList()
    {
        McpTestContext.Capture<IEnumerable<StrategyComparisonItem>, CompareStrategiesQuery>(_mediator, out var sent, new List<StrategyComparisonItem>());

        await StrategyTools.CompareStrategies(new List<string> { "a", " ", "" }, _mediator.Object, McpTestContext.WithUser("u"), Ct);
        sent()!.StrategyIds.Should().Equal("a");

        var act = () => StrategyTools.CompareStrategies(null!, _mediator.Object, McpTestContext.WithUser("u"), Ct);
        await act.Should().ThrowAsync<ArgumentException>();
    }
}
