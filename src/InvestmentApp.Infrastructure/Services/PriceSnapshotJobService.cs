using InvestmentApp.Application.Common;
using InvestmentApp.Application.Common.Interfaces;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace InvestmentApp.Infrastructure.Services;

public class PriceSnapshotJobService : IPriceSnapshotJobService
{
    private readonly ITradeRepository _tradeRepo;
    private readonly IStockPriceRepository _priceRepo;
    private readonly IMarketIndexRepository _indexRepo;
    private readonly IMarketDataProvider _marketData;
    private readonly IStopLossTargetRepository _slRepo;
    private readonly ICorporateActionRepository _corporateActionRepo;
    private readonly ISignalSeriesWarmup _warmup;
    private readonly IDailyFlowWarmup? _flowWarmup;
    private readonly TimeSpan _flowTimeout;
    private readonly IAlertRuleRepository? _alertRules;
    private readonly ITradePlanRepository? _plans;
    private readonly IAlertRuleRunner? _alertRunner;
    private readonly TimeSpan _alertTimeout;
    private readonly ILogger<PriceSnapshotJobService> _logger;
    private readonly TimeSpan _warmupTimeout;

    /// <summary>Hạn của lượt lấy trước chuỗi giá: quá hạn thì bị cắt, job giá không bao giờ chờ nó lâu hơn.</summary>
    public static readonly TimeSpan DefaultWarmupTimeout = TimeSpan.FromSeconds(20);

    private static readonly string[] TrackedIndices = new[] { "VNINDEX", "VN30" };

    public PriceSnapshotJobService(
        ITradeRepository tradeRepo,
        IStockPriceRepository priceRepo,
        IMarketIndexRepository indexRepo,
        IMarketDataProvider marketData,
        IStopLossTargetRepository slRepo,
        ICorporateActionRepository corporateActionRepo,
        ISignalSeriesWarmup warmup,
        ILogger<PriceSnapshotJobService> logger,
        TimeSpan? warmupTimeout = null,
        IDailyFlowWarmup? flowWarmup = null,
        TimeSpan? flowTimeout = null,
        IAlertRuleRepository? alertRules = null,
        ITradePlanRepository? plans = null,
        IAlertRuleRunner? alertRunner = null,
        TimeSpan? alertTimeout = null)
    {
        _alertRules = alertRules;
        _plans = plans;
        _alertRunner = alertRunner;
        _alertTimeout = alertTimeout ?? DefaultAlertTimeout;
        _flowWarmup = flowWarmup;
        _flowTimeout = flowTimeout ?? DefaultFlowTimeout;
        _tradeRepo = tradeRepo;
        _priceRepo = priceRepo;
        _indexRepo = indexRepo;
        _marketData = marketData;
        _slRepo = slRepo;
        _corporateActionRepo = corporateActionRepo;
        _warmup = warmup;
        _logger = logger;
        _warmupTimeout = warmupTimeout ?? DefaultWarmupTimeout;
    }

    public async Task<PriceSnapshotJobResult> RunAsync(CancellationToken cancellationToken = default)
    {
        var result = await RunPricesAsync(cancellationToken);
        await RunAlertRulesAsync(cancellationToken);   // ngay sau khi giá đã lưu, kể cả khi không có mã nào để chụp (quy tắc có thể chỉ cần giá cũ để báo "chưa có giá mới")
        await RunWarmupAsync(cancellationToken);   // sau việc chính, kể cả khi không có mã nào để chụp giá
        await RunFlowWarmupAsync(cancellationToken);
        return result;
    }

