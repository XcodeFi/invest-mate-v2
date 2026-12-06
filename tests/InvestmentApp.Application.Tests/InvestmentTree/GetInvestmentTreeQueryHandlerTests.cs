using FluentAssertions;
using InvestmentApp.Application.Decisions.DTOs;
using InvestmentApp.Application.Decisions.Queries.GetDecisionQueue;
using InvestmentApp.Application.Discipline.Queries;
using InvestmentApp.Application.InvestmentTree;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.Journals.Queries.GetTradesPendingReview;
using InvestmentApp.Application.Lessons;
using InvestmentApp.Application.MarketData.Screener;
using InvestmentApp.Application.Portfolios.Queries;
using InvestmentApp.Domain.Entities;
using MediatR;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace InvestmentApp.Application.Tests.InvestmentTree;

public class GetInvestmentTreeQueryHandlerTests
{
    private const string UserId = "u1";
    private static readonly DateTime NowUtc = new(2026, 12, 6, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Today = new(2026, 12, 6);

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(NowUtc);
    }

    private readonly Mock<IPortfolioRepository> _portfolios = new();
    private readonly Mock<ITradeRepository> _trades = new();
    private readonly Mock<ICorporateActionRepository> _actions = new();
    private readonly Mock<IPortfolioSnapshotRepository> _snapshots = new();
    private readonly Mock<ICashFlowAdjustedReturnService> _returns = new();
    private readonly Mock<IMarketContextService> _market = new();
    private readonly Mock<IPnLService> _pnl = new();
    private readonly Mock<ITradePlanRepository> _plans = new();
    private readonly Mock<IDailyRoutineRepository> _routines = new();
    private readonly Mock<ILessonProgressRepository> _lessons = new();
    private readonly Mock<ILessonCatalog> _catalog = new();
    private readonly Mock<IMediator> _mediator = new();
    private readonly IMemoryCache _cache = new MemoryCache(new MemoryCacheOptions());

    private readonly List<Trade> _allTrades = new();
    private List<TradePlan> _planList = new();

