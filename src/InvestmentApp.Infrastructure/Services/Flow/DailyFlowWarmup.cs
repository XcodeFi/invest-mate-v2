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

    /// <summary>
    /// Lấy ngược (lần đầu của một mã, hoặc chuỗi chưa có dấu "đã lấy đủ"): xin trang đầu cỡ này. Nguồn có thể lặng lẽ trả ÍT hơn (CafeF chặn GDKhoiNgoai và PriceHistory ở 30 dòng),
    /// khi đó cỡ thật là số dòng trang đầu trả về và các trang sau đi theo cỡ thật.
    /// </summary>
    public int BackfillPageSize { get; set; } = 150;

    /// <summary>Số dòng mong muốn mỗi nguồn khi lấy ngược (nguồn có ~250 phiên); số trang = ceil(mục tiêu / cỡ thật), chặn bởi <see cref="MaxPagesPerSource"/>.</summary>
    public int BackfillTargetRows { get; set; } = 260;

    /// <summary>Trần cứng số trang mỗi nguồn khi lấy ngược, để một nguồn trả cỡ trang quá nhỏ không đốt cả ngân sách.</summary>
    public int MaxPagesPerSource { get; set; } = 10;

    /// <summary>Số lần lấy ngược được BẮT ĐẦU tối đa mỗi lượt (mỗi lần khoảng 20 GET, tất cả-hoặc-không); làm mới thường vẫn tính theo <see cref="SymbolsPerRun"/>.</summary>
    public int BackfillSymbolsPerRun { get; set; } = 4;

    /// <summary>Ước lượng số GET của một lần lấy ngược: chỉ bắt đầu khi ngân sách còn lại trong ngày không ít hơn con số này.</summary>
    public int BackfillCallEstimate { get; set; } = 20;

    /// <summary>
    /// Job có hạn 120 giây nên một lượt không được BẮT ĐẦU mã mới (lấy ngược hay làm mới) khi đã chạy từ chừng này giây trở lên; mã đang làm dở vẫn làm xong.
    /// </summary>
    public int BackfillStartDeadlineSeconds { get; set; } = 75;

    /// <summary>Làm mới hằng ngày: một trang cỡ này mỗi nguồn; chỉ lấy trang hai khi trang một không chạm tới ngày đã lưu (khoảng trống).</summary>
    public int RefreshPageSize { get; set; } = 30;

    /// <summary>Giờ Việt Nam từ đó mới làm mới (cùng mốc chụp sau đóng cửa của bộ sàng lọc, ADR-0022).</summary>
    public TimeOnly RefreshAfter { get; set; } = new(15, 30);
}

/// <summary>
/// Làm mới dòng tiền hằng ngày (ADR-0023). Chạy ở job riêng `/internal/jobs/daily-flow` (cập nhật 2026-11-29; lượt gọi ở cuối job giá vẫn còn nhưng không bao giờ làm việc), CHỈ sau 15:30 giờ Việt Nam; mỗi mã tối đa một lần mỗi ngày giao dịch.
/// Lần đầu của một mã (hoặc chuỗi chưa có dấu "đã lấy đủ"): lấy ngược theo cỡ trang thật của nguồn, tối đa 10 trang mỗi nguồn. Các lần sau: một trang nhỏ mỗi nguồn rồi gộp theo ngày.
/// Mỗi GET đều trừ ngân sách ngày; hết ngân sách hoặc gặp lỗi nguồn là dừng lượt (không thử lại trong lượt, không đổi StartDate để đào sâu).
/// Một mã chỉ được ghi khi CẢ BA nguồn đều lấy xong (tất cả-hoặc-không), nên không bao giờ lưu nửa chừng.
/// </summary>
public class DailyFlowWarmup : IDailyFlowWarmup
{
    /// <summary>
    /// Phiên bản "đã lấy đủ lịch sử" ghi cùng chuỗi: 2 = mọi nguồn đã phủ hết min(TotalCount, mục tiêu); 1 = MỘT PHẦN (trần số trang chạm trước khi phủ hết);
    /// 0 hoặc thiếu = chưa từng lấy ngược. 0 đến hạn ngay như mã chưa từng lưu; 1 đến hạn theo luật thường (mỗi ngày giao dịch một lần) nhưng vẫn lấy ngược trang đầy đủ,
    /// nên một nguồn bị chặn dai dẳng tốn nhiều nhất một lần lấy ngược mỗi ngày, không bao giờ thành vòng lặp.
    /// </summary>
    public const int CurrentBackfillVersion = 2;
    public const int PartialBackfillVersion = 1;

