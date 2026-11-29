using FluentAssertions;
using InvestmentApp.Application.Common.Interfaces;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Domain.Entities;
using InvestmentApp.Infrastructure.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace InvestmentApp.Infrastructure.Tests.Services;

/// <summary>FIFO #25 PR-A: job giá lấy thêm giá cho mã của quy tắc và kế hoạch, rồi chạy cảnh báo; lỗi của phần cảnh báo không làm hỏng job.</summary>
public class PriceSnapshotJobAlertsTests
{
    private readonly Mock<ITradeRepository> _trades = new();
    private readonly Mock<IStockPriceRepository> _priceRepo = new();
    private readonly Mock<IMarketIndexRepository> _indexRepo = new();
    private readonly Mock<IMarketDataProvider> _market = new();
    private readonly Mock<IStopLossTargetRepository> _sl = new();
    private readonly Mock<ICorporateActionRepository> _actions = new();
    private readonly Mock<ISignalSeriesWarmup> _warmup = new();
    private readonly Mock<IAlertRuleRepository> _alertRules = new();
    private readonly Mock<ITradePlanRepository> _plans = new();
    private readonly Mock<IAlertRuleRunner> _runner = new();
    private List<string> _fetched = new();

    public PriceSnapshotJobAlertsTests()
    {
        _actions.Setup(r => r.GetByPortfolioIdsAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<CorporateAction>());
        _warmup.Setup(w => w.WarmNextAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new SignalWarmupOutcome(0, "ok"));
        _sl.Setup(r => r.GetUntriggeredAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<StopLossTarget>());
        _market.Setup(m => m.GetIndexDataAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync((MarketIndexData?)null);
        _market.Setup(m => m.GetBatchPricesAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
            .Callback<IEnumerable<string>, CancellationToken>((s, _) => _fetched = s.ToList())
            .ReturnsAsync((IEnumerable<string> s, CancellationToken _) => s.ToDictionary(x => x, x => new StockPriceData { Symbol = x, Date = DateTime.UtcNow.Date, Open = 1, High = 1, Low = 1, Close = 1, Volume = 1 }));
        _alertRules.Setup(r => r.GetActiveAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<AlertRule>());
        _plans.Setup(r => r.GetOpenForPricesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<TradePlan>());
        _runner.Setup(r => r.RunAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new AlertRunSummary(0, 0, 0, 0));
        _trades.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<Trade>());
    }

    private PriceSnapshotJobService Sut(bool withAlerts = true, TimeSpan? alertTimeout = null)
        => new(_trades.Object, _priceRepo.Object, _indexRepo.Object, _market.Object, _sl.Object, _actions.Object, _warmup.Object,
            NullLogger<PriceSnapshotJobService>.Instance,
            alertRules: withAlerts ? _alertRules.Object : null, plans: withAlerts ? _plans.Object : null,
            alertRunner: withAlerts ? _runner.Object : null, alertTimeout: alertTimeout);

    private static Trade TradeOf(string symbol) => new("p1", symbol, TradeType.BUY, 100m, 50_000m, tradeDate: DateTime.UtcNow);
    private static AlertRule PriceRule(string symbol, string type = "PriceAlert") => new("u1", "r", type, "Above", 1m, "InApp", symbol: symbol);
    private static TradePlan PlanOf(string symbol) => new("u1", symbol, "Buy", 100m, 90m, 130m, 100, thesis: "Luận điểm mẫu đủ dài cho test job giá");

    // ---------- mã cần giá

    [Fact]
    public async Task prices_are_fetched_for_trade_symbols_active_price_rules_and_open_plans_without_duplicates()
    {
        _trades.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new[] { TradeOf("FPT"), TradeOf("fpt") });
        _alertRules.Setup(r => r.GetActiveAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new[] { PriceRule("HHV"), PriceRule("FPT") });
        var plan = PlanOf("VNM"); plan.MarkReady();
        _plans.Setup(r => r.GetOpenForPricesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new[] { plan, PlanOf("HHV") });

        var result = await Sut().RunAsync();

        _fetched.Should().BeEquivalentTo(new[] { "FPT", "HHV", "VNM" }, o => o.WithoutStrictOrdering());
        result.SymbolsFetched.Should().Be(3);
    }