    public GetInvestmentTreeQueryHandlerTests()
    {
        _portfolios.Setup(r => r.GetByUserIdAsync(UserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Portfolio> { Pf("p1") });
        _trades.Setup(r => r.GetStatsByPortfolioIdsAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<string, (int Count, DateTime? LastTradeAt)> { ["p1"] = (5, Today) });
        _trades.Setup(r => r.GetByPortfolioIdAsync("p1", It.IsAny<CancellationToken>())).ReturnsAsync(() => _allTrades.ToList());
        _actions.Setup(r => r.GetByPortfolioIdAsync("p1", It.IsAny<CancellationToken>())).ReturnsAsync(new List<CorporateAction>());
        _snapshots.Setup(r => r.GetLatestByPortfolioIdAsync("p1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Snap("p1", new DateTime(2026, 12, 5)));
        _returns.Setup(r => r.GetHouseholdReturnSummaryAsync(UserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HouseholdReturnSummary { UserId = UserId, FirstSnapshotDate = new DateTime(2025, 1, 10) });
        _returns.Setup(r => r.GetHouseholdReturnForWindowAsync(UserId, It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new WindowedReturn(null, null, null));
        _market.Setup(m => m.GetSnapshotAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MarketSnapshot(MarketContext.Unavailable("no-data"), Array.Empty<StockPriceData>()));
        _pnl.Setup(p => p.CalculatePortfolioPnLAsync("p1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PortfolioPnLSummary { Positions = new List<PositionPnL>() });
        _plans.Setup(r => r.GetByUserIdAsync(UserId, It.IsAny<CancellationToken>())).ReturnsAsync(() => _planList.ToList());
        _routines.Setup(r => r.GetByUserIdRangeAsync(UserId, It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<DailyRoutine>());
        _lessons.Setup(r => r.GetByUserAsync(UserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<LessonProgressRecord>());
        _catalog.Setup(c => c.Lessons).Returns(new List<Lesson>());
        _mediator.Setup(m => m.Send(It.IsAny<GetDisciplineScoreQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DisciplineScoreDto { Overall = null });
        _mediator.Setup(m => m.Send(It.IsAny<GetDecisionQueueQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DecisionQueueDto());
        _mediator.Setup(m => m.Send(It.IsAny<GetTradesPendingReviewQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<PendingReviewTradeDto>());
    }

    private GetInvestmentTreeQueryHandler Sut() => new(
        _portfolios.Object, _trades.Object, _actions.Object, _snapshots.Object, _returns.Object, _market.Object,
        _pnl.Object, _plans.Object, _routines.Object, _lessons.Object, _catalog.Object, _mediator.Object,
        _cache, new FixedTime(), NullLogger<GetInvestmentTreeQueryHandler>.Instance);

    private Task<InvestmentTreeDto> Run() => Sut().Handle(new GetInvestmentTreeQuery { UserId = UserId }, CancellationToken.None);

    private static Portfolio Pf(string id)
    {
        var p = new Portfolio(UserId, id, 100_000_000m);
        typeof(Portfolio).GetProperty("Id")!.SetValue(p, id);
        return p;
    }

    private static PortfolioSnapshotEntity Snap(string pid, DateTime date) => new(pid, date, 100_000_000m, 0, 0, 0, 0, 0, 0);

    private static TradePlan Plan(string symbol, TradePlanStatus status, DateTime? expectedReview = null, string? tradeId = null, decimal? reviewPnl = null)
    {
        var plan = new TradePlan(UserId, symbol, "Buy", 10, 9, 12, 100, portfolioId: "p1", thesis: "t");
        typeof(TradePlan).GetProperty("Status")!.SetValue(plan, status);
        if (expectedReview.HasValue) typeof(TradePlan).GetProperty("ExpectedReviewDate")!.SetValue(plan, expectedReview);
        if (tradeId != null) typeof(TradePlan).GetProperty("TradeId")!.SetValue(plan, tradeId);
        if (reviewPnl.HasValue) typeof(TradePlan).GetProperty("ReviewData")!.SetValue(plan, new CampaignReviewData { PnLAmount = reviewPnl.Value });
        return plan;
    }

    private Trade AddTrade(string symbol, TradeType type, decimal qty, decimal price, DateTime date, string portfolio = "p1")
    {
        var t = new Trade(portfolio, symbol, type, qty, price, tradeDate: date);
        _allTrades.Add(t);
        return t;
    }

    private void Window(decimal? twr12 = null, decimal? mtd = null)
    {
        _returns.Setup(r => r.GetHouseholdReturnForWindowAsync(UserId, new DateTime(2025, 11, 30), new DateTime(2026, 11, 30), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new WindowedReturn(twr12, null, null));
        _returns.Setup(r => r.GetHouseholdReturnForWindowAsync(UserId, new DateTime(2026, 11, 30), Today, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new WindowedReturn(mtd, null, null));
    }

    [Fact]
    public async Task NoTrades_Seedling_NoSizeNumbers()
    {
        _trades.Setup(r => r.GetStatsByPortfolioIdsAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<string, (int Count, DateTime? LastTradeAt)> { ["p1"] = (0, null) });

        var dto = await Run();

        dto.GrowthState.Should().Be(TreeGrowthState.Seedling);
        dto.Twr12m.Should().BeNull();
        dto.MtdReturn.Should().BeNull();
        _returns.Verify(r => r.GetHouseholdReturnForWindowAsync(It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ShortHistory_Young_Twr12mNull_ButMtdStillComputed()
    {
        _returns.Setup(r => r.GetHouseholdReturnSummaryAsync(UserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HouseholdReturnSummary { UserId = UserId, FirstSnapshotDate = new DateTime(2026, 6, 1) });
        Window(twr12: 99m, mtd: -3.5m);

        var dto = await Run();

        dto.GrowthState.Should().Be(TreeGrowthState.Young);
        dto.Twr12m.Should().BeNull();
        dto.MtdReturn.Should().Be(-3.5m);
    }

    [Fact]
    public async Task LongHistory_Growing_PassesWindowAndMtdArguments()
    {
        Window(twr12: 12.5m, mtd: -8m);

        var dto = await Run();

        dto.GrowthState.Should().Be(TreeGrowthState.Growing);
        dto.Twr12m.Should().Be(12.5m);
        dto.MtdReturn.Should().Be(-8m);
        _returns.Verify(r => r.GetHouseholdReturnForWindowAsync(UserId, new DateTime(2025, 11, 30), new DateTime(2026, 11, 30), It.IsAny<CancellationToken>()), Times.Once);
        _returns.Verify(r => r.GetHouseholdReturnForWindowAsync(UserId, new DateTime(2026, 11, 30), Today, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData(-324.7, true)]
    [InlineData(-100.01, true)]
    [InlineData(-100, false)]
    [InlineData(-99, false)]
    [InlineData(250, false)]
    public async Task MtdSuspect_WhenBelowLongOnlyFloor_ValueStillPrinted(double mtd, bool suspect)
    {
        Window(twr12: 5m, mtd: (decimal)mtd);

        var dto = await Run();

        dto.MtdReturn.Should().Be((decimal)mtd);
        dto.MtdSuspect.Should().Be(suspect);
        dto.Twr12mSuspect.Should().BeFalse();
    }

    [Theory]
    [InlineData(-150, true)]
    [InlineData(-100, false)]
    [InlineData(40, false)]
    public async Task Twr12mSuspect_WhenBelowLongOnlyFloor_ValueStillPrinted(double twr, bool suspect)
    {
        Window(twr12: (decimal)twr, mtd: 1m);

        var dto = await Run();

        dto.Twr12m.Should().Be((decimal)twr);
        dto.Twr12mSuspect.Should().Be(suspect);
        dto.MtdSuspect.Should().BeFalse();
    }

    [Fact]
    public async Task NullReturns_AreNeverSuspect()
    {
        Window(twr12: null, mtd: null);

        var dto = await Run();

        dto.MtdSuspect.Should().BeFalse();
        dto.Twr12mSuspect.Should().BeFalse();
    }

    [Fact]
    public async Task StaleSnapshot_FlagsIsStale_AndCarriesDate()
    {
        _snapshots.Setup(r => r.GetLatestByPortfolioIdAsync("p1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Snap("p1", new DateTime(2026, 11, 30)));

        var dto = await Run();

        dto.IsStale.Should().BeTrue();
        dto.LatestSnapshotDate.Should().Be(new DateTime(2026, 11, 30));
    }

    [Fact]
    public async Task SnapshotFiveDaysOld_IsNotStale()
    {
        _snapshots.Setup(r => r.GetLatestByPortfolioIdAsync("p1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Snap("p1", new DateTime(2026, 12, 1)));

        (await Run()).IsStale.Should().BeFalse();
    }

    private static DecisionItemDto Item(DecisionType type, DecisionSeverity sev, string symbol)
        => new() { Id = $"{type}:{symbol}", Type = type, Severity = sev, Symbol = symbol };

    [Fact]
    public async Task CriticalStopLoss_ListsSymbols_SuppressesWeatherText_KeepsWeather()
    {
        var ctx = new MarketContext { Available = true, State = MarketContext.StateAdverse };
        _market.Setup(m => m.GetSnapshotAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new MarketSnapshot(ctx, Array.Empty<StockPriceData>()));
        _mediator.Setup(m => m.Send(It.IsAny<GetDecisionQueueQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DecisionQueueDto { Items = new[] { Item(DecisionType.StopLossHit, DecisionSeverity.Critical, "HPG"), Item(DecisionType.StopLossHit, DecisionSeverity.Critical, "FPT"), Item(DecisionType.StopLossHit, DecisionSeverity.Critical, "HPG") } });

        var dto = await Run();

        dto.BreachedSymbols.Should().Equal("FPT", "HPG");
        dto.WeatherTextSuppressed.Should().BeTrue();
        dto.Weather.Should().Be(TreeWeather.Storm);
        dto.Suggestion.Code.Should().Be("stop-loss");
    }

    [Fact]
    public async Task WarningStopLoss_DoesNotBreach()
    {
        _mediator.Setup(m => m.Send(It.IsAny<GetDecisionQueueQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DecisionQueueDto { Items = new[] { Item(DecisionType.StopLossHit, DecisionSeverity.Warning, "HPG"), Item(DecisionType.ThesisReviewDue, DecisionSeverity.Critical, "FPT") } });

        var dto = await Run();

        dto.BreachedSymbols.Should().BeEmpty();
        dto.WeatherTextSuppressed.Should().BeFalse();
    }

    [Fact]
    public async Task MarketContextThrows_WeatherNone_VnIndexNull_RestStillReturned()
    {
        _market.Setup(m => m.GetSnapshotAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("boom"));
        Window(12.5m, -1m);

        var dto = await Run();

        dto.Weather.Should().Be(TreeWeather.None);
        dto.VnIndexMtd.Should().BeNull();
        dto.Twr12m.Should().Be(12.5m);
    }

    [Fact]
    public async Task DecisionQueueThrows_BreachedEmpty_NotFatal()
    {
        _mediator.Setup(m => m.Send(It.IsAny<GetDecisionQueueQuery>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("boom"));

        var dto = await Run();

        dto.BreachedSymbols.Should().BeEmpty();
    }

    [Fact]
    public async Task PortfolioPnlThrows_GreenFruitZero_NotFatal()
    {
        _pnl.Setup(p => p.CalculatePortfolioPnLAsync("p1", It.IsAny<CancellationToken>())).ThrowsAsync(new ArgumentException("no price"));

        (await Run()).GreenCount.Should().Be(0);
    }

    [Fact]
    public async Task Cancellation_Propagates()
    {
        _mediator.Setup(m => m.Send(It.IsAny<GetDecisionQueueQuery>(), It.IsAny<CancellationToken>())).ThrowsAsync(new OperationCanceledException());

        var act = () => Run();

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task VnIndexMtd_ComesFromBars()
    {
        var bars = new[]
        {
            new StockPriceData { Symbol = "VNINDEX", Date = new DateTime(2026, 11, 30), Close = 1000m },
            new StockPriceData { Symbol = "VNINDEX", Date = new DateTime(2026, 12, 5), Close = 900m },
        };
        _market.Setup(m => m.GetSnapshotAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new MarketSnapshot(MarketContext.Unavailable("no-data"), bars));

        (await Run()).VnIndexMtd.Should().Be(-10m);
    }

    [Fact]
    public async Task FruitPeriods_FromRealizedEventsInVnCalendar()
    {
        AddTrade("HPG", TradeType.BUY, 100, 10, new DateTime(2026, 1, 5));
        AddTrade("HPG", TradeType.SELL, 40, 12, new DateTime(2026, 12, 2));   // +80 month
        AddTrade("HPG", TradeType.SELL, 10, 8, new DateTime(2026, 3, 2));     // -20 year only

        var dto = await Run();

        dto.Periods.Month.SweetCount.Should().Be(1);
        dto.Periods.Month.SweetSum.Should().Be(80);
        dto.Periods.Month.FallenCount.Should().Be(0);
        dto.Periods.Year.FallenCount.Should().Be(1);
        dto.Periods.Year.FallenSum.Should().Be(-20);
    }

    [Fact]
    public async Task GreenFruit_CountsOpenPositionsInProfit_AndSumsUnrealized()
    {
        _pnl.Setup(p => p.CalculatePortfolioPnLAsync("p1", It.IsAny<CancellationToken>())).ReturnsAsync(new PortfolioPnLSummary
        {
            Positions = new List<PositionPnL>
            {
                new() { Symbol = "A", Quantity = 100, AverageCost = 10, CurrentPrice = 12 },   // +200
                new() { Symbol = "B", Quantity = 100, AverageCost = 10, CurrentPrice = 9 },    // -100
                new() { Symbol = "C", Quantity = 10, AverageCost = 10, CurrentPrice = 11 },    // +10
            }
        });

        var dto = await Run();

        dto.GreenCount.Should().Be(2);
        dto.UnrealizedSum.Should().Be(110);
    }

    [Fact]
    public async Task BranchesUseTradeDateNotExecutedAt()
    {
        var inWindow = AddTrade("HPG", TradeType.BUY, 100, 10, new DateTime(2026, 3, 1));
        var before = AddTrade("FPT", TradeType.BUY, 100, 10, new DateTime(2025, 6, 1));
        var afterWindow = AddTrade("VNM", TradeType.BUY, 100, 10, new DateTime(2026, 12, 2));
        var sellOnly = AddTrade("MWG", TradeType.SELL, 100, 10, new DateTime(2026, 3, 1));
        _planList = new List<TradePlan>
        {
            Plan("HPG", TradePlanStatus.Executed, tradeId: inWindow.Id),
            Plan("FPT", TradePlanStatus.Executed, tradeId: before.Id),
            Plan("VNM", TradePlanStatus.Executed, tradeId: afterWindow.Id),
            Plan("MWG", TradePlanStatus.Executed, tradeId: sellOnly.Id),
            Plan("XXX", TradePlanStatus.Draft, tradeId: inWindow.Id),
        };

        (await Run()).Branches.Should().Be(1);
    }

    [Fact]
    public async Task Branches_IgnoreTradesOutsideUserPortfolios()
    {
        _planList = new List<TradePlan> { Plan("HPG", TradePlanStatus.Executed, tradeId: "someone-elses-trade") };

        (await Run()).Branches.Should().Be(0);
    }

    [Fact]
    public async Task Branches_IgnoreAnotherUsersTradeLinkedById_EvenWhenItExistsInTheRepository()
    {
        var foreign = new Trade("p-other", "HPG", TradeType.BUY, 100, 10, tradeDate: new DateTime(2026, 3, 1));
        _trades.Setup(r => r.GetByPortfolioIdAsync("p-other", It.IsAny<CancellationToken>())).ReturnsAsync(new List<Trade> { foreign });
        _trades.Setup(r => r.GetByIdAsync(foreign.Id, It.IsAny<CancellationToken>())).ReturnsAsync(foreign);
        var plan = Plan("HPG", TradePlanStatus.Executed, tradeId: foreign.Id);
        foreign.LinkTradePlan(plan.Id);
        _planList = new List<TradePlan> { plan };

        (await Run()).Branches.Should().Be(0);
        _trades.Verify(r => r.GetByPortfolioIdAsync("p-other", It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Branches_CountPlanLinkedByTradePlanId()
    {
        var t = AddTrade("HPG", TradeType.BUY, 100, 10, new DateTime(2026, 3, 1));
        var plan = Plan("HPG", TradePlanStatus.Reviewed);
        t.LinkTradePlan(plan.Id);
        _planList = new List<TradePlan> { plan };

        (await Run()).Branches.Should().Be(1);
    }

    [Fact]
    public async Task Roots_CountsLessonsReviewsAndLossReviewsFromCurrentReviewData()
    {
        _catalog.Setup(c => c.Lessons).Returns(new List<Lesson>
        {
            new("l1", "t", "app", 1, "A", 5, Array.Empty<LessonStep>()),
            new("l2", "t", "app", 2, "B", 5, Array.Empty<LessonStep>()),
        });
        _lessons.Setup(r => r.GetByUserAsync(UserId, It.IsAny<CancellationToken>())).ReturnsAsync(new List<LessonProgressRecord>
        {
            new("l1", NowUtc, 1, 1, 1),
            new("removed-from-catalog", NowUtc, 1, 1, 1),
        });
        _planList = new List<TradePlan>
        {
            Plan("A", TradePlanStatus.Reviewed, reviewPnl: -500),
            Plan("B", TradePlanStatus.Reviewed, reviewPnl: 700),
            Plan("C", TradePlanStatus.Executed),
        };

        var dto = await Run();

        dto.Roots.Lessons.Should().Be(1);
        dto.Roots.Reviews.Should().Be(2);
        dto.Roots.LossReviews.Should().Be(1);
        dto.Suggestion.Route.Should().NotBeNull();
    }

    private static DailyRoutine Routine(DateTime date, bool done)
    {
        var r = new DailyRoutine();
        typeof(DailyRoutine).GetProperty("Date")!.SetValue(r, date);
        typeof(DailyRoutine).GetProperty("IsFullyCompleted")!.SetValue(r, done);
        return r;
    }

    [Fact]
    public async Task CareDays_CountsFullyCompletedDays_CappedAt14()
    {
        var list = Enumerable.Range(0, 20).Select(i => Routine(Today.AddDays(-i), true)).ToList();
        _routines.Setup(r => r.GetByUserIdRangeAsync(UserId, It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>())).ReturnsAsync(list);

        (await Run()).CareDays.Should().Be(14);
    }

    [Fact]
    public async Task CareDays_IgnoresIncompleteAndOlderThan14Days()
    {
        var list = new List<DailyRoutine>
        {
            Routine(Today, true), Routine(Today.AddDays(-1), false), Routine(Today.AddDays(-2), true),
            Routine(Today.AddDays(-14), true), Routine(Today.AddDays(-2), true),
        };
        _routines.Setup(r => r.GetByUserIdRangeAsync(UserId, It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>())).ReturnsAsync(list);

        var dto = await Run();

        dto.CareDays.Should().Be(2, "distinct completed days inside the last 14 days");
        dto.Suggestion.Code.Should().NotBe("routine", "today's routine is done");
    }

    [Fact]
    public async Task OverduePlan_IsSuggested_WhenNothingHigherPriority()
    {
        _planList = new List<TradePlan> { Plan("HPG", TradePlanStatus.Executed, expectedReview: new DateTime(2026, 12, 1)) };
        _routines.Setup(r => r.GetByUserIdRangeAsync(UserId, It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<DailyRoutine> { Routine(Today, true) });

        var dto = await Run();

        dto.Suggestion.Code.Should().Be("plan-review");
        dto.Suggestion.Text.Should().Be("Review kế hoạch HPG");
    }

    [Fact]
    public async Task PendingReviews_AreSuggested()
    {
        _mediator.Setup(m => m.Send(It.IsAny<GetTradesPendingReviewQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<PendingReviewTradeDto> { new(), new() });

        (await Run()).Suggestion.Text.Should().Be("Viết nhận xét cho 2 lệnh đã đóng");
    }

    [Fact]
    public async Task Discipline_PassesOverall()
    {
        _mediator.Setup(m => m.Send(It.IsAny<GetDisciplineScoreQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DisciplineScoreDto { Overall = 72 });

        (await Run()).Discipline.Should().Be(72);
    }

    [Fact]
    public async Task OnlyUserPortfolios_AreRead()
    {
        await Run();

        _trades.Verify(r => r.GetByPortfolioIdAsync(It.Is<string>(id => id != "p1"), It.IsAny<CancellationToken>()), Times.Never);
        _plans.Verify(r => r.GetByUserIdAsync(It.Is<string>(id => id != UserId), It.IsAny<CancellationToken>()), Times.Never);
        _mediator.Verify(m => m.Send(It.Is<GetDecisionQueueQuery>(q => q.UserId != UserId), It.IsAny<CancellationToken>()), Times.Never);
        _mediator.Verify(m => m.Send(It.Is<GetDisciplineScoreQuery>(q => q.UserId != UserId), It.IsAny<CancellationToken>()), Times.Never);
        _mediator.Verify(m => m.Send(It.Is<GetTradesPendingReviewQuery>(q => q.UserId != UserId), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SecondCall_UsesCache()
    {
        var sut = Sut();
        await sut.Handle(new GetInvestmentTreeQuery { UserId = UserId }, CancellationToken.None);
        await sut.Handle(new GetInvestmentTreeQuery { UserId = UserId }, CancellationToken.None);

        _portfolios.Verify(r => r.GetByUserIdAsync(UserId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DifferentUsers_DoNotShareCache()
    {
        var sut = Sut();
        _portfolios.Setup(r => r.GetByUserIdAsync("u2", It.IsAny<CancellationToken>())).ReturnsAsync(new List<Portfolio>());
        _returns.Setup(r => r.GetHouseholdReturnSummaryAsync("u2", It.IsAny<CancellationToken>())).ReturnsAsync(new HouseholdReturnSummary { UserId = "u2" });
        _plans.Setup(r => r.GetByUserIdAsync("u2", It.IsAny<CancellationToken>())).ReturnsAsync(new List<TradePlan>());

        await sut.Handle(new GetInvestmentTreeQuery { UserId = UserId }, CancellationToken.None);
        await sut.Handle(new GetInvestmentTreeQuery { UserId = "u2" }, CancellationToken.None);

        _portfolios.Verify(r => r.GetByUserIdAsync("u2", It.IsAny<CancellationToken>()), Times.Once);
    }

    // ─── F1: kết quả thiếu nguồn không được cache như kết quả đủ ───

    [Fact]
    public async Task SourceFailsOnFirstCall_ResultIsNotCached_SecondCallReturnsRealData()
    {
        _mediator.SetupSequence(m => m.Send(It.IsAny<GetDecisionQueueQuery>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("transient"))
            .ReturnsAsync(new DecisionQueueDto { Items = new[] { Item(DecisionType.StopLossHit, DecisionSeverity.Critical, "HPG") } });
        var sut = Sut();

        var first = await sut.Handle(new GetInvestmentTreeQuery { UserId = UserId }, CancellationToken.None);
        var second = await sut.Handle(new GetInvestmentTreeQuery { UserId = UserId }, CancellationToken.None);

        first.BreachedSymbols.Should().BeEmpty();
        second.BreachedSymbols.Should().Equal(new[] { "HPG" }, "the breach must not stay hidden behind a cached degraded result");
    }

    [Fact]
    public async Task PerPortfolioPnlFailure_AlsoCountsAsDegraded_NotCached()
    {
        _pnl.SetupSequence(p => p.CalculatePortfolioPnLAsync("p1", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ArgumentException("no price"))
            .ReturnsAsync(new PortfolioPnLSummary { Positions = new List<PositionPnL> { new() { Symbol = "A", Quantity = 100, AverageCost = 10, CurrentPrice = 12 } } });
        var sut = Sut();

        (await sut.Handle(new GetInvestmentTreeQuery { UserId = UserId }, CancellationToken.None)).GreenCount.Should().Be(0);
        (await sut.Handle(new GetInvestmentTreeQuery { UserId = UserId }, CancellationToken.None)).GreenCount.Should().Be(1);
    }

    [Fact]
    public async Task TwelveMonthReturnSourceFails_ResultIsNotCached_NextCallRecomputes()
    {
        Window(twr12: 12.5m, mtd: 1m);
        _returns.SetupSequence(r => r.GetHouseholdReturnForWindowAsync(UserId, new DateTime(2025, 11, 30), new DateTime(2026, 11, 30), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("transient"))
            .ReturnsAsync(new WindowedReturn(12.5m, null, null));
        var sut = Sut();

        var first = await sut.Handle(new GetInvestmentTreeQuery { UserId = UserId }, CancellationToken.None);

        first.Twr12m.Should().BeNull();
        _cache.TryGetValue($"investment-tree:{UserId}", out _).Should().BeFalse("a result missing the 12-month source must not be cached");
        var second = await sut.Handle(new GetInvestmentTreeQuery { UserId = UserId }, CancellationToken.None);
        second.Twr12m.Should().Be(12.5m);
        _cache.TryGetValue($"investment-tree:{UserId}", out _).Should().BeTrue("a complete result is cached");
    }

    [Fact]
    public async Task MonthToDateReturnSourceFails_ResultIsNotCached_NextCallRecomputes()
    {
        Window(twr12: 12.5m, mtd: 1m);
        _returns.SetupSequence(r => r.GetHouseholdReturnForWindowAsync(UserId, new DateTime(2026, 11, 30), Today, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("transient"))
            .ReturnsAsync(new WindowedReturn(-3m, null, null));
        var sut = Sut();

        var first = await sut.Handle(new GetInvestmentTreeQuery { UserId = UserId }, CancellationToken.None);

        first.MtdReturn.Should().BeNull();
        _cache.TryGetValue($"investment-tree:{UserId}", out _).Should().BeFalse("a result missing the month-to-date source must not be cached");
        var second = await sut.Handle(new GetInvestmentTreeQuery { UserId = UserId }, CancellationToken.None);
        second.MtdReturn.Should().Be(-3m);
        _cache.TryGetValue($"investment-tree:{UserId}", out _).Should().BeTrue("a complete result is cached");
    }

    // ─── Thời tiết ───

    [Theory]
    [InlineData(MarketContext.StateFavourable, TreeWeather.Sunny)]
    [InlineData(MarketContext.StateSideways, TreeWeather.Cloudy)]
    [InlineData(MarketContext.StateAdverse, TreeWeather.Storm)]
    [InlineData("unknown-state", TreeWeather.None)]
    public async Task Weather_MapsMarketState(string state, string expected)
    {
        var ctx = new MarketContext { Available = true, State = state };
        _market.Setup(m => m.GetSnapshotAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new MarketSnapshot(ctx, Array.Empty<StockPriceData>()));

        (await Run()).Weather.Should().Be(expected);
    }

    [Fact]
    public async Task Weather_NotAvailable_IsNone_EvenWithAState()
    {
        var ctx = new MarketContext { Available = false, State = MarketContext.StateFavourable };
        _market.Setup(m => m.GetSnapshotAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new MarketSnapshot(ctx, Array.Empty<StockPriceData>()));

        (await Run()).Weather.Should().Be(TreeWeather.None);
    }

    // ─── Ranh giới Growing / Young ───

    [Fact]
    public async Task FirstSnapshotExactlyOnWindowFrom_IsGrowing_OneDayLater_IsYoung()
    {
        _returns.Setup(r => r.GetHouseholdReturnSummaryAsync(UserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HouseholdReturnSummary { UserId = UserId, FirstSnapshotDate = new DateTime(2025, 11, 30) });
        (await Run()).GrowthState.Should().Be(TreeGrowthState.Growing);

        _cache.Remove($"investment-tree:{UserId}");
        _returns.Setup(r => r.GetHouseholdReturnSummaryAsync(UserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HouseholdReturnSummary { UserId = UserId, FirstSnapshotDate = new DateTime(2025, 12, 1) });
        (await Run()).GrowthState.Should().Be(TreeGrowthState.Young);
    }

    // ─── Cành: ranh giới cửa sổ (> from, <= to), hợp TradeIds, lệnh MUA đầu tiên ───

    [Fact]
    public async Task Branch_WindowBounds_ExcludesFrom_IncludesTo()
    {
        var onFrom = AddTrade("HPG", TradeType.BUY, 100, 10, new DateTime(2025, 11, 30));
        var onTo = AddTrade("FPT", TradeType.BUY, 100, 10, new DateTime(2026, 11, 30));
        _planList = new List<TradePlan>
        {
            Plan("HPG", TradePlanStatus.Executed, tradeId: onFrom.Id),
            Plan("FPT", TradePlanStatus.Executed, tradeId: onTo.Id),
        };

        (await Run()).Branches.Should().Be(1);
    }

    [Fact]
    public async Task Branch_LinkedOnlyThroughTradeIds_IsCounted()
    {
        var t = AddTrade("HPG", TradeType.BUY, 100, 10, new DateTime(2026, 3, 1));
        var plan = Plan("HPG", TradePlanStatus.Executed);
        typeof(TradePlan).GetProperty("TradeIds")!.SetValue(plan, new List<string> { t.Id });
        _planList = new List<TradePlan> { plan };

        (await Run()).Branches.Should().Be(1);
    }

    [Fact]
    public async Task Branch_UsesTheFirstBuy_NotALaterOneInsideTheWindow()
    {
        var early = AddTrade("HPG", TradeType.BUY, 100, 10, new DateTime(2025, 6, 1));   // trước cửa sổ
        var later = AddTrade("HPG", TradeType.BUY, 100, 10, new DateTime(2026, 3, 1));   // trong cửa sổ
        var plan = Plan("HPG", TradePlanStatus.Executed);
        typeof(TradePlan).GetProperty("TradeIds")!.SetValue(plan, new List<string> { early.Id, later.Id });
        _planList = new List<TradePlan> { plan };

        (await Run()).Branches.Should().Be(0);
    }

    // ─── Trái xanh ───

    [Fact]
    public async Task GreenFruit_RequiresStrictProfit_AndAnOpenQuantity()
    {
        _pnl.Setup(p => p.CalculatePortfolioPnLAsync("p1", It.IsAny<CancellationToken>())).ReturnsAsync(new PortfolioPnLSummary
        {
            Positions = new List<PositionPnL>
            {
                new() { Symbol = "FLAT", Quantity = 100, AverageCost = 10, CurrentPrice = 10 },   // lãi chưa thực hiện = 0: không xanh
                new() { Symbol = "CLOSED", Quantity = 0, AverageCost = 10, CurrentPrice = 12 },   // đã đóng: không tính
                new() { Symbol = "UP", Quantity = 100, AverageCost = 10, CurrentPrice = 11 },
            }
        });

        var dto = await Run();

        dto.GreenCount.Should().Be(1);
    }

    [Fact]
    public async Task GreenFruit_OnePortfolioPnlFails_OtherPortfolioStillCounted()
    {
        _portfolios.Setup(r => r.GetByUserIdAsync(UserId, It.IsAny<CancellationToken>())).ReturnsAsync(new List<Portfolio> { Pf("p1"), Pf("p2") });
        _trades.Setup(r => r.GetByPortfolioIdAsync("p2", It.IsAny<CancellationToken>())).ReturnsAsync(new List<Trade>());
        _actions.Setup(r => r.GetByPortfolioIdAsync("p2", It.IsAny<CancellationToken>())).ReturnsAsync(new List<CorporateAction>());
        _snapshots.Setup(r => r.GetLatestByPortfolioIdAsync("p2", It.IsAny<CancellationToken>())).ReturnsAsync((PortfolioSnapshotEntity?)null);
        _pnl.Setup(p => p.CalculatePortfolioPnLAsync("p1", It.IsAny<CancellationToken>())).ReturnsAsync(new PortfolioPnLSummary
        {
            Positions = new List<PositionPnL> { new() { Symbol = "A", Quantity = 100, AverageCost = 10, CurrentPrice = 12 } }
        });
        _pnl.Setup(p => p.CalculatePortfolioPnLAsync("p2", It.IsAny<CancellationToken>())).ThrowsAsync(new ArgumentException("no price"));

        var dto = await Run();

        dto.GreenCount.Should().Be(1);
        dto.UnrealizedSum.Should().Be(200);
    }

    // ─── Rễ ───

    [Fact]
    public async Task LossReviews_CountsOnlyNegativePnl_ZeroIsNotALoss()
    {
        _planList = new List<TradePlan>
        {
            Plan("A", TradePlanStatus.Reviewed, reviewPnl: 0),
            Plan("B", TradePlanStatus.Reviewed, reviewPnl: -1),
        };

        var dto = await Run();

        dto.Roots.Reviews.Should().Be(2);
        dto.Roots.LossReviews.Should().Be(1);
    }

    // ─── Gợi ý ───

    [Fact]
    public async Task OverdueBoundary_ReviewDateToday_IsNotOverdue_Yesterday_IsOverdue()
    {
        var done = new List<DailyRoutine> { Routine(Today, true) };
        _routines.Setup(r => r.GetByUserIdRangeAsync(UserId, It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>())).ReturnsAsync(done);
        _planList = new List<TradePlan> { Plan("HPG", TradePlanStatus.Executed, expectedReview: Today) };
        (await Run()).Suggestion.Code.Should().NotBe("plan-review");

        _cache.Remove($"investment-tree:{UserId}");
        _planList = new List<TradePlan> { Plan("HPG", TradePlanStatus.Executed, expectedReview: Today.AddDays(-1)) };
        (await Run()).Suggestion.Code.Should().Be("plan-review");
    }

    [Fact]
    public async Task NextLesson_FollowsCatalogOrder_NotListOrder_AndSkipsCompleted()
    {
        _routines.Setup(r => r.GetByUserIdRangeAsync(UserId, It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<DailyRoutine> { Routine(Today, true) });
        _catalog.Setup(c => c.Lessons).Returns(new List<Lesson>
        {
            new("l2", "t", "app", 2, "B", 5, Array.Empty<LessonStep>()),
            new("l1", "t", "app", 1, "A", 5, Array.Empty<LessonStep>()),
        });
        (await Run()).Suggestion.Route.Should().Be("/help/lessons/l1");

        _cache.Remove($"investment-tree:{UserId}");
        _lessons.Setup(r => r.GetByUserAsync(UserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<LessonProgressRecord> { new("l1", NowUtc, 1, 1, 1) });
        (await Run()).Suggestion.Route.Should().Be("/help/lessons/l2");
    }

    [Fact]
    public async Task RoutinesFail_TodayCountsAsDone_NoRoutineSuggestion_CareDaysZero()
    {
        _routines.Setup(r => r.GetByUserIdRangeAsync(UserId, It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("boom"));

        var dto = await Run();

        dto.Suggestion.Code.Should().NotBe("routine");
        dto.CareDays.Should().Be(0);
    }

    // ─── Ảnh chụp mới nhất ───

    [Fact]
    public async Task LatestSnapshot_IsTheMaxAcrossPortfolios()
    {
        _portfolios.Setup(r => r.GetByUserIdAsync(UserId, It.IsAny<CancellationToken>())).ReturnsAsync(new List<Portfolio> { Pf("p1"), Pf("p2") });
        _trades.Setup(r => r.GetByPortfolioIdAsync("p2", It.IsAny<CancellationToken>())).ReturnsAsync(new List<Trade>());
        _actions.Setup(r => r.GetByPortfolioIdAsync("p2", It.IsAny<CancellationToken>())).ReturnsAsync(new List<CorporateAction>());
        _pnl.Setup(p => p.CalculatePortfolioPnLAsync("p2", It.IsAny<CancellationToken>())).ReturnsAsync(new PortfolioPnLSummary { Positions = new List<PositionPnL>() });
        _snapshots.Setup(r => r.GetLatestByPortfolioIdAsync("p1", It.IsAny<CancellationToken>())).ReturnsAsync(Snap("p1", new DateTime(2026, 11, 1)));
        _snapshots.Setup(r => r.GetLatestByPortfolioIdAsync("p2", It.IsAny<CancellationToken>())).ReturnsAsync(Snap("p2", new DateTime(2026, 12, 5)));

        var dto = await Run();

        dto.LatestSnapshotDate.Should().Be(new DateTime(2026, 12, 5));
        dto.IsStale.Should().BeFalse();
    }
}