    private readonly IDailyFlowSource _source;
    private readonly IDailyFlowStore _store;
    private readonly IFlowCallBudget _budget;
    private readonly IFlowTrackedSymbols _tracked;
    private readonly IFlowFailureMarks _marks;
    private readonly TimeProvider _time;
    private readonly DailyFlowOptions _options;
    private readonly ILogger<DailyFlowWarmup> _logger;

    public DailyFlowWarmup(IDailyFlowSource source, IDailyFlowStore store, IFlowCallBudget budget, IFlowTrackedSymbols tracked, IFlowFailureMarks marks,
        TimeProvider time, IOptions<DailyFlowOptions> options, ILogger<DailyFlowWarmup> logger)
    {
        _source = source;
        _store = store;
        _budget = budget;
        _tracked = tracked;
        _marks = marks;
        _time = time;
        _options = options.Value;
        _logger = logger;
    }

    private sealed class StopRun(string note) : Exception(note) { }

    /// <summary>Số GET đã gửi trong lượt; đếm tại chỗ để một mã ném lỗi giữa chừng không làm mất số đã gửi.</summary>
    private sealed class Tally { public int Calls; }

    /// <summary>Sau chừng này mã lỗi LIÊN TIẾP thì dừng lượt (nguồn coi như chết); một mã lỗi đơn lẻ chỉ bị bỏ qua tới hết ngày.</summary>
    private const int MaxConsecutiveFailures = 2;

