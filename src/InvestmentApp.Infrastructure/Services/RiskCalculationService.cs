using InvestmentApp.Application.Common;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.Risk.Queries.GetPortfolioOptimization;
using InvestmentApp.Application.Risk.Queries.GetTrailingStopAlerts;
using InvestmentApp.Domain.Entities;
using InvestmentApp.Domain.ValueObjects;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace InvestmentApp.Infrastructure.Services;

/// <summary>
/// Service for calculating position-level and portfolio-level risk metrics.
/// </summary>
public class RiskCalculationService : IRiskCalculationService
{
    private readonly IPortfolioRepository _portfolioRepository;
    private readonly ITradeRepository _tradeRepository;
    private readonly IStockPriceService _stockPriceService;
    private readonly IStopLossTargetRepository _stopLossTargetRepository;
    private readonly IPortfolioSnapshotRepository _snapshotRepository;
    private readonly IStockPriceRepository _stockPriceRepository;
    private readonly IPnLService _pnlService;
    private readonly ICapitalFlowRepository _capitalFlowRepository;
    private readonly IRiskProfileRepository _riskProfileRepository;
    private readonly IFundamentalDataProvider _fundamentalDataProvider;
    private readonly IComprehensiveStockDataProvider _comprehensiveProvider;
    private readonly IMarketDataProvider _marketDataProvider;
    private readonly ICorporateActionRepository _corporateActionRepository;
    private readonly ITradePlanRepository _tradePlanRepository;
    /// <summary>Nguồn ngưỡng SL — xem <c>PositionRiskItem.StopLossSource</c> và ADR-0017.</summary>
    private const string StopLossSourceTarget = "Target";
    private const string StopLossSourcePlan = "Plan";

    /// <summary>Nhãn ngành đổi theo năm, không theo phiên — TTL dài là an toàn và cắt hẳn N+1 qua các nhịp debounce.</summary>
    private const string IndustryCacheKeyPrefix = "risk:industry:";
    private static readonly TimeSpan IndustryCacheTtl = TimeSpan.FromHours(6);

    private readonly IMemoryCache _cache;
    private readonly ILogger<RiskCalculationService> _logger;

    public RiskCalculationService(
        IPortfolioRepository portfolioRepository,
        ITradeRepository tradeRepository,
        IStockPriceService stockPriceService,
        IStopLossTargetRepository stopLossTargetRepository,
        IPortfolioSnapshotRepository snapshotRepository,
        IStockPriceRepository stockPriceRepository,
        IPnLService pnlService,
        ICapitalFlowRepository capitalFlowRepository,
        IRiskProfileRepository riskProfileRepository,
        IFundamentalDataProvider fundamentalDataProvider,
        IComprehensiveStockDataProvider comprehensiveProvider,
        IMarketDataProvider marketDataProvider,
        ICorporateActionRepository corporateActionRepository,
        ITradePlanRepository tradePlanRepository,
        IMemoryCache cache,
        ILogger<RiskCalculationService> logger)
    {
        _portfolioRepository = portfolioRepository;
        _tradeRepository = tradeRepository;
        _stockPriceService = stockPriceService;
        _stopLossTargetRepository = stopLossTargetRepository;
        _snapshotRepository = snapshotRepository;
        _stockPriceRepository = stockPriceRepository;
        _pnlService = pnlService;
        _capitalFlowRepository = capitalFlowRepository;
        _riskProfileRepository = riskProfileRepository;
        _fundamentalDataProvider = fundamentalDataProvider;
        _comprehensiveProvider = comprehensiveProvider;
        _marketDataProvider = marketDataProvider;
        _corporateActionRepository = corporateActionRepository;
        _tradePlanRepository = tradePlanRepository;
        _cache = cache;
        _logger = logger;
    }

    public async Task<decimal> CalculatePositionSizePercentAsync(string portfolioId, string symbol, CancellationToken cancellationToken = default)
    {
        var pnlSummary = await _pnlService.CalculatePortfolioPnLAsync(portfolioId, cancellationToken);
        if (pnlSummary.TotalPortfolioValue <= 0) return 0;

        try
        {
            var positionPnl = await _pnlService.CalculatePositionPnLAsync(portfolioId, new StockSymbol(symbol), cancellationToken);
            return (positionPnl.MarketValue / pnlSummary.TotalPortfolioValue) * 100;
        }
        catch
        {
            return 0;
        }
    }

