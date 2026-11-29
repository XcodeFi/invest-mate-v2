using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Flow;
using InvestmentApp.Infrastructure.Services.Screener;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace InvestmentApp.Infrastructure.Services.Flow;

/// <summary>Cấu hình mục <c>DailyFlow</c>. Công tắc tắt: biến môi trường <c>DailyFlow__Enabled=false</c>.</summary>
public class DailyFlowOptions
{
    public const string SectionName = "DailyFlow";

    public bool Enabled { get; set; } = true;

    /// <summary>Số mã làm mới tối đa mỗi lượt (job dòng tiền chạy theo giờ; vài mã mỗi lượt trải việc ra nhiều lượt sau 15:30).</summary>
    public int SymbolsPerRun { get; set; } = 8;

    /// <summary>Trần số GET tới nguồn mỗi ngày Việt Nam, cho mọi mã cộng lại. Làm mới hằng ngày 3 × 60 = 180 nằm trong trần.</summary>
    public int DailyCallCap { get; set; } = 200;

    /// <summary>Số mã theo dõi tối đa (VN30 + watchlist + vị thế mở).</summary>
    public int MaxTrackedSymbols { get; set; } = 60;

    /// <summary>Lần lấy đầu của một mã: kích thước trang, tối đa <see cref="BackfillMaxPages"/> trang mỗi nguồn (nguồn có ~250 phiên).</summary>
    public int BackfillPageSize { get; set; } = 150;
    public int BackfillMaxPages { get; set; } = 2;

    /// <summary>Làm mới hằng ngày: một trang cỡ này mỗi nguồn; chỉ lấy trang hai khi trang một không chạm tới ngày đã lưu (khoảng trống).</summary>
    public int RefreshPageSize { get; set; } = 30;

    /// <summary>Giờ Việt Nam từ đó mới làm mới (cùng mốc chụp sau đóng cửa của bộ sàng lọc, ADR-0022).</summary>
    public TimeOnly RefreshAfter { get; set; } = new(15, 30);
}

/// <summary>
/// Làm mới dòng tiền hằng ngày (ADR-0023). Chạy ở job riêng `/internal/jobs/daily-flow` (cập nhật 2026-11-29; lượt gọi ở cuối job giá vẫn còn nhưng không bao giờ làm việc), CHỈ sau 15:30 giờ Việt Nam; mỗi mã tối đa một lần mỗi ngày giao dịch.
/// Lần đầu của một mã: lấy ngược tối đa 2 trang mỗi nguồn. Các lần sau: một trang nhỏ mỗi nguồn rồi gộp theo ngày.
/// Mỗi GET đều trừ ngân sách ngày; hết ngân sách hoặc gặp lỗi nguồn là dừng lượt (không thử lại trong lượt, không đổi StartDate để đào sâu).
/// Một mã chỉ được ghi khi CẢ BA nguồn đều lấy xong (tất cả-hoặc-không), nên không bao giờ lưu nửa chừng.
/// </summary>
public class DailyFlowWarmup : IDailyFlowWarmup
{
    private readonly IDailyFlowSource _source;
    private readonly IDailyFlowStore _store;
    private readonly IFlowCallBudget _budget;
    private readonly IFlowTrackedSymbols _tracked;
    private readonly TimeProvider _time;
    private readonly DailyFlowOptions _options;
    private readonly ILogger<DailyFlowWarmup> _logger;

    public DailyFlowWarmup(IDailyFlowSource source, IDailyFlowStore store, IFlowCallBudget budget, IFlowTrackedSymbols tracked,
        TimeProvider time, IOptions<DailyFlowOptions> options, ILogger<DailyFlowWarmup> logger)
    {
        _source = source;
        _store = store;
        _budget = budget;
        _tracked = tracked;
        _time = time;
        _options = options.Value;
        _logger = logger;
    }

    private sealed class StopRun(string note) : Exception(note) { }