    public async Task<DailyFlowWarmupOutcome> RunAsync(CancellationToken ct = default)
    {
        if (!_options.Enabled || _options.SymbolsPerRun <= 0) return new DailyFlowWarmupOutcome(0, 0, "disabled");

        var now = _time.GetUtcNow();
        var beforeClose = ScreenerSession.IsTradingDayBeforeClose(now, _options.RefreshAfter);
        if (beforeClose && !_source.IsConfigured) return new DailyFlowWarmupOutcome(0, 0, "before-close");

        // Nguồn chưa có địa chỉ gốc thì không có gì để làm: dừng TRƯỚC khi đọc mã theo dõi hay kho, và không đụng tới ngân sách.
        if (!_source.IsConfigured)
        {
            _logger.LogWarning("Daily flow warm-up: the CafeF source has no base address (see the startup log line); nothing was fetched");
            return new DailyFlowWarmupOutcome(0, 0, "not-configured");
        }

        // Mã không hợp lệ với nguồn (ví dụ watchlist có mã 2 ký tự) bị bỏ qua, không được làm dừng cả lượt.
        var tracked = (await _tracked.GetAsync(_options.MaxTrackedSymbols, ct)).Where(t => CafefDailyFlowSource.IsValidSymbol(t.Symbol)).ToList();
        var symbols = tracked.Select(t => t.Symbol).ToList();
        var refreshedAt = await _store.GetRefreshedAtAsync(symbols, ct);
        var versions = await _store.GetBackfillVersionsAsync(symbols, ct);
        var threshold = ScreenerSession.LastCloseAtOrBefore(now, _options.RefreshAfter);
        var failedToday = await ReadFailedMarksAsync(VnDay(now), symbols, ct);

        // Chuỗi chưa có dấu "đã lấy đủ" (kể cả bản ghi cũ thiếu trường) được coi như CHƯA TỪNG LƯU: đến hạn ngay bất kể làm mới lúc nào, xếp cùng nhóm mã mới.
        var due = tracked
            .Select((t, i) =>
            {
                var version = versions.GetValueOrDefault(t.Symbol);
                return (Symbol: t.Symbol, Index: i, Tier: t.Tier, Requested: t.Requested, Version: version, Backfill: version < CurrentBackfillVersion,
                    At: version >= PartialBackfillVersion && refreshedAt.TryGetValue(t.Symbol, out var at) ? (DateTime?)at : null);
            })
            .Where(c => !failedToday.Contains(c.Symbol))            // mã đã lỗi nguồn hôm nay: bỏ qua tới hết ngày VN, ngày mai thử lại
            .Where(c => c.At == null || new DateTimeOffset(DateTime.SpecifyKind(c.At.Value, DateTimeKind.Utc)) < threshold)
            // Trước giờ đóng cửa chỉ lấy ngược mã ĐÃ YÊU CẦU mà CHƯA CÓ dữ liệu (phiên bản 0): người dùng đang chờ, và hàng của hôm nay sẽ bị bỏ (mới có nửa phiên).
            .Where(c => !beforeClose || (c.Version == 0 && c.Requested))
            .OrderBy(c => c.Requested && c.Version == 0 ? 0 : 1)   // mã được yêu cầu mà chưa có dữ liệu đứng ĐẦU
            .ThenBy(c => c.Tier)                                    // rồi theo tầng
            .ThenBy(c => c.At.HasValue)                             // rồi chưa có bản lưu (hoặc chưa lấy đủ) trước
            .ThenBy(c => c.At ?? DateTime.MinValue)                 // rồi cũ nhất
            .ThenBy(c => c.Index)
            .ToList();

        if (beforeClose && due.Count == 0) return new DailyFlowWarmupOutcome(0, 0, "before-close");

        var done = 0;
        var tally = new Tally();
        var consecutiveFailures = 0;
        var anyFailed = false;
        var backfillsStarted = 0;
        var budgetLow = false;
        var timeLow = false;
        foreach (var candidate in due)
        {
            if (done >= _options.SymbolsPerRun) break;
            // Hạn 120 giây của job: quá hạn bắt đầu thì không mở thêm mã nào (mã đang làm dở đã làm xong trước khi tới đây).
            if (_time.GetUtcNow() - now >= TimeSpan.FromSeconds(_options.BackfillStartDeadlineSeconds))
            {
                timeLow = true;
                break;
            }
            var symbol = candidate.Symbol;
            if (candidate.Backfill)
            {
                // Lấy ngược dài (~20 GET) và tất cả-hoặc-không: giới hạn số lần bắt đầu mỗi lượt, và chỉ bắt đầu khi ngân sách ngày còn đủ chỗ.
                if (backfillsStarted >= _options.BackfillSymbolsPerRun || budgetLow) continue;
                var used = await _budget.GetUsedAsync(VnDay(now), ct);
                if (_options.DailyCallCap - used < _options.BackfillCallEstimate)
                {
                    budgetLow = true;
                    _logger.LogInformation("Daily flow warm-up: not enough daily budget left for a backfill ({Used}/{Cap} used)", used, _options.DailyCallCap);
                    continue;
                }
                backfillsStarted++;
            }
            try
            {
                await RefreshOneAsync(symbol, now, candidate.Backfill, dropToday: beforeClose, tally, ct);
                done++;
                consecutiveFailures = 0;
            }
            catch (StopRun stop)
            {
                _logger.LogInformation("Daily flow warm-up stopped at {Symbol}: {Note}", symbol, stop.Message);
                return new DailyFlowWarmupOutcome(done, tally.Calls, stop.Message);
            }
            catch (FlowSourceNotConfiguredException)
            {
                // Cấu hình địa chỉ gốc thiếu hoặc hỏng: dừng ngay (mã nào cũng sẽ thất bại như nhau), lý do cụ thể đã nằm ở dòng log khởi động.
                _logger.LogWarning("Daily flow warm-up: the CafeF source has no base address (see the startup log line); nothing was fetched");
                return new DailyFlowWarmupOutcome(done, tally.Calls, "not-configured");
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception ex) when (ex is HttpRequestException or FormatException or System.Text.Json.JsonException
                                          or TaskCanceledException or InvalidOperationException)
            {
                // Một mã lỗi: đánh dấu tới hết ngày VN và đi tiếp mã kế (không để một mã hỏng chặn cả lượt). Hai mã lỗi liên tiếp thì nguồn coi như chết: dừng lượt.
                // Các GET đã gửi cho mã lỗi vẫn tính vào ngân sách (đã trừ lúc gửi) và vào số báo cáo (tally).
                anyFailed = true;
                consecutiveFailures++;
                _logger.LogWarning(ex, "Daily flow warm-up: source failed at {Symbol} ({Consecutive} in a row)", symbol, consecutiveFailures);
                await MarkFailedAsync(VnDay(now), symbol, ct);
                if (consecutiveFailures >= MaxConsecutiveFailures)
                    return new DailyFlowWarmupOutcome(done, tally.Calls, "source-failed");
            }
        }

        var note = done == 0 && anyFailed ? "source-failed"
            : done == 0 && budgetLow ? "budget-low"
            : done == 0 && timeLow ? "time-low"
            : due.Count == 0 ? "all-fresh" : "ok";
        return new DailyFlowWarmupOutcome(done, tally.Calls, note);
    }