    public async Task<PortfolioRiskSummary> GetPortfolioRiskSummaryAsync(string portfolioId, CancellationToken cancellationToken = default)
    {
        var portfolio = await _portfolioRepository.GetByIdAsync(portfolioId, cancellationToken);
        if (portfolio == null)
            throw new ArgumentException("Portfolio not found", nameof(portfolioId));

        var trades = await _tradeRepository.GetByPortfolioIdAsync(portfolioId, cancellationToken);
        var tradesBySymbol = trades.GroupBy(t => t.Symbol).ToList();
        var stopLossTargets = await _stopLossTargetRepository.GetByPortfolioIdAsync(portfolioId, cancellationToken);
        var slTargetMap = stopLossTargets
            .GroupBy(s => s.Symbol)
            .ToDictionary(g => g.Key, g => g.Last());

        // Ngưỡng lưu là giá tuyệt đối tại lúc đặt — sau ngày GDKHQ phải điều chỉnh
        // theo cùng hệ số với giá thị trường, không thì báo "đã thủng SL" sai.
        var corporateActions = (await _corporateActionRepository
            .GetByPortfolioIdAsync(portfolioId, cancellationToken)).ToList();
        var actionsBySymbol = corporateActions.ToLookup(a => a.Symbol, StringComparer.OrdinalIgnoreCase);

        // Đường lùi khi vị thế không có bản ghi stop_loss_targets: lấy ngưỡng từ kế hoạch.
        // Collection đó chỉ được ghi từ trade-wizard và form tay ở trang rủi ro, nên vị thế vào
        // bằng đường khác không có bản ghi nào và bị báo "chưa đặt stop-loss" oan (ADR-0017).
        // Bỏ kế hoạch có StopLoss = 0 — không đặt ngưỡng thì không được che kế hoạch có đặt.
        var openPlans = await _tradePlanRepository.GetOpenByPortfolioIdAsync(portfolioId, cancellationToken);
        var planBySymbol = openPlans
            // Chỉ kế hoạch không phải BÁN (quy ước miền: Direction trống = Mua, như TradePlan.IsSellDirection): vị thế ở đây luôn là vị thế mua, còn SL của kế hoạch BÁN nằm trên giá vào nên
            // dùng làm SL mua sẽ cho khoảng cách âm và "thủng SL" giả ở hàng đợi quyết định.
            .Where(p => p.StopLoss > 0
                && !string.Equals(p.Direction, "Sell", StringComparison.OrdinalIgnoreCase)
                && p.Status is TradePlanStatus.Ready or TradePlanStatus.InProgress or TradePlanStatus.Executed)
            .GroupBy(p => p.Symbol, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(p => p.UpdatedAt).First(),
                StringComparer.OrdinalIgnoreCase);

        // Calculate total portfolio value
        var pnlSummary = await _pnlService.CalculatePortfolioPnLAsync(portfolioId, cancellationToken);
        var totalFlows = await _capitalFlowRepository.GetTotalFlowByPortfolioIdAsync(portfolioId, cancellationToken);
        var cashBalance = portfolio.InitialCapital + totalFlows - pnlSummary.TotalInvested;
        // Use the larger of net worth or total market value as denominator for position sizing,
        // ensuring position percentages never exceed 100%
        var totalValue = Math.Max(pnlSummary.TotalPortfolioValue + cashBalance, pnlSummary.TotalPortfolioValue);

        var positions = new List<PositionRiskItem>();
        foreach (var symbolGroup in tradesBySymbol)
        {
            try
            {
                var positionPnl = await _pnlService.CalculatePositionPnLAsync(
                    portfolioId, new StockSymbol(symbolGroup.Key), cancellationToken);

                if (positionPnl.Quantity <= 0) continue;

                var positionSizePercent = totalValue > 0 ? (positionPnl.MarketValue / totalValue) * 100 : 0;
                slTargetMap.TryGetValue(symbolGroup.Key, out var slTarget);

                var symbolActions = actionsBySymbol[symbolGroup.Key];

                // Ưu tiên bản ghi stop_loss_targets — form ở trang rủi ro ghi trực tiếp vào đó,
                // nên người dùng vừa sửa ở đấy phải thắng. Kế hoạch là đường lùi.
                string? stopLossSource = null;
                string? sourceTradePlanId = null;
                decimal? adjustedStopLoss = null;
                decimal? adjustedTarget = null;
                decimal? adjustedEntry = null;

                if (slTarget != null)
                {
                    stopLossSource = StopLossSourceTarget;
                    adjustedStopLoss = CorporateActionAdjuster.AdjustPrice(slTarget.StopLossPrice, slTarget.UpdatedAt, symbolActions);
                    adjustedTarget = CorporateActionAdjuster.AdjustPrice(slTarget.TargetPrice, slTarget.UpdatedAt, symbolActions);
                    adjustedEntry = CorporateActionAdjuster.AdjustPrice(slTarget.EntryPrice, slTarget.UpdatedAt, symbolActions);
                }
                else if (planBySymbol.TryGetValue(symbolGroup.Key, out var slPlan))
                {
                    // Mốc điều chỉnh riêng của kế hoạch: PricesSetAt, không phải UpdatedAt —
                    // sửa ghi chú cũng dời UpdatedAt thì việc điều chỉnh bị vô hiệu.
                    var planAnchor = TradePlanPriceAdjuster.PriceAnchor(slPlan);
                    stopLossSource = StopLossSourcePlan;
                    sourceTradePlanId = slPlan.Id;
                    adjustedStopLoss = CorporateActionAdjuster.AdjustPrice(slPlan.StopLoss, planAnchor, symbolActions);
                    adjustedEntry = CorporateActionAdjuster.AdjustPrice(slPlan.EntryPrice, planAnchor, symbolActions);
                    adjustedTarget = slPlan.Target > 0
                        ? CorporateActionAdjuster.AdjustPrice(slPlan.Target, planAnchor, symbolActions)
                        : null;
                }

                var adjustedRiskPerShare = adjustedEntry.HasValue && adjustedStopLoss.HasValue
                    ? adjustedEntry.Value - adjustedStopLoss.Value
                    : (decimal?)null;
                var adjustedReward = adjustedEntry.HasValue && adjustedTarget.HasValue
                    ? adjustedTarget.Value - adjustedEntry.Value
                    : (decimal?)null;

                var item = new PositionRiskItem
                {
                    Symbol = symbolGroup.Key,
                    Quantity = positionPnl.Quantity,
                    CurrentPrice = positionPnl.CurrentPrice,
                    MarketValue = positionPnl.MarketValue,
                    PositionSizePercent = positionSizePercent,
                    StopLossPrice = adjustedStopLoss,
                    TargetPrice = adjustedTarget,
                    // null = chưa đặt stop-loss (khác hẳn "tỷ lệ bằng 0"). Bản tin AI kiểm
                    // HasValue để in "—", nên trả 0 ở đây sẽ đọc thành R:R = 0.
                    RiskRewardRatio = stopLossSource == null
                        ? null
                        : adjustedRiskPerShare > 0 ? adjustedReward / adjustedRiskPerShare : 0,
                    StopLossSource = stopLossSource,
                    TradePlanId = sourceTradePlanId,
                    RiskPerShare = adjustedRiskPerShare,
                    RiskAmount = adjustedRiskPerShare.HasValue ? adjustedRiskPerShare * positionPnl.Quantity : null,
                    DistanceToStopLossPercent = adjustedStopLoss.HasValue && positionPnl.CurrentPrice > 0
                        ? ((positionPnl.CurrentPrice - adjustedStopLoss.Value) / positionPnl.CurrentPrice) * 100 : 0,
                    DistanceToTargetPercent = adjustedTarget.HasValue && positionPnl.CurrentPrice > 0
                        ? ((adjustedTarget.Value - positionPnl.CurrentPrice) / positionPnl.CurrentPrice) * 100 : 0
                };
                positions.Add(item);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error calculating risk for {Symbol} in portfolio {PortfolioId}",
                    symbolGroup.Key, portfolioId);
            }
        }