    /// <summary>
    /// Lấy trước chuỗi giá đã điều chỉnh của rổ VN30 (tối đa một mã mỗi lượt). Cô lập hoàn toàn: hạn 20 giây, lỗi chỉ được ghi log,
    /// kết quả của job giá không phụ thuộc vào nó. Chỉ huỷ từ chính request mới được ném tiếp.
    /// </summary>
    private async Task RunWarmupAsync(CancellationToken cancellationToken)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(_warmupTimeout);
        try
        {
            var outcome = await _warmup.WarmNextAsync(cts.Token);
            _logger.LogInformation("Signal warm-up: fetched {Fetched} ({Note})", outcome.Fetched, outcome.Note);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("Signal warm-up exceeded {Seconds}s and was cut off", _warmupTimeout.TotalSeconds);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Signal warm-up failed; the prices job result is unaffected");
        }
    }

    /// <summary>Hạn của lượt chạy cảnh báo: nhiều truy vấn Mongo tuần tự, quá hạn thì bị cắt, kết quả job giá không phụ thuộc vào nó.</summary>
    public static readonly TimeSpan DefaultAlertTimeout = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Đánh giá cảnh báo của mọi người dùng bằng giá vừa lưu. Cô lập như các lượt phụ khác: lỗi chỉ ghi log; chỉ huỷ từ chính request mới được ném tiếp.
    /// </summary>
    private async Task RunAlertRulesAsync(CancellationToken cancellationToken)
    {
        if (_alertRunner == null) return;
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(_alertTimeout);
        try
        {
            var summary = await _alertRunner.RunAsync(cts.Token);
            _logger.LogInformation("Alert rules: {Users} users, {Rules} rules checked, {Triggered} triggered, {Stale} with stale prices",
                summary.Users, summary.Rules, summary.Triggered, summary.Stale);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (OperationCanceledException) { _logger.LogWarning("Alert rules run exceeded {Seconds}s and was cut off", _alertTimeout.TotalSeconds); }
        catch (Exception ex) { _logger.LogWarning(ex, "Alert rules run failed; the prices job result is unaffected"); }
    }

    /// <summary>Mã cần giá: mã có giao dịch, mã của quy tắc giá đang bật và mã của kế hoạch đang chạy (chưa chắc đã có giao dịch).</summary>
    private async Task<List<string>> CollectSymbolsAsync(IEnumerable<Trade> allTrades, CancellationToken cancellationToken)
    {
        var symbols = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        void Add(string? symbol)
        {
            var s = symbol?.Trim();
            if (!string.IsNullOrEmpty(s)) symbols.TryAdd(s, s);
        }

        foreach (var t in allTrades) Add(t.Symbol);

        try
        {
            if (_alertRules != null)
                foreach (var r in await _alertRules.GetActiveAsync(cancellationToken))
                    if (r.IsActive && !r.IsDeleted && r.IsArmed && r.AlertType == "PriceAlert") Add(r.Symbol);
            if (_plans != null)
                foreach (var p in await _plans.GetOpenForPricesAsync(cancellationToken)) Add(p.Symbol);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            // Mã bổ sung chỉ là phần thêm: lỗi đọc chúng không được làm mất việc chụp giá của các mã có giao dịch
            _logger.LogWarning(ex, "Could not read alert-rule or plan symbols; fetching trade symbols only");
        }

        return symbols.Values.ToList();
    }

    /// <summary>Làm mới dòng tiền khối ngoại/tự doanh/thoả thuận (sau 15:30 giờ Việt Nam làm mới mọi mã đến hạn; trước 15:30 chỉ lấy ngược mã được yêu cầu, tự kiểm bên trong). Cô lập như lượt lấy trước chuỗi giá.</summary>
    private async Task RunFlowWarmupAsync(CancellationToken cancellationToken)
    {
        if (_flowWarmup == null) return;
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(_flowTimeout);
        try
        {
            var outcome = await _flowWarmup.RunAsync(cts.Token);
            _logger.LogInformation("Daily flow warm-up: {Symbols} symbols, {Calls} calls ({Note})", outcome.Symbols, outcome.Calls, outcome.Note);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (OperationCanceledException) { _logger.LogWarning("Daily flow warm-up exceeded {Seconds}s and was cut off", _flowTimeout.TotalSeconds); }
        catch (Exception ex) { _logger.LogWarning(ex, "Daily flow warm-up failed; the prices job result is unaffected"); }
    }

    /// <summary>Hạn của lượt làm mới dòng tiền (nhiều GET tuần tự tới nguồn ngoài).</summary>
    public static readonly TimeSpan DefaultFlowTimeout = TimeSpan.FromSeconds(120);

    private async Task<PriceSnapshotJobResult> RunPricesAsync(CancellationToken cancellationToken)
    {
        var allTrades = await _tradeRepo.GetAllAsync(cancellationToken);
        var symbols = await CollectSymbolsAsync(allTrades, cancellationToken);

        if (symbols.Count == 0)
        {
            _logger.LogDebug("No symbols found, skipping price snapshot");
            return PriceSnapshotJobResult.Empty;
        }

        _logger.LogInformation("Fetching prices for {Count} symbols: {Symbols}",
            symbols.Count, string.Join(", ", symbols.Take(10)));

        var prices = await FetchPricesAsync(symbols, cancellationToken);

        var pricesPersisted = 0;
        foreach (var (symbol, data) in prices)
        {
            var stockPrice = new StockPrice(
                symbol, data.Date,
                data.Open, data.High, data.Low, data.Close,
                data.Volume, "PriceSnapshotJob");
            await _priceRepo.UpsertAsync(stockPrice, cancellationToken);
            pricesPersisted++;
        }

        _logger.LogInformation("Persisted {Count} price snapshots", pricesPersisted);

        var indicesUpdated = await UpdateMarketIndicesAsync(cancellationToken);
        var (slTriggered, targetTriggered) = await CheckStopLossTriggersAsync(prices, cancellationToken);

        return new PriceSnapshotJobResult(
            SymbolsFetched: symbols.Count,
            PricesPersisted: pricesPersisted,
            IndicesUpdated: indicesUpdated,
            StopLossTriggered: slTriggered,
            TargetsTriggered: targetTriggered);
    }

    /// <summary>Số mã tối đa mỗi lần gọi lấy giá hàng loạt (nhà cung cấp gọi song song không giới hạn, nên chia lô ở đây).</summary>
    public const int PriceBatchSize = 10;

    /// <summary>
    /// Lấy giá theo lô <see cref="PriceBatchSize"/>. Một mã rác làm cả lô ném lỗi: lô đó được thử lại từng mã một để chỉ mã rác mất giá
    /// (quy tắc của nó sẽ báo no_price), các mã còn lại vẫn có giá. Chỉ huỷ từ chính request mới được ném tiếp.
    /// </summary>
    private async Task<Dictionary<string, StockPriceData>> FetchPricesAsync(List<string> symbols, CancellationToken cancellationToken)
    {
        var prices = new Dictionary<string, StockPriceData>();
        foreach (var batch in symbols.Chunk(PriceBatchSize))
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                foreach (var (symbol, data) in await _marketData.GetBatchPricesAsync(batch, cancellationToken)) prices[symbol] = data;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Price batch of {Count} symbols failed; retrying them one by one", batch.Length);
                foreach (var symbol in batch)
                {
                    try
                    {
                        foreach (var (key, data) in await _marketData.GetBatchPricesAsync(new[] { symbol }, cancellationToken)) prices[key] = data;
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
                    catch (Exception single) { _logger.LogWarning(single, "No price for symbol {Symbol}; skipped", symbol); }
                }
            }
        }
        return prices;
    }

    private async Task<int> UpdateMarketIndicesAsync(CancellationToken cancellationToken)
    {
        var updated = 0;
        foreach (var indexSymbol in TrackedIndices)
        {
            var indexData = await _marketData.GetIndexDataAsync(indexSymbol, cancellationToken);
            if (indexData == null) continue;

            var marketIndex = new MarketIndex(
                indexData.IndexSymbol, indexData.Date,
                indexData.PriorClose, indexData.High, indexData.Low, indexData.Close,
                indexData.Volume);
            await _indexRepo.UpsertAsync(marketIndex, cancellationToken);
            updated++;
        }
        return updated;
    }

    private async Task<(int StopLossTriggered, int TargetsTriggered)> CheckStopLossTriggersAsync(
        Dictionary<string, StockPriceData> prices,
        CancellationToken cancellationToken)
    {
        var untriggered = (await _slRepo.GetUntriggeredAsync(cancellationToken)).ToList();

        // Build case-insensitive lookup once
        var priceLookup = new Dictionary<string, StockPriceData>(prices, StringComparer.OrdinalIgnoreCase);

        // Ngưỡng lưu là giá tuyệt đối tại lúc đặt. Sau ngày GDKHQ giá thị trường đã bị
        // điều chỉnh, nên phải điều chỉnh ngưỡng tương ứng — không thì cắt lỗ bắn nhầm.
        var actionLookup = await BuildActionLookupAsync(untriggered, cancellationToken);

        var slCount = 0;
        var targetCount = 0;

        foreach (var slt in untriggered)
        {
            if (!priceLookup.TryGetValue(slt.Symbol, out var price)) continue;

            var currentPrice = price.Close;
            var triggered = false;

            IEnumerable<CorporateAction> actions =
                actionLookup.TryGetValue((slt.PortfolioId, slt.Symbol.ToUpperInvariant()), out var found)
                    ? found
                    : Array.Empty<CorporateAction>();

            var stopLossPrice = CorporateActionAdjuster.AdjustPrice(slt.StopLossPrice, slt.UpdatedAt, actions);
            var targetPrice = CorporateActionAdjuster.AdjustPrice(slt.TargetPrice, slt.UpdatedAt, actions);

            if (stopLossPrice > 0 && currentPrice <= stopLossPrice)
            {
                slt.TriggerStopLoss();
                slCount++;
                triggered = true;
                _logger.LogWarning("Stop-loss triggered for trade {TradeId} at {Price}", slt.TradeId, currentPrice);
            }
            else if (targetPrice > 0 && currentPrice >= targetPrice)
            {
                slt.TriggerTarget();
                targetCount++;
                triggered = true;
                _logger.LogInformation("Target price hit for trade {TradeId} at {Price}", slt.TradeId, currentPrice);
            }

            if (triggered)
                await _slRepo.UpdateAsync(slt, cancellationToken);
        }

        return (slCount, targetCount);
    }

    /// <summary>Sự kiện quyền theo (danh mục, mã) cho toàn bộ ngưỡng chưa kích hoạt — một truy vấn duy nhất.</summary>
    private async Task<Dictionary<(string PortfolioId, string Symbol), List<CorporateAction>>> BuildActionLookupAsync(
        IReadOnlyCollection<StopLossTarget> targets, CancellationToken cancellationToken)
    {
        var portfolioIds = targets.Select(t => t.PortfolioId).Distinct().ToList();
        if (portfolioIds.Count == 0)
            return new Dictionary<(string, string), List<CorporateAction>>();

        var actions = await _corporateActionRepo.GetByPortfolioIdsAsync(portfolioIds, cancellationToken);

        return actions
            .GroupBy(a => (a.PortfolioId, a.Symbol.ToUpperInvariant()))
            .ToDictionary(g => g.Key, g => g.ToList());
    }
}