    /// <summary>Đọc các mã đã đánh dấu lỗi hôm nay trong MỘT lần. Kho đánh dấu hỏng thì coi như không có dấu (không chặn lượt).</summary>
    private async Task<IReadOnlySet<string>> ReadFailedMarksAsync(DateTime vnDay, IReadOnlyCollection<string> symbols, CancellationToken ct)
    {
        try { return await _marks.GetFailedAsync(vnDay, symbols, ct); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Daily flow warm-up: could not read the failure marks; continuing without them");
            return new HashSet<string>(StringComparer.Ordinal);
        }
    }

    private async Task MarkFailedAsync(DateTime vnDay, string symbol, CancellationToken ct)
    {
        try { await _marks.MarkFailedAsync(vnDay, symbol, ct); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex) { _logger.LogWarning(ex, "Daily flow warm-up: could not write the failure mark for {Symbol}", symbol); }
    }

    private async Task RefreshOneAsync(string symbol, DateTimeOffset now, bool backfill, bool dropToday, Tally tally, CancellationToken ct)
    {
        var existing = await _store.GetAsync(symbol, ct);
        var latestStored = existing?.DataAsOf;

        // Lấy ngược: một nguồn chỉ tính là "đủ" khi số dòng nhận được phủ hết min(TotalCount, mục tiêu); trần số trang chạm trước thì là một phần.
        string? partial = null;

        async Task<List<T>> Pull<T>(Func<int, int, Task<FlowPage<T>>> get, Func<T, DateTime> date)
        {
            var rows = new List<T>();
            var total = 0;
            var size = backfill ? _options.BackfillPageSize : _options.RefreshPageSize;
            var maxPages = backfill ? _options.MaxPagesPerSource : 2;
            for (var page = 1; page <= maxPages; page++)
            {
                if (!await _budget.TryConsumeAsync(VnDay(now), _options.DailyCallCap, ct)) throw new StopRun("budget-exhausted");
                tally.Calls++;
                var result = await get(page, size);
                rows.AddRange(result.Rows);
                total = result.TotalCount;

                if (backfill && page == 1)
                {
                    // Nguồn có thể lặng lẽ chặn cỡ trang (trả ít dòng hơn xin mà TotalCount còn nhiều hơn): phát hiện ở TRANG MỘT, từ đó đi theo cỡ thật.
                    if (result.Rows.Count > 0 && result.Rows.Count < size && result.Rows.Count < result.TotalCount) size = result.Rows.Count;
                    maxPages = Math.Min(_options.MaxPagesPerSource, (int)Math.Ceiling(_options.BackfillTargetRows / (double)size));
                }

                var covered = (page - 1) * size + result.Rows.Count >= result.TotalCount;
                if (covered || result.Rows.Count == 0) break;
                // Làm mới: trang một đã chạm tới ngày đã lưu thì đủ (không có khoảng trống); lấy ngược: đi hết số trang tính được.
                if (!backfill && latestStored != null && result.Rows.Min(date) <= latestStored.Value) break;
            }
            if (backfill)
            {
                var target = Math.Min(total, _options.BackfillTargetRows);
                if (rows.Count < target) partial ??= $"{rows.Count}/{target}";
            }
            return rows;
        }

        var foreign = await Pull(
            (p, n) => _source.GetForeignPageAsync(symbol, p, n, ct), r => r.Date);
        var prop = await Pull(
            (p, n) => _source.GetProprietaryPageAsync(symbol, p, n, ct), r => r.Date);
        var market = await Pull(
            (p, n) => _source.GetMarketDayPageAsync(symbol, p, n, ct), r => r.Date);

        if (partial != null)
            _logger.LogWarning("partial backfill {Symbol}: {Coverage}", symbol, partial);

        var incoming = DailyFlowMerger.Join(foreign, prop, market);
        // Trước giờ đóng cửa hàng của hôm nay (giờ VN) mới có nửa phiên: bỏ đi, lượt sau 15:30 sẽ thêm vào bằng làm mới thường.
        if (dropToday) incoming = incoming.Where(b => b.Date.Date < VnDay(now)).ToList();
        var merged = DailyFlowMerger.MergeInto(existing?.Bars ?? Array.Empty<DailyFlowBar>(), incoming, Repositories.DailyFlowStore.MaxBars);
        await _store.SaveAsync(new DailyFlowSeries(symbol, now.UtcDateTime, merged)
        {
            BackfillVersion = backfill ? (partial == null ? CurrentBackfillVersion : PartialBackfillVersion) : existing?.BackfillVersion ?? CurrentBackfillVersion
        }, ct);
    }

    private static DateTime VnDay(DateTimeOffset now) => now.ToOffset(ScreenerSession.VietnamOffset).Date;
}
