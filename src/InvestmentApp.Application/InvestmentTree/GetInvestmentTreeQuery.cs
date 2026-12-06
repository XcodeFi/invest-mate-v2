using System.Text.Json.Serialization;
using InvestmentApp.Application.Common;
using InvestmentApp.Application.Decisions.DTOs;
using InvestmentApp.Application.Decisions.Queries.GetDecisionQueue;
using InvestmentApp.Application.Discipline.Queries;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.Journals.Queries.GetTradesPendingReview;
using InvestmentApp.Application.Lessons;
using InvestmentApp.Application.MarketData.Screener;
using InvestmentApp.Domain.Entities;
using MediatR;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace InvestmentApp.Application.InvestmentTree;

/// <summary>
/// Cây đầu tư của người dùng (mọi danh mục gộp lại): một DTO chứa mọi con số cây vẽ và in ra.
/// Chỉ đọc; không có id nào do người gọi truyền vào. Xem docs/superpowers/specs/2026-12-06-investment-tree-design.md.
/// </summary>
public class GetInvestmentTreeQuery : IRequest<InvestmentTreeDto>
{
    [JsonIgnore]
    public string UserId { get; set; } = null!;
}

public class GetInvestmentTreeQueryHandler : IRequestHandler<GetInvestmentTreeQuery, InvestmentTreeDto>
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(5);
    private const int StaleAfterDays = 5;
    private const int CareWindowDays = 14;

    private readonly IPortfolioRepository _portfolios;
    private readonly ITradeRepository _trades;
    private readonly ICorporateActionRepository _actions;
    private readonly IPortfolioSnapshotRepository _snapshots;
    private readonly ICashFlowAdjustedReturnService _returns;
    private readonly IMarketContextService _market;
    private readonly IPnLService _pnl;
    private readonly ITradePlanRepository _plans;
    private readonly IDailyRoutineRepository _routines;
    private readonly ILessonProgressRepository _lessonProgress;
    private readonly ILessonCatalog _catalog;
    private readonly IMediator _mediator;
    private readonly IMemoryCache _cache;
    private readonly TimeProvider _time;
    private readonly ILogger<GetInvestmentTreeQueryHandler> _logger;

    public GetInvestmentTreeQueryHandler(
        IPortfolioRepository portfolios, ITradeRepository trades, ICorporateActionRepository actions,
        IPortfolioSnapshotRepository snapshots, ICashFlowAdjustedReturnService returns, IMarketContextService market,
        IPnLService pnl, ITradePlanRepository plans, IDailyRoutineRepository routines,
        ILessonProgressRepository lessonProgress, ILessonCatalog catalog, IMediator mediator,
        IMemoryCache cache, TimeProvider time, ILogger<GetInvestmentTreeQueryHandler> logger)
    {
        _portfolios = portfolios; _trades = trades; _actions = actions; _snapshots = snapshots; _returns = returns;
        _market = market; _pnl = pnl; _plans = plans; _routines = routines; _lessonProgress = lessonProgress;
        _catalog = catalog; _mediator = mediator; _cache = cache; _time = time; _logger = logger;
    }

    public async Task<InvestmentTreeDto> Handle(GetInvestmentTreeQuery request, CancellationToken ct)
    {
        var cacheKey = $"investment-tree:{request.UserId}";
        if (_cache.TryGetValue(cacheKey, out InvestmentTreeDto? cached) && cached != null) return cached;

        var nowUtc = _time.GetUtcNow().UtcDateTime;
        var today = VietnamDate.Today(nowUtc);
        var (windowFrom, windowTo) = TreeCalendar.Window12(today);
        var userId = request.UserId;
        var failures = new FailureCounter();

        // Gốc của mọi thứ: không có danh mục thì không có gì để vẽ, để lỗi nổi lên.
        var portfolios = (await _portfolios.GetByUserIdAsync(userId, ct)).ToList();
        var portfolioIds = portfolios.Select(p => p.Id).ToList();

        var statsT = Safe(async () => await _trades.GetStatsByPortfolioIdsAsync(portfolioIds, ct), "trade stats", failures);
        var summaryT = Safe(() => _returns.GetHouseholdReturnSummaryAsync(userId, ct), "household summary", failures);
        var latestT = Safe(async () => (await Task.WhenAll(portfolioIds.Select(id => _snapshots.GetLatestByPortfolioIdAsync(id, ct)))).ToList(), "latest snapshots", failures);
        var marketT = Safe(() => _market.GetSnapshotAsync(ct), "market context", failures);
        var disciplineT = Safe(() => _mediator.Send(new GetDisciplineScoreQuery { UserId = userId }, ct), "discipline", failures);
        var decisionsT = Safe(() => _mediator.Send(new GetDecisionQueueQuery { UserId = userId }, ct), "decision queue", failures);
        var pendingT = Safe(() => _mediator.Send(new GetTradesPendingReviewQuery { UserId = userId }, ct), "pending reviews", failures);
        var routinesT = Safe(async () => (await _routines.GetByUserIdRangeAsync(userId, today.AddDays(-(CareWindowDays - 1)), today, ct)).ToList(), "routines", failures);
        var lessonsT = Safe(async () => (await _lessonProgress.GetByUserAsync(userId, ct)).ToList(), "lesson progress", failures);
        var plansT = Safe(async () => (await _plans.GetByUserIdAsync(userId, ct)).ToList(), "trade plans", failures);
        var holdingsT = Safe(() => LoadHoldingsAsync(portfolioIds, nowUtc, failures, ct), "positions", failures);
        await Task.WhenAll(statsT, summaryT, latestT, marketT, disciplineT, decisionsT, pendingT, routinesT, lessonsT, plansT, holdingsT);

        var stats = statsT.Result;
        var summary = summaryT.Result;
        var market = marketT.Result;
        var routines = routinesT.Result;
        var plans = plansT.Result;
        var holdings = holdingsT.Result;

        var dto = new InvestmentTreeDto { GeneratedAt = nowUtc };

        // Trạng thái lớn lên
        var hasTrades = stats != null ? stats.Values.Sum(v => v.Count) > 0 : summary?.FirstSnapshotDate != null;
        dto.FirstSnapshotDate = summary?.FirstSnapshotDate;
        if (!hasTrades) dto.GrowthState = TreeGrowthState.Seedling;
        else if (summary?.FirstSnapshotDate == null || summary.FirstSnapshotDate.Value.Date > windowFrom) dto.GrowthState = TreeGrowthState.Young;
        else dto.GrowthState = TreeGrowthState.Growing;

        if (dto.GrowthState == TreeGrowthState.Growing)
        {
            var w = await Safe(() => _returns.GetHouseholdReturnForWindowAsync(userId, windowFrom, windowTo, ct), "12m return", failures);
            dto.Twr12m = w?.ReturnPercent;
            dto.Twr12mSuspect = IsBelowLongOnlyFloor(dto.Twr12m);
        }
        if (hasTrades)
        {
            var mtdFrom = TreeCalendar.StartOfMonth(today).AddDays(-1);
            var m = await Safe(() => _returns.GetHouseholdReturnForWindowAsync(userId, mtdFrom, today, ct), "month-to-date return", failures);
            dto.MtdReturn = m?.ReturnPercent;
            dto.MtdSuspect = IsBelowLongOnlyFloor(dto.MtdReturn);
        }

        // Dữ liệu cũ: đóng băng, không ngoại suy
        var latest = latestT.Result?.Where(s => s != null).Select(s => s!.SnapshotDate).DefaultIfEmpty().Max();
        if (latest.HasValue && latest.Value != default)
        {
            dto.LatestSnapshotDate = latest;
            dto.IsStale = (today - VietnamDate.DayOf(latest.Value)).Days > StaleAfterDays;
        }

        // Thời tiết + VN-Index
        dto.Weather = market?.Context is { Available: true } ctx ? ctx.State switch
        {
            MarketContext.StateFavourable => TreeWeather.Sunny,
            MarketContext.StateSideways => TreeWeather.Cloudy,
            MarketContext.StateAdverse => TreeWeather.Storm,
            _ => TreeWeather.None,
        } : TreeWeather.None;
        dto.VnIndexMtd = market == null ? null : VnIndexMonth.Change(market.Bars, today);

        // Kỷ luật, chăm sóc, cắt lỗ bị bỏ qua
        dto.Discipline = disciplineT.Result?.Overall;
        dto.BreachedSymbols = decisionsT.Result?.Items
            .Where(i => i.Type == DecisionType.StopLossHit && i.Severity == DecisionSeverity.Critical)
            .Select(i => i.Symbol).Distinct().OrderBy(s => s, StringComparer.Ordinal).ToList()
            ?? new List<string>();
        dto.WeatherTextSuppressed = dto.BreachedSymbols.Count > 0;

        var careFrom = today.AddDays(-(CareWindowDays - 1));
        var doneDays = routines?.Where(r => r.IsFullyCompleted && r.Date.Date >= careFrom && r.Date.Date <= today)
            .Select(r => r.Date.Date).Distinct().Count() ?? 0;
        dto.CareDays = Math.Min(doneDays, CareWindowDays);
        var todayDone = routines == null || routines.Any(r => r.IsFullyCompleted && r.Date.Date == today);

        // Trái
        if (holdings != null)
        {
            var fruit = TreeFruit.Summarize(holdings.Events, today);
            dto.Periods = new TreePeriods { Month = fruit.Month, Quarter = fruit.Quarter, Year = fruit.Year };
            dto.GreenCount = holdings.GreenCount;
            dto.UnrealizedSum = holdings.UnrealizedSum;
        }

        // Cành + rễ
        var planList = plans ?? new List<TradePlan>();
        dto.Branches = holdings == null ? 0 : planList.Count(p => IsInWindow(p, holdings.Trades, windowFrom, windowTo));
        var catalogIds = _catalog.Lessons.Select(l => l.Id).ToHashSet();
        var reviewed = planList.Where(p => p.Status == TradePlanStatus.Reviewed).ToList();
        dto.Roots = new TreeRoots
        {
            Lessons = lessonsT.Result?.Count(r => catalogIds.Contains(r.LessonId)) ?? 0,
            Reviews = reviewed.Count,
            LossReviews = reviewed.Count(p => p.ReviewData is { PnLAmount: < 0 }),
        };

        // Gợi ý
        var completedLessons = lessonsT.Result?.Select(r => r.LessonId).ToHashSet() ?? new HashSet<string>();
        var nextLesson = _catalog.Lessons.OrderBy(l => l.Order).FirstOrDefault(l => !completedLessons.Contains(l.Id))?.Id;
        var overdue = planList
            .Where(p => p.Status == TradePlanStatus.Executed && p.ExpectedReviewDate.HasValue && VietnamDate.DayOf(p.ExpectedReviewDate.Value) < today)
            .OrderBy(p => p.ExpectedReviewDate).FirstOrDefault();
        dto.Suggestion = TreeSuggestionPicker.Pick(new TreeSuggestionInputs(
            dto.BreachedSymbols,
            pendingT.Result?.Count ?? 0,
            overdue == null ? null : new OverduePlanRef(overdue.Id, overdue.Symbol),
            todayDone,
            nextLesson));

        // Thiếu nguồn thì KHÔNG cache như kết quả đủ: lỗi thoáng qua ở hàng đợi quyết định sẽ giấu cảnh báo thủng SL suốt 5 phút
        // (trên Trang chủ và MCP): lần gọi sau phải hỏi lại các nguồn.
        if (failures.Count == 0) _cache.Set(cacheKey, dto, CacheTtl);
        return dto;
    }

    /// <summary>Lệnh của người dùng: dựng sự kiện bán đã chốt và đếm trái xanh theo đúng đường tính của PositionBuilder/PnLService.</summary>
    private sealed record Holdings(List<Trade> Trades, List<RealizedEvent> Events, int GreenCount, decimal UnrealizedSum);

    private async Task<Holdings> LoadHoldingsAsync(IReadOnlyList<string> portfolioIds, DateTime nowUtc, FailureCounter failures, CancellationToken ct)
    {
        var trades = new List<Trade>();
        var events = new List<RealizedEvent>();
        foreach (var id in portfolioIds)
        {
            var portfolioTrades = (await _trades.GetByPortfolioIdAsync(id, ct)).ToList();
            var actions = await _actions.GetByPortfolioIdAsync(id, ct);
            trades.AddRange(portfolioTrades);
            events.AddRange(PositionBuilder.BuildWithEvents(portfolioTrades, actions, nowUtc).Events);
        }

        var green = 0;
        decimal unrealized = 0;
        foreach (var id in portfolioIds)
        {
            // Một danh mục thiếu giá không làm hỏng cả cây: bỏ phần của nó.
            var pnl = await Safe(() => _pnl.CalculatePortfolioPnLAsync(id, ct), $"pnl {id}", failures);
            if (pnl == null) continue;
            foreach (var p in pnl.Positions.Where(p => p.Quantity > 0))
            {
                unrealized += p.UnrealizedPnL;
                if (p.UnrealizedPnL > 0) green++;
            }
        }
        return new Holdings(trades, events, green, unrealized);
    }

    /// <summary>Người chỉ mua không thể lỗ quá 100%: thấp hơn thế là dữ liệu nạp/rút/snapshot lệch. Chỉ gắn cờ, không ẩn, không sửa số.</summary>
    private static bool IsBelowLongOnlyFloor(decimal? percent) => percent < -100m;

    /// <summary>Kế hoạch tính là một cành khi đã Executed/Reviewed và lệnh MUA đầu tiên gắn với nó rơi vào cửa sổ 12 tháng (theo ngày lệnh, không theo ExecutedAt).</summary>
    private static bool IsInWindow(TradePlan plan, List<Trade> ownedTrades, DateTime from, DateTime to)
    {
        if (plan.Status is not (TradePlanStatus.Executed or TradePlanStatus.Reviewed)) return false;
        var linkedIds = new HashSet<string>();
        if (plan.TradeId != null) linkedIds.Add(plan.TradeId);
        if (plan.TradeIds != null) linkedIds.UnionWith(plan.TradeIds);
        var firstBuy = ownedTrades
            .Where(t => t.TradeType == TradeType.BUY && (linkedIds.Contains(t.Id) || t.TradePlanId == plan.Id))
            .Select(t => VietnamDate.DayOf(t.TradeDate))
            .OrderBy(d => d).Cast<DateTime?>().FirstOrDefault();
        return firstBuy.HasValue && firstBuy.Value > from && firstBuy.Value <= to;
    }

    /// <summary>Một nguồn lỗi thì kênh đó trống, phần còn lại vẫn trả (và kết quả không được cache như kết quả đủ). Hủy yêu cầu thì vẫn lan ra.</summary>
    private async Task<T?> Safe<T>(Func<Task<T>> source, string name, FailureCounter failures) where T : class
    {
        try { return await source(); }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            failures.Increment();
            _logger.LogWarning(ex, "Investment tree: source '{Source}' failed, channel left empty", name);
            return null;
        }
    }

    /// <summary>Đếm nguồn lỗi của MỘT lần dựng cây (an toàn khi các nguồn chạy song song).</summary>
    private sealed class FailureCounter
    {
        private int _count;
        public int Count => Volatile.Read(ref _count);
        public void Increment() => Interlocked.Increment(ref _count);
    }
}
