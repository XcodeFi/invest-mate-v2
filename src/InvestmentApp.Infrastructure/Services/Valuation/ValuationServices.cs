using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Valuation;
using InvestmentApp.Infrastructure.Services.Hmoney;
using Microsoft.Extensions.Logging;
using System.Text.RegularExpressions;

namespace InvestmentApp.Infrastructure.Services.Valuation;

/// <summary>Nguồn LNST/doanh thu theo quý của 24hmoney: một GET trơn (view=2, theo quý), cùng họ API và cùng dạng yêu cầu với các nguồn 24hmoney khác, không thêm header.</summary>
public class HmoneyIncomeHistorySource : IIncomeHistorySource
{
    private static readonly Regex SymbolPattern = new("^[A-Z0-9]{1,12}$", RegexOptions.Compiled);
    private readonly HttpClient _http;

    public HmoneyIncomeHistorySource(HttpClient http) => _http = http;

    public static string BuildPath(string symbol)
    {
        var s = (symbol ?? "").Trim().ToUpperInvariant();
        if (!SymbolPattern.IsMatch(s)) throw new ArgumentException("Mã không hợp lệ", nameof(symbol));
        return $"/v1/ios/company/financial-report?symbol={s}&view=2&period=2&expanded=false&{HmoneyMarketDataProvider.CommonParams}";
    }

    public async Task<IncomeHistory> FetchAsync(string symbol, CancellationToken ct = default)
    {
        using var response = await _http.GetAsync(BuildPath(symbol), ct);
        response.EnsureSuccessStatusCode();
        return IncomeReportParser.ParseReport(await response.Content.ReadAsStringAsync(ct));
    }
}

/// <summary>
/// Dựng bức tranh đắt/rẻ cho MỘT mã: so ngành từ kho sàng lọc đang có trong bộ nhớ (không thêm lệnh gọi) và tăng trưởng từ số liệu quý
/// đã lưu bền. Chỉ gọi nguồn cho đúng mã này, chỉ khi <see cref="IncomeRefreshPolicy"/> cho phép; nguồn lỗi thì phục vụ bản lưu (nếu có).
/// </summary>
public class ValuationPictureService : IValuationPictureService
{
    private readonly IMarketScreenerService _screener;
    private readonly IIncomeHistorySource _source;
    private readonly ISymbolIncomeStore _store;
    private readonly TimeProvider _time;
    private readonly ILogger<ValuationPictureService> _logger;

    public ValuationPictureService(IMarketScreenerService screener, IIncomeHistorySource source, ISymbolIncomeStore store, TimeProvider time,
        ILogger<ValuationPictureService> logger)
    {
        _screener = screener;
        _source = source;
        _store = store;
        _time = time;
        _logger = logger;
    }

    public async Task<ValuationPicture?> GetAsync(string symbol, CancellationToken ct = default)
    {
        var sym = (symbol ?? "").Trim().ToUpperInvariant();
        if (sym.Length == 0) return null;

        var snapshot = await _screener.GetSnapshotAsync(ct);
        var industry = snapshot.UnavailableReason == null
            ? IndustryComparer.Compare(sym, snapshot.Rows)
            : new IndustryComparison { HasGroup = false };
        var inUniverse = snapshot.Rows.Any(r => string.Equals(r.Symbol, sym, StringComparison.OrdinalIgnoreCase));

        var income = await EnsureIncomeAsync(sym, ct);
        if (!inUniverse && income == null) return null;

        var growth = income == null ? new IncomeGrowthResult() : IncomeGrowth.Compute(income.Quarters);
        var picture = ValuationSummary.Build(sym, industry, growth, income?.FetchedAtUtc, income?.RevenueLabel);
        if (income == null) picture.Notes.Add("Chưa lấy được số liệu LNST và doanh thu theo quý.");
        if (snapshot.UnavailableReason != null) picture.Notes.Add("Kho dữ liệu sàng lọc chưa có: " + snapshot.UnavailableReason + ".");
        return picture;
    }

    private async Task<CachedIncome?> EnsureIncomeAsync(string sym, CancellationToken ct)
    {
        CachedIncome? cached = null;
        try { cached = await _store.GetAsync(sym, ct); }
        catch (Exception ex) when (!(ex is OperationCanceledException && ct.IsCancellationRequested))
        { _logger.LogWarning(ex, "Valuation: không đọc được số liệu quý đã lưu của {Symbol}", sym); }

        var now = _time.GetUtcNow().UtcDateTime;
        int? latest = cached is { Quarters.Count: > 0 } ? cached.Quarters.Max(q => q.Index) : null;
        if (!IncomeRefreshPolicy.ShouldRefresh(latest, cached?.CheckedAtUtc, now)) return cached;

        try
        {
            var history = await _source.FetchAsync(sym, ct);
            if (history.Quarters.Count == 0) throw new FormatException("Nguồn không trả quý nào");
            var fresh = new CachedIncome(sym, now, now, history.Quarters, history.RevenueLabel);
            await TrySaveAsync(fresh, ct);
            return fresh;
        }
        catch (Exception ex) when (ex is HttpRequestException or FormatException or System.Text.Json.JsonException
                                      or TaskCanceledException or InvalidOperationException or ArgumentException)
        {
            _logger.LogWarning(ex, "Valuation: lấy số liệu quý của {Symbol} lỗi, dùng bản đã lưu nếu có", sym);
            if (cached != null)
                // Lỗi: thử lại sau ~1 ngày, không phải ở mỗi lần xem.
                await TrySaveAsync(cached with { CheckedAtUtc = now.AddDays(-(IncomeRefreshPolicy.CheckEveryDays - 1)) }, ct);
            return cached;
        }
    }

    private async Task TrySaveAsync(CachedIncome income, CancellationToken ct)
    {
        try { await _store.SaveAsync(income, ct); }
        catch (Exception ex) when (!(ex is OperationCanceledException && ct.IsCancellationRequested))
        { _logger.LogWarning(ex, "Valuation: không ghi được số liệu quý của {Symbol}", income.Symbol); }
    }
}