        // Get drawdown and VaR
        var drawdown = await CalculateMaxDrawdownAsync(portfolioId, cancellationToken);
        decimal var95 = 0;
        try { var95 = await CalculateValueAtRiskAsync(portfolioId, cancellationToken); } catch { }

        return new PortfolioRiskSummary
        {
            PortfolioId = portfolioId,
            TotalValue = totalValue,
            Positions = positions,
            MaxDrawdown = drawdown.MaxDrawdownPercent,
            ValueAtRisk95 = var95,
            LargestPositionPercent = positions.Any() ? positions.Max(p => p.PositionSizePercent) : 0,
            PositionCount = positions.Count
        };
    }

    public async Task<DrawdownResult> CalculateMaxDrawdownAsync(string portfolioId, CancellationToken cancellationToken = default)
    {
        var snapshots = await _snapshotRepository.GetByPortfolioIdAsync(
            portfolioId, DateTime.UtcNow.AddYears(-5), DateTime.UtcNow, cancellationToken);
        var sortedSnapshots = snapshots.OrderBy(s => s.SnapshotDate).ToList();

        var result = new DrawdownResult { PortfolioId = portfolioId };

        if (sortedSnapshots.Count < 2) return result;

        decimal peak = sortedSnapshots[0].TotalValue;
        DateTime peakDate = sortedSnapshots[0].SnapshotDate;
        decimal maxDrawdown = 0;
        DateTime? maxDrawdownPeakDate = null;
        decimal? maxDrawdownPeakValue = null;
        DateTime? maxDrawdownTroughDate = null;
        decimal? maxDrawdownTroughValue = null;

        foreach (var snapshot in sortedSnapshots)
        {
            if (snapshot.TotalValue > peak)
            {
                peak = snapshot.TotalValue;
                peakDate = snapshot.SnapshotDate;
            }

            var drawdown = peak > 0 ? ((peak - snapshot.TotalValue) / peak) * 100 : 0;
            result.DrawdownSeries.Add(new DrawdownPoint
            {
                Date = snapshot.SnapshotDate,
                Value = snapshot.TotalValue,
                DrawdownPercent = drawdown
            });

            if (drawdown > maxDrawdown)
            {
                maxDrawdown = drawdown;
                maxDrawdownPeakDate = peakDate;
                maxDrawdownPeakValue = peak;
                maxDrawdownTroughDate = snapshot.SnapshotDate;
                maxDrawdownTroughValue = snapshot.TotalValue;
            }
        }

        // Current drawdown
        var lastSnapshot = sortedSnapshots.Last();
        var currentDrawdown = peak > 0 ? ((peak - lastSnapshot.TotalValue) / peak) * 100 : 0;

        result.MaxDrawdownPercent = maxDrawdown;
        result.CurrentDrawdownPercent = currentDrawdown;
        result.PeakDate = maxDrawdownPeakDate;
        result.PeakValue = maxDrawdownPeakValue;
        result.TroughDate = maxDrawdownTroughDate;
        result.TroughValue = maxDrawdownTroughValue;

        return result;
    }

    public async Task<decimal> CalculateValueAtRiskAsync(string portfolioId, CancellationToken cancellationToken = default)
    {
        // VaR (95%) = μ - 1.645σ (parametric method)
        var snapshots = await _snapshotRepository.GetByPortfolioIdAsync(
            portfolioId, DateTime.UtcNow.AddYears(-1), DateTime.UtcNow, cancellationToken);
        var sortedSnapshots = snapshots.OrderBy(s => s.SnapshotDate).ToList();

        if (sortedSnapshots.Count < 10) return 0;

        // Calculate daily returns
        var dailyReturns = new List<decimal>();
        for (int i = 1; i < sortedSnapshots.Count; i++)
        {
            if (sortedSnapshots[i - 1].TotalValue > 0)
            {
                var dailyReturn = (sortedSnapshots[i].TotalValue - sortedSnapshots[i - 1].TotalValue) / sortedSnapshots[i - 1].TotalValue;
                dailyReturns.Add(dailyReturn);
            }
        }

        if (dailyReturns.Count < 5) return 0;

        var mean = dailyReturns.Average();
        var variance = dailyReturns.Sum(r => (r - mean) * (r - mean)) / dailyReturns.Count;
        var stdDev = (decimal)Math.Sqrt((double)variance);

        // VaR at 95% confidence = μ - 1.645σ (as percentage)
        var var95 = (mean - 1.645m * stdDev) * 100;
        return Math.Abs(var95);
    }

    public async Task<CorrelationMatrix> CalculateCorrelationMatrixAsync(string portfolioId, CancellationToken cancellationToken = default)
    {
        var trades = await _tradeRepository.GetByPortfolioIdAsync(portfolioId, cancellationToken);
        var symbols = trades.Select(t => t.Symbol).Distinct().ToList();

        var result = new CorrelationMatrix
        {
            PortfolioId = portfolioId,
            Symbols = symbols
        };

        if (symbols.Count < 2) return result;

        // Get price history for each symbol (last 90 days)
        var from = DateTime.UtcNow.AddDays(-90);
        var to = DateTime.UtcNow;
        var priceHistories = new Dictionary<string, List<decimal>>();

        foreach (var symbol in symbols)
        {
            var prices = await _stockPriceRepository.GetBySymbolAsync(symbol, from, to, cancellationToken);
            var priceList = prices.OrderBy(p => p.Date).Select(p => p.Close).ToList();
            if (priceList.Count > 1)
            {
                // Convert to returns
                var returns = new List<decimal>();
                for (int i = 1; i < priceList.Count; i++)
                {
                    if (priceList[i - 1] > 0)
                        returns.Add((priceList[i] - priceList[i - 1]) / priceList[i - 1]);
                }
                priceHistories[symbol] = returns;
            }
        }

        // Calculate correlation pairs
        var pairs = new List<CorrelationPair>();
        for (int i = 0; i < symbols.Count; i++)
        {
            for (int j = i + 1; j < symbols.Count; j++)
            {
                if (priceHistories.TryGetValue(symbols[i], out var returns1) &&
                    priceHistories.TryGetValue(symbols[j], out var returns2))
                {
                    var correlation = CalculateCorrelation(returns1, returns2);
                    pairs.Add(new CorrelationPair
                    {
                        Symbol1 = symbols[i],
                        Symbol2 = symbols[j],
                        Correlation = correlation
                    });
                }
            }
        }

        result.Pairs = pairs;
        return result;
    }

    // Tổng giá trị danh mục = giá trị vị thế + tiền mặt còn lại. Đặt ở một chỗ vì mọi phép chia tỷ
    // trọng đều dùng đúng mẫu số này; tính lại ở nơi khác là hai bên sẽ lệch.
    private static decimal ComputeTotalValue(
        decimal totalPortfolioValue, decimal initialCapital, decimal totalFlows, decimal totalInvested)
    {
        var cashBalance = initialCapital + totalFlows - totalInvested;
        return Math.Max(totalPortfolioValue + cashBalance, totalPortfolioValue);
    }

    // Ngành đọc qua IComprehensiveStockDataProvider vì đó là provider được đăng ký thật.
    // IFundamentalDataProvider đang là NoOpFundamentalDataProvider (luôn trả null), nên trước đây
    // mọi vị thế rơi vào rổ "Không xác định" và hạn mức ngành chưa từng bắn.
    /// <summary>
    /// Mỗi lời gọi <c>GetComprehensiveDataAsync</c> là 9 request HTTP song song sang provider ngoài
    /// chỉ để đọc một chuỗi ngành, mà endpoint tỷ trọng bị gọi lại mỗi nhịp debounce 500ms trên form.
    /// Nhãn ngành gần như không đổi nên cache dài hạn được — cùng cách các provider Hmoney khác làm.
    /// </summary>
    private async Task<string?> ResolveIndustryAsync(string symbol, CancellationToken cancellationToken)
    {
        var cacheKey = $"{IndustryCacheKeyPrefix}{symbol}";
        if (_cache.TryGetValue<string>(cacheKey, out var cached))
            return cached;

        try
        {
            var comprehensive = await _comprehensiveProvider.GetComprehensiveDataAsync(symbol, cancellationToken);
            var industry = comprehensive?.Company?.Industry;

            // Chỉ cache khi tra RA ngành. Cache cả ca rỗng/lỗi là đóng băng mã đó thành "không rõ
            // ngành" suốt TTL — một lỗi mạng nhất thời sẽ làm im cảnh báo tập trung trong nhiều giờ.
            if (!string.IsNullOrWhiteSpace(industry))
                _cache.Set(cacheKey, industry, IndustryCacheTtl);

            return industry;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Không tra được ngành cho {Symbol}", symbol);
            return null;
        }
    }

    public async Task<SectorExposureForPlan> GetSectorExposureForPlanAsync(
        string portfolioId, string symbol, decimal addValue, CancellationToken cancellationToken = default)
    {
        var normalized = symbol.Trim().ToUpperInvariant();
        var riskProfile = await _riskProfileRepository.GetByPortfolioIdAsync(portfolioId, cancellationToken);
        var result = new SectorExposureForPlan
        {
            Symbol = normalized,
            LimitPercent = riskProfile?.MaxSectorExposurePercent ?? 40m
        };

        result.Sector = await ResolveIndustryAsync(normalized, cancellationToken);
        if (string.IsNullOrEmpty(result.Sector))
            return result;

        var pnlSummary = await _pnlService.CalculatePortfolioPnLAsync(portfolioId, cancellationToken);
        var totalFlows = await _capitalFlowRepository.GetTotalFlowByPortfolioIdAsync(portfolioId, cancellationToken);
        var portfolio = await _portfolioRepository.GetByIdAsync(portfolioId, cancellationToken);
        var totalValue = ComputeTotalValue(
            pnlSummary.TotalPortfolioValue, portfolio?.InitialCapital ?? 0m, totalFlows, pnlSummary.TotalInvested);
        if (totalValue <= 0)
            return result;

        var trades = await _tradeRepository.GetByPortfolioIdAsync(portfolioId, cancellationToken);
        var sectorValue = 0m;
        foreach (var held in trades.Select(t => t.Symbol).Distinct())
        {
            // Tra ngành TRƯỚC rồi mới tính P&L: phần lớn mã thuộc ngành khác nên bỏ sớm giúp
            // tránh hẳn lời gọi P&L đắt (mỗi lời gọi đọc lại trade + sự kiện quyền của mã đó).
            // Endpoint này bị gọi lại mỗi nhịp debounce 500ms trên form nên thứ tự có giá trị thật.
            // Mã đang gõ luôn nằm trong danh sách đang giữ nếu đã có vị thế — ngành của nó vừa tra
            // xong ở trên, tra lại là thêm 9 request HTTP cho đúng một dữ liệu đã nằm trong tay.
            var heldSector = held == normalized
                ? result.Sector
                : await ResolveIndustryAsync(held, cancellationToken);
            if (heldSector != result.Sector)
                continue;

            try
            {
                var positionPnl = await _pnlService.CalculatePositionPnLAsync(
                    portfolioId, new StockSymbol(held), cancellationToken);
                if (positionPnl.Quantity <= 0)
                    continue;

                sectorValue += positionPnl.MarketValue;
                if (held != normalized)
                    result.SameSectorSymbols.Add(held);
            }
            catch (Exception ex)
            {
                // Mã không tra được giá (huỷ niêm yết, feed hụt) làm PnLService ném lỗi. Bỏ qua mã
                // đó chứ không để sập cả phép tính — cùng cách xử lý với đường optimization.
                _logger.LogWarning(ex, "Bỏ qua {Symbol} khi tính tỷ trọng ngành", held);
            }
        }

        result.CurrentPercent = Math.Round((sectorValue / totalValue) * 100, 2);
        // Mẫu số KHÔNG cộng addValue: totalValue đã gồm tiền mặt, nên mua bằng tiền trong danh mục
        // chỉ chuyển tiền mặt thành giá trị vị thế — tổng không đổi.
        result.ProjectedPercent = Math.Round(((sectorValue + addValue) / totalValue) * 100, 2);
        return result;
    }

    public async Task<PortfolioOptimizationResult> GetPortfolioOptimizationAsync(string portfolioId, CancellationToken cancellationToken = default)
    {
        var result = new PortfolioOptimizationResult { PortfolioId = portfolioId };

        // Get risk profile (or use defaults)
        var riskProfile = await _riskProfileRepository.GetByPortfolioIdAsync(portfolioId, cancellationToken);
        var maxPositionSize = riskProfile?.MaxPositionSizePercent ?? 20m;
        var maxSectorExposure = riskProfile?.MaxSectorExposurePercent ?? 40m;

        // Get trades and build position data
        var trades = await _tradeRepository.GetByPortfolioIdAsync(portfolioId, cancellationToken);
        var symbols = trades.Select(t => t.Symbol).Distinct().ToList();

        if (!symbols.Any())
        {
            result.DiversificationScore = 0m;
            return result;
        }

        // Calculate portfolio value
        var pnlSummary = await _pnlService.CalculatePortfolioPnLAsync(portfolioId, cancellationToken);
        var totalFlows = await _capitalFlowRepository.GetTotalFlowByPortfolioIdAsync(portfolioId, cancellationToken);
        var portfolio = await _portfolioRepository.GetByIdAsync(portfolioId, cancellationToken);
        var totalValue = ComputeTotalValue(
            pnlSummary.TotalPortfolioValue, portfolio?.InitialCapital ?? 0m, totalFlows, pnlSummary.TotalInvested);
        result.TotalValue = totalValue;

        if (totalValue <= 0)
        {
            result.DiversificationScore = 0m;
            return result;
        }

        // Build position data with sector info
        var positionData = new List<(string Symbol, decimal MarketValue, decimal PositionPercent, string? Sector)>();
        foreach (var symbol in symbols)
        {
            try
            {
                var positionPnl = await _pnlService.CalculatePositionPnLAsync(
                    portfolioId, new StockSymbol(symbol), cancellationToken);
                if (positionPnl.Quantity <= 0) continue;

                var positionPercent = (positionPnl.MarketValue / totalValue) * 100;

                var sector = await ResolveIndustryAsync(symbol, cancellationToken);

                positionData.Add((symbol, positionPnl.MarketValue, positionPercent, sector));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error calculating optimization for {Symbol}", symbol);
            }
        }

        // 1. Concentration alerts
        foreach (var pos in positionData)
        {
            if (pos.PositionPercent > maxPositionSize)
            {
                var severity = pos.PositionPercent > maxPositionSize * 1.5m ? "danger" : "warning";
                result.ConcentrationAlerts.Add(new ConcentrationAlert
                {
                    Symbol = pos.Symbol,
                    PositionPercent = Math.Round(pos.PositionPercent, 2),
                    Limit = maxPositionSize,
                    Severity = severity
                });
            }
        }

        // 2. Sector diversification
        var sectorGroups = positionData
            .Where(p => !string.IsNullOrEmpty(p.Sector))
            .GroupBy(p => p.Sector!)
            .ToList();

        foreach (var group in sectorGroups)
        {
            var sectorValue = group.Sum(p => p.MarketValue);
            var exposurePercent = (sectorValue / totalValue) * 100;
            result.SectorExposures.Add(new SectorExposure
            {
                Sector = group.Key,
                Symbols = group.Select(p => p.Symbol).ToList(),
                TotalValue = sectorValue,
                ExposurePercent = Math.Round(exposurePercent, 2),
                Limit = maxSectorExposure,
                IsOverweight = exposurePercent > maxSectorExposure
            });
        }

        // Add "Không xác định" sector for positions without sector data
        var unknownSector = positionData.Where(p => string.IsNullOrEmpty(p.Sector)).ToList();
        if (unknownSector.Any())
        {
            var sectorValue = unknownSector.Sum(p => p.MarketValue);
            var unknownPercent = (sectorValue / totalValue) * 100;
            result.SectorExposures.Add(new SectorExposure
            {
                Sector = "Không xác định",
                Symbols = unknownSector.Select(p => p.Symbol).ToList(),
                TotalValue = sectorValue,
                ExposurePercent = Math.Round(unknownPercent, 2),
                Limit = maxSectorExposure,
                // So hạn mức như mọi rổ khác: không biết mình đang dồn vào đâu là một thông tin,
                // không phải sự vắng mặt của thông tin. Hardcode false ở đây từng làm rổ này
                // không bao giờ cảnh báo, kể cả khi nó chiếm phần lớn danh mục.
                IsOverweight = unknownPercent > maxSectorExposure
            });
        }

        // 3. Correlation warnings
        var correlationMatrix = await CalculateCorrelationMatrixAsync(portfolioId, cancellationToken);
        foreach (var pair in correlationMatrix.Pairs)
        {
            if (Math.Abs(pair.Correlation) > 0.5m)
            {
                result.CorrelationWarnings.Add(new CorrelationWarning
                {
                    Symbol1 = pair.Symbol1,
                    Symbol2 = pair.Symbol2,
                    Correlation = Math.Round(pair.Correlation, 4),
                    RiskLevel = Math.Abs(pair.Correlation) > 0.7m ? "high" : "medium"
                });
            }
        }

        // 4. Diversification score (0-100)
        result.DiversificationScore = CalculateDiversificationScore(
            positionData, sectorGroups.Count, result.CorrelationWarnings.Count,
            result.ConcentrationAlerts.Count, result.SectorExposures.Count(s => s.IsOverweight));

        // 5. Recommendations
        result.Recommendations = GenerateRecommendations(result, maxPositionSize, maxSectorExposure);

        return result;
    }

    public async Task<TrailingStopAlertsResult> GetTrailingStopAlertsAsync(string portfolioId, CancellationToken cancellationToken = default)
    {
        var result = new TrailingStopAlertsResult { PortfolioId = portfolioId };

        var slTargets = await _stopLossTargetRepository.GetByPortfolioIdAsync(portfolioId, cancellationToken);
        var actionsBySymbol = (await _corporateActionRepository.GetByPortfolioIdAsync(portfolioId, cancellationToken))
            .ToLookup(a => a.Symbol, StringComparer.OrdinalIgnoreCase);

        // Filter to active trailing stops only
        var activeTrailingStops = slTargets
            .Where(s => s.TrailingStopPercent.HasValue && s.TrailingStopPercent > 0
                        && !s.IsStopLossTriggered && !s.IsTargetTriggered)
            .ToList();

        result.TotalActiveTrailingStops = activeTrailingStops.Count;

        foreach (var target in activeTrailingStops)
        {
            try
            {
                var currentPriceMoney = await _stockPriceService.GetCurrentPriceAsync(
                    new StockSymbol(target.Symbol));
                var currentPrice = currentPriceMoney.Amount;

                if (currentPrice <= 0 || !target.TrailingStopPrice.HasValue) continue;

                // TrailingStopPrice cũng là giá tuyệt đối — không điều chỉnh thì sau ngày GDKHQ
                // khoảng cách tính ra vô nghĩa và báo "danger" sai.
                var trailingStopPrice = CorporateActionAdjuster.AdjustPrice(
                    target.TrailingStopPrice.Value, target.UpdatedAt, actionsBySymbol[target.Symbol]);
                var distancePercent = currentPrice > 0
                    ? ((currentPrice - trailingStopPrice) / currentPrice) * 100
                    : 0;

                // Check if price has risen → suggest new trailing stop
                var newTrailingStopPrice = currentPrice * (1 - target.TrailingStopPercent!.Value / 100);
                var shouldUpdate = newTrailingStopPrice > trailingStopPrice;

                var severity = distancePercent <= 2 ? "danger" : distancePercent <= 5 ? "warning" : "safe";

                result.Alerts.Add(new TrailingStopAlert
                {
                    Symbol = target.Symbol,
                    TradeId = target.TradeId,
                    EntryPrice = target.EntryPrice,
                    CurrentPrice = currentPrice,
                    TrailingStopPercent = target.TrailingStopPercent.Value,
                    TrailingStopPrice = trailingStopPrice,
                    DistancePercent = Math.Round(distancePercent, 2),
                    Severity = severity,
                    ShouldUpdatePrice = shouldUpdate,
                    NewTrailingStopPrice = shouldUpdate ? Math.Round(newTrailingStopPrice, 0) : null
                });
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error checking trailing stop for {Symbol}", target.Symbol);
            }
        }

        result.AlertCount = result.Alerts.Count(a => a.Severity != "safe");
        return result;
    }

    public async Task<StressTestResult> CalculateStressTestAsync(
        string portfolioId, decimal marketChangePercent, CancellationToken cancellationToken = default)
    {
        var result = new StressTestResult
        {
            PortfolioId = portfolioId,
            MarketChangePercent = marketChangePercent
        };

        // Số lượng phải gồm cả cổ phiếu từ sự kiện quyền — kể cả phần chưa về tài khoản,
        // vì giá thị trường đã điều chỉnh ngay tại ngày GDKHQ.
        var trades = await _tradeRepository.GetByPortfolioIdAsync(portfolioId, cancellationToken);
        var corporateActions = await _corporateActionRepository.GetByPortfolioIdAsync(portfolioId, cancellationToken);
        var positions = PositionBuilder.Build(trades, corporateActions, DateTime.UtcNow);

        // Pre-fetch VN-INDEX prices once for beta fallback calculation
        List<decimal>? cachedIndexReturns = null;
        try
        {
            var from = DateTime.UtcNow.AddMonths(-6);
            var to = DateTime.UtcNow;
            var indexPrices = await _marketDataProvider.GetHistoricalPricesAsync("VNINDEX", from, to, cancellationToken);
            if (indexPrices.Count >= 20)
                cachedIndexReturns = indexPrices.Zip(indexPrices.Skip(1), (a, b) => b.Close / a.Close - 1).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to pre-fetch VN-INDEX prices for beta calculation");
        }

        decimal totalValueBefore = 0;
        decimal totalImpact = 0;

        foreach (var position in positions.Where(p => p.TotalQuantity > 0))
        {
            var symbol = position.Symbol;
            var qty = position.TotalQuantity;
            try
            {
                var currentPriceMoney = await _stockPriceService.GetCurrentPriceAsync(
                    new Domain.ValueObjects.StockSymbol(symbol));
                var currentPrice = currentPriceMoney.Amount;
                var marketValue = qty * currentPrice;

                // Get beta: try comprehensive provider → fallback correlation → fallback 1.0
                var beta = await GetBetaForSymbolAsync(symbol, cachedIndexReturns, cancellationToken);

                var impact = marketValue * (marketChangePercent / 100m) * beta;

                result.Positions.Add(new StressTestPositionItem
                {
                    Symbol = symbol,
                    MarketValue = marketValue,
                    Beta = beta,
                    Impact = impact,
                    ValueAfter = marketValue + impact
                });

                totalValueBefore += marketValue;
                totalImpact += impact;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error calculating stress test for {Symbol}", symbol);
            }
        }

        result.TotalValueBefore = totalValueBefore;
        result.TotalImpact = totalImpact;
        result.TotalValueAfter = totalValueBefore + totalImpact;
        result.TotalImpactPercent = totalValueBefore > 0
            ? Math.Round(totalImpact / totalValueBefore * 100, 2)
            : 0;

        return result;
    }

    public async Task<RiskBudgetStatus> CheckRiskBudgetAsync(
        string portfolioId, CancellationToken cancellationToken = default)
    {
        var today = DateTime.UtcNow.Date;
        var tradesToday = (await _tradeRepository.GetByPortfolioIdAndDateRangeAsync(
            portfolioId, today, today, cancellationToken)).ToList();

        var profile = await _riskProfileRepository.GetByPortfolioIdAsync(portfolioId, cancellationToken);

        var status = new RiskBudgetStatus
        {
            TradesToday = tradesToday.Count,
            MaxDailyTrades = profile?.MaxDailyTrades,
            DailyLossLimitPercent = profile?.DailyLossLimitPercent
        };

        // Check trade count limit
        if (profile?.MaxDailyTrades.HasValue == true && tradesToday.Count >= profile.MaxDailyTrades.Value)
        {
            status.IsLocked = true;
            status.LockReason = $"Đã đạt giới hạn {profile.MaxDailyTrades} lệnh/ngày";
        }

        // Calculate daily P&L from today's SELL trades
        var sellTrades = tradesToday.Where(t => t.TradeType == Domain.Entities.TradeType.SELL).ToList();
        if (sellTrades.Any())
        {
            // Lãi/lỗ trong ngày = lãi đã thực hiện tính đến hôm nay trừ đi phần tính đến hết hôm qua.
            // Đi qua PositionBuilder để có giá vốn bình quân gia quyền, trừ phí/thuế, và đã tính
            // cổ phiếu từ sự kiện quyền — trung bình không trọng số trên trade thô lệch cả dấu.
            var allTrades = (await _tradeRepository.GetByPortfolioIdAsync(portfolioId, cancellationToken)).ToList();
            var corporateActions = (await _corporateActionRepository
                .GetByPortfolioIdAsync(portfolioId, cancellationToken)).ToList();

            var realizedThroughToday = PositionBuilder.Build(allTrades, corporateActions, today)
                .Sum(p => p.RealizedPnL);
            var realizedThroughYesterday = PositionBuilder.Build(allTrades, corporateActions, today.AddDays(-1))
                .Sum(p => p.RealizedPnL);

            var dailyPnl = realizedThroughToday - realizedThroughYesterday;
            status.DailyPnl = dailyPnl;

            // Check loss limit
            if (profile?.DailyLossLimitPercent.HasValue == true && dailyPnl < 0)
            {
                try
                {
                    var portfolioPnl = await _pnlService.CalculatePortfolioPnLAsync(portfolioId, cancellationToken);
                    if (portfolioPnl.TotalPortfolioValue > 0)
                    {
                        var lossPercent = Math.Abs(dailyPnl) / portfolioPnl.TotalPortfolioValue * 100;
                        if (lossPercent >= profile.DailyLossLimitPercent.Value)
                        {
                            status.IsLocked = true;
                            status.LockReason = $"Lỗ trong ngày ({lossPercent:F1}%) vượt giới hạn {profile.DailyLossLimitPercent}%";
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Error calculating portfolio value for budget check");
                }
            }
        }

        return status;
    }

    private async Task<decimal> GetBetaForSymbolAsync(
        string symbol, List<decimal>? cachedIndexReturns, CancellationToken cancellationToken)
    {
        try
        {
            var data = await _comprehensiveProvider.GetComprehensiveDataAsync(symbol, cancellationToken);
            if (data?.Indicators?.Beta.HasValue == true)
                return data.Indicators.Beta.Value;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to get beta from comprehensive provider for {Symbol}", symbol);
        }

        // Fallback: calculate from price correlation with VN-INDEX (using cached index returns)
        if (cachedIndexReturns != null)
        {
            try
            {
                var from = DateTime.UtcNow.AddMonths(-6);
                var to = DateTime.UtcNow;
                var stockPrices = await _marketDataProvider.GetHistoricalPricesAsync(symbol, from, to, cancellationToken);

                if (stockPrices.Count >= 20)
                {
                    var stockReturns = stockPrices.Zip(stockPrices.Skip(1), (a, b) => b.Close / a.Close - 1).ToList();
                    var n = Math.Min(stockReturns.Count, cachedIndexReturns.Count);

                    if (n >= 10)
                    {
                        var sr = stockReturns.TakeLast(n).ToList();
                        var ir = cachedIndexReturns.TakeLast(n).ToList();
                        var meanI = ir.Average();
                        var varI = ir.Sum(r => (r - meanI) * (r - meanI)) / n;
                        if (varI > 0)
                        {
                            var meanS = sr.Average();
                            var covSI = sr.Zip(ir, (s, i) => (s - meanS) * (i - meanI)).Sum() / n;
                            var beta = covSI / varI;
                            return Math.Round(Math.Max(0.1m, Math.Min(3.0m, beta)), 2);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to calculate beta from price history for {Symbol}", symbol);
            }
        }

        return 1.0m; // Final fallback
    }

    private static decimal CalculateDiversificationScore(
        List<(string Symbol, decimal MarketValue, decimal PositionPercent, string? Sector)> positions,
        int sectorCount, int highCorrelationCount, int concentrationAlertCount, int overweightSectorCount)
    {
        if (!positions.Any()) return 0m;

        decimal score = 100m;

        // Penalize for concentration (each alert costs 15 points)
        score -= concentrationAlertCount * 15m;

        // Penalize for sector overweight (each costs 10 points)
        score -= overweightSectorCount * 10m;

        // Penalize for high correlation (each costs 5 points)
        score -= highCorrelationCount * 5m;

        // Bonus for sector diversity (more unique sectors = better)
        if (sectorCount >= 4) score = Math.Min(score + 10m, 100m);
        else if (sectorCount >= 3) score = Math.Min(score + 5m, 100m);

        // Bonus for number of positions (3-8 is ideal)
        if (positions.Count >= 3 && positions.Count <= 8) score = Math.Min(score + 5m, 100m);

        // Penalize for too few positions
        if (positions.Count == 1) score -= 20m;

        return Math.Max(0m, Math.Min(100m, Math.Round(score, 1)));
    }

    private static List<string> GenerateRecommendations(
        PortfolioOptimizationResult result, decimal maxPositionSize, decimal maxSectorExposure)
    {
        var recommendations = new List<string>();

        foreach (var alert in result.ConcentrationAlerts)
        {
            recommendations.Add(
                $"Giảm tỷ trọng {alert.Symbol} ({alert.PositionPercent:F1}% > giới hạn {maxPositionSize:F0}%)");
        }

        foreach (var sector in result.SectorExposures.Where(s => s.IsOverweight))
        {
            recommendations.Add(
                $"Ngành {sector.Sector} chiếm {sector.ExposurePercent:F1}% danh mục (giới hạn {maxSectorExposure:F0}%), cân nhắc đa dạng hóa");
        }

        foreach (var warning in result.CorrelationWarnings.Where(w => w.RiskLevel == "high"))
        {
            recommendations.Add(
                $"{warning.Symbol1} và {warning.Symbol2} tương quan cao ({warning.Correlation:F2}), rủi ro tập trung");
        }

        if (result.DiversificationScore >= 80)
            recommendations.Add("Danh mục đa dạng hóa tốt");

        return recommendations;
    }

    private static decimal CalculateCorrelation(List<decimal> x, List<decimal> y)
    {
        var n = Math.Min(x.Count, y.Count);
        if (n < 5) return 0;

        var xSubset = x.Take(n).ToList();
        var ySubset = y.Take(n).ToList();

        var meanX = xSubset.Average();
        var meanY = ySubset.Average();

        decimal covXY = 0, varX = 0, varY = 0;
        for (int i = 0; i < n; i++)
        {
            var dx = xSubset[i] - meanX;
            var dy = ySubset[i] - meanY;
            covXY += dx * dy;
            varX += dx * dx;
            varY += dy * dy;
        }

        if (varX == 0 || varY == 0) return 0;
        return covXY / ((decimal)Math.Sqrt((double)(varX * varY)));
    }
}