    [Fact]
    public async Task a_rule_symbol_with_no_trades_anywhere_still_gets_its_price_fetched_and_stored()
    {
        _alertRules.Setup(r => r.GetActiveAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new[] { PriceRule("HHV") });

        var result = await Sut().RunAsync();

        result.PricesPersisted.Should().Be(1);
        _priceRepo.Verify(p => p.UpsertAsync(It.Is<StockPrice>(x => x.Symbol == "HHV"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task only_active_armed_price_alert_rules_add_symbols()
    {
        var off = PriceRule("OFF"); off.Update(isActive: false);
        var fired = PriceRule("FIRED"); fired.MarkTriggered();
        var gone = PriceRule("GONE"); gone.SoftDelete();
        var drawdown = new AlertRule("u1", "d", "DrawdownAlert", "Exceeds", 10m, "InApp", portfolioId: "p1", symbol: "DDSYM");
        _alertRules.Setup(r => r.GetActiveAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new[] { off, fired, gone, drawdown, PriceRule("OKSYM") });

        await Sut().RunAsync();

        _fetched.Should().BeEquivalentTo(new[] { "OKSYM" });
    }

    [Fact]
    public async Task blank_symbols_are_ignored()
    {
        _alertRules.Setup(r => r.GetActiveAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new[] { new AlertRule("u1", "r", "PriceAlert", "Above", 1m, "InApp", symbol: "  "), PriceRule("HHV") });

        await Sut().RunAsync();

        _fetched.Should().BeEquivalentTo(new[] { "HHV" });
    }

    [Fact]
    public async Task a_failure_reading_extra_symbols_does_not_lose_the_trade_symbols()
    {
        _trades.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new[] { TradeOf("FPT") });
        _alertRules.Setup(r => r.GetActiveAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("mongo"));

        var result = await Sut().RunAsync();

        _fetched.Should().BeEquivalentTo(new[] { "FPT" });
        result.PricesPersisted.Should().Be(1);
    }

    [Fact]
    public async Task without_the_alert_dependencies_only_trade_symbols_are_fetched_like_before()
    {
        _trades.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new[] { TradeOf("FPT") });

        await Sut(withAlerts: false).RunAsync();

        _fetched.Should().BeEquivalentTo(new[] { "FPT" });
        _runner.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task symbols_that_differ_only_by_case_across_trades_rules_and_plans_are_fetched_once()
    {
        // Các thực thể tự chuẩn hoá mã khi tạo; dữ liệu cũ trong kho thì chưa chắc: đặt thẳng giá trị chưa chuẩn hoá để thử đúng bước gom mã của job
        static T Raw<T>(T entity, string symbol) { typeof(T).GetProperty("Symbol")!.SetValue(entity, symbol); return entity; }
        _trades.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new[] { Raw(TradeOf("FPT"), "Fpt") });
        _alertRules.Setup(r => r.GetActiveAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new[] { Raw(PriceRule("FPT"), "fpt"), Raw(PriceRule("FPT"), " FPT ") });
        var plan = Raw(PlanOf("FPT"), "fPt"); plan.MarkReady();
        _plans.Setup(r => r.GetOpenForPricesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new[] { plan });

        var result = await Sut().RunAsync();

        _fetched.Should().HaveCount(1, "fpt, FPT và Fpt là cùng một mã");
        result.SymbolsFetched.Should().Be(1);
    }

    // ---------- chia lô và mã rác

    private readonly List<int> _batchSizes = new();

    private void TrackBatches()
        => _market.Setup(m => m.GetBatchPricesAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
            .Returns((IEnumerable<string> s, CancellationToken _) =>
            {
                var list = s.ToList();
                _batchSizes.Add(list.Count);
                return Task.FromResult(list.ToDictionary(x => x, x => new StockPriceData { Symbol = x, Date = DateTime.UtcNow.Date, Open = 1, High = 1, Low = 1, Close = 1, Volume = 1 }));
            });

    private static Trade[] Trades(int n) => Enumerable.Range(1, n).Select(i => TradeOf($"S{i:00}")).ToArray();

    [Theory]
    [InlineData(1, new[] { 1 })]
    [InlineData(10, new[] { 10 })]
    [InlineData(11, new[] { 10, 1 })]
    [InlineData(25, new[] { 10, 10, 5 })]
    public async Task prices_are_requested_in_batches_of_at_most_10_symbols(int count, int[] expected)
    {
        TrackBatches();
        _trades.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Trades(count));

        var result = await Sut().RunAsync();

        _batchSizes.Should().Equal(expected);
        result.SymbolsFetched.Should().Be(count);
        result.PricesPersisted.Should().Be(count, "mọi lô đều được lưu");
    }

    [Fact]
    public async Task one_junk_symbol_does_not_fail_the_batch_the_others_still_get_their_prices()
    {
        var calls = new List<string[]>();
        _market.Setup(m => m.GetBatchPricesAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
            .Returns((IEnumerable<string> s, CancellationToken _) =>
            {
                var list = s.ToArray(); calls.Add(list);
                if (list.Contains("@@JUNK")) throw new InvalidOperationException("mã không hợp lệ");
                return Task.FromResult(list.ToDictionary(x => x, x => new StockPriceData { Symbol = x, Date = DateTime.UtcNow.Date, Open = 1, High = 1, Low = 1, Close = 1, Volume = 1 }));
            });
        _trades.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new[] { TradeOf("FPT"), TradeOf("VNM") });
        _alertRules.Setup(r => r.GetActiveAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new[] { PriceRule("@@JUNK") });

        var result = await Sut().RunAsync();

        result.PricesPersisted.Should().Be(2, "FPT và VNM vẫn có giá");
        _priceRepo.Verify(p => p.UpsertAsync(It.Is<StockPrice>(x => x.Symbol == "FPT"), It.IsAny<CancellationToken>()), Times.Once);
        _priceRepo.Verify(p => p.UpsertAsync(It.Is<StockPrice>(x => x.Symbol == "VNM"), It.IsAny<CancellationToken>()), Times.Once);
        _priceRepo.Verify(p => p.UpsertAsync(It.Is<StockPrice>(x => x.Symbol == "@@JUNK"), It.IsAny<CancellationToken>()), Times.Never, "mã rác không có giá: quy tắc của nó sẽ báo no_price");
        _runner.Verify(r => r.RunAsync(It.IsAny<CancellationToken>()), Times.Once, "phần cảnh báo vẫn chạy");
    }

    [Fact]
    public async Task a_failing_batch_is_retried_symbol_by_symbol_so_only_the_junk_one_is_lost_within_a_full_batch_of_ten()
    {
        _market.Setup(m => m.GetBatchPricesAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
            .Returns((IEnumerable<string> s, CancellationToken _) =>
            {
                var list = s.ToArray();
                if (list.Contains("S03")) throw new InvalidOperationException("mã hỏng");
                return Task.FromResult(list.ToDictionary(x => x, x => new StockPriceData { Symbol = x, Date = DateTime.UtcNow.Date, Open = 1, High = 1, Low = 1, Close = 1, Volume = 1 }));
            });
        _trades.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Trades(10));

        var result = await Sut().RunAsync();

        result.PricesPersisted.Should().Be(9, "9 mã tốt trong cùng lô vẫn có giá");
    }

    [Fact]
    public async Task a_cancelled_request_during_the_price_fetch_is_not_swallowed_by_the_junk_fallback()
    {
        using var cts = new CancellationTokenSource();
        _market.Setup(m => m.GetBatchPricesAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
            .Returns((IEnumerable<string> _, CancellationToken ct) => { cts.Cancel(); ct.ThrowIfCancellationRequested(); return Task.FromResult(new Dictionary<string, StockPriceData>()); });
        _trades.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Trades(3));

        await FluentActions.Awaiting(() => Sut().RunAsync(cts.Token)).Should().ThrowAsync<OperationCanceledException>();
    }

    // ---------- chạy cảnh báo

    [Fact]
    public async Task the_alert_runner_runs_after_the_prices_are_stored_and_before_the_warmups()
    {
        _trades.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new[] { TradeOf("FPT") });
        var order = new List<string>();
        _priceRepo.Setup(p => p.UpsertAsync(It.IsAny<StockPrice>(), It.IsAny<CancellationToken>())).Callback(() => order.Add("stored")).Returns(Task.CompletedTask);
        _runner.Setup(r => r.RunAsync(It.IsAny<CancellationToken>())).Callback(() => order.Add("alerts")).ReturnsAsync(new AlertRunSummary(0, 0, 0, 0));
        _warmup.Setup(w => w.WarmNextAsync(It.IsAny<CancellationToken>())).Callback(() => order.Add("warmup")).ReturnsAsync(new SignalWarmupOutcome(0, "ok"));

        await Sut().RunAsync();

        order.Should().Equal("stored", "alerts", "warmup");
    }

    [Fact]
    public async Task the_alert_runner_runs_even_when_there_is_nothing_to_fetch()
    {
        await Sut().RunAsync();

        _runner.Verify(r => r.RunAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData(typeof(InvalidOperationException))]
    [InlineData(typeof(NullReferenceException))]
    [InlineData(typeof(TimeoutException))]
    public async Task any_alert_failure_leaves_the_prices_job_result_untouched(Type exceptionType)
    {
        _trades.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new[] { TradeOf("FPT") });
        _runner.Setup(r => r.RunAsync(It.IsAny<CancellationToken>())).ThrowsAsync((Exception)Activator.CreateInstance(exceptionType, "nổ")!);

        var result = await Sut().RunAsync();

        result.PricesPersisted.Should().Be(1);
        _warmup.Verify(w => w.WarmNextAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task an_alert_run_that_overruns_its_deadline_is_cut_off_without_failing_the_job()
    {
        _trades.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new[] { TradeOf("FPT") });
        CancellationToken seen = default;
        _runner.Setup(r => r.RunAsync(It.IsAny<CancellationToken>()))
            .Returns(async (CancellationToken ct) => { seen = ct; await Task.Delay(Timeout.Infinite, ct); return new AlertRunSummary(0, 0, 0, 0); });

        var result = await Sut(alertTimeout: TimeSpan.FromMilliseconds(50)).RunAsync();

        result.PricesPersisted.Should().Be(1);
        seen.IsCancellationRequested.Should().BeTrue();
    }

    [Fact]
    public async Task a_cancelled_request_still_surfaces_through_the_alert_step()
    {
        using var cts = new CancellationTokenSource();
        _runner.Setup(r => r.RunAsync(It.IsAny<CancellationToken>()))
            .Returns((CancellationToken ct) => { cts.Cancel(); ct.ThrowIfCancellationRequested(); return Task.FromResult(new AlertRunSummary(0, 0, 0, 0)); });

        await FluentActions.Awaiting(() => Sut().RunAsync(cts.Token)).Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public void the_default_alert_deadline_is_60_seconds()
        => PriceSnapshotJobService.DefaultAlertTimeout.Should().Be(TimeSpan.FromSeconds(60));

    [Fact]
    public void a_job_built_without_an_explicit_alert_timeout_uses_that_default()
    {
        var field = typeof(PriceSnapshotJobService).GetField("_alertTimeout", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;

        field.GetValue(Sut()).Should().Be(PriceSnapshotJobService.DefaultAlertTimeout);
        field.GetValue(Sut(alertTimeout: TimeSpan.FromSeconds(5))).Should().Be(TimeSpan.FromSeconds(5));
    }
}