    public async Task<DailyFlowWarmupOutcome> RunAsync(CancellationToken ct = default)
    {
        if (!_options.Enabled || _options.SymbolsPerRun <= 0) return new DailyFlowWarmupOutcome(0, 0, "disabled");

        var now = _time.GetUtcNow();
        if (ScreenerSession.IsTradingDayBeforeClose(now, _options.RefreshAfter))
            return new DailyFlowWarmupOutcome(0, 0, "before-close");

        // Nguồn chưa có địa chỉ gốc thì không có gì để làm: dừng TRƯỚC khi đọc mã theo dõi hay kho, và không đụng tới ngân sách.
        if (!_source.IsConfigured)
        {
            _logger.LogWarning("Daily flow warm-up: the CafeF source has no base address (see the startup log line); nothing was fetched");
            return new DailyFlowWarmupOutcome(0, 0, "not-configured");
        }

        // Mã không hợp lệ với nguồn (ví dụ watchlist có mã 2 ký tự) bị bỏ qua, không được làm dừng cả lượt.
        var symbols = (await _tracked.GetAsync(_options.MaxTrackedSymbols, ct)).Where(CafefDailyFlowSource.IsValidSymbol).ToList();
        var refreshedAt = await _store.GetRefreshedAtAsync(symbols, ct);
        var threshold = ScreenerSession.LastCloseAtOrBefore(now, _options.RefreshAfter);

        var due = symbols
            .Select((s, i) => (Symbol: s, Index: i, At: refreshedAt.TryGetValue(s, out var at) ? (DateTime?)at : null))
            .Where(c => c.At == null || new DateTimeOffset(DateTime.SpecifyKind(c.At.Value, DateTimeKind.Utc)) < threshold)
            .OrderBy(c => c.At.HasValue)                 // chưa có bản lưu trước
            .ThenBy(c => c.At ?? DateTime.MinValue)      // rồi cũ nhất
            .ThenBy(c => c.Index)
            .Select(c => c.Symbol)
            .ToList();

        var done = 0;
        var calls = 0;
        foreach (var symbol in due)
        {
            if (done >= _options.SymbolsPerRun) break;
            try
            {
                calls += await RefreshOneAsync(symbol, now, ct);
                done++;
            }
            catch (StopRun stop)
            {
                _logger.LogInformation("Daily flow warm-up stopped at {Symbol}: {Note}", symbol, stop.Message);
                return new DailyFlowWarmupOutcome(done, calls, stop.Message);
            }
            catch (FlowSourceNotConfiguredException)
            {
                // Cấu hình địa chỉ gốc thiếu hoặc hỏng: dừng ngay (mã nào cũng sẽ thất bại như nhau), lý do cụ thể đã nằm ở dòng log khởi động.
                _logger.LogWarning("Daily flow warm-up: the CafeF source has no base address (see the startup log line); nothing was fetched");
                return new DailyFlowWarmupOutcome(done, calls, "not-configured");
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception ex) when (ex is HttpRequestException or FormatException or System.Text.Json.JsonException
                                          or TaskCanceledException or InvalidOperationException)
            {
                // Nguồn chết hay đổi dạng: dừng lượt, ghi cảnh báo, không ném (job giá không được hỏng vì việc này).
                _logger.LogWarning(ex, "Daily flow warm-up: source failed at {Symbol}; stopping this run", symbol);
                return new DailyFlowWarmupOutcome(done, calls, "source-failed");
            }
        }

        return new DailyFlowWarmupOutcome(done, calls, due.Count == 0 ? "all-fresh" : "ok");
    }

    private async Task<int> RefreshOneAsync(string symbol, DateTimeOffset now, CancellationToken ct)
    {
        var existing = await _store.GetAsync(symbol, ct);
        var latestStored = existing?.DataAsOf;
        var calls = 0;

        async Task<List<T>> Pull<T>(Func<int, int, Task<FlowPage<T>>> get, Func<T, DateTime> date)
        {
            var rows = new List<T>();
            var size = latestStored == null ? _options.BackfillPageSize : _options.RefreshPageSize;
            var maxPages = latestStored == null ? _options.BackfillMaxPages : 2;
            for (var page = 1; page <= maxPages; page++)
            {
                if (!await _budget.TryConsumeAsync(VnDay(now), _options.DailyCallCap, ct)) throw new StopRun("budget-exhausted");
                calls++;
                var result = await get(page, size);
                rows.AddRange(result.Rows);

                var covered = (page - 1) * size + result.Rows.Count >= result.TotalCount;
                if (covered || result.Rows.Count == 0) break;
                // Làm mới: trang một đã chạm tới ngày đã lưu thì đủ (không có khoảng trống); backfill: lấy hết các trang cho phép.
                if (latestStored != null && result.Rows.Min(date) <= latestStored.Value) break;
            }
            return rows;
        }

        var foreign = await Pull(
            (p, n) => _source.GetForeignPageAsync(symbol, p, n, ct), r => r.Date);
        var prop = await Pull(
            (p, n) => _source.GetProprietaryPageAsync(symbol, p, n, ct), r => r.Date);
        var market = await Pull(
            (p, n) => _source.GetMarketDayPageAsync(symbol, p, n, ct), r => r.Date);

        var incoming = DailyFlowMerger.Join(foreign, prop, market);
        var merged = DailyFlowMerger.MergeInto(existing?.Bars ?? Array.Empty<DailyFlowBar>(), incoming, Repositories.DailyFlowStore.MaxBars);
        await _store.SaveAsync(new DailyFlowSeries(symbol, now.UtcDateTime, merged), ct);
        return calls;
    }

    private static DateTime VnDay(DateTimeOffset now) => now.ToOffset(ScreenerSession.VietnamOffset).Date;
}
