using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Index;
using InvestmentApp.Application.MarketData.Screener;
using Microsoft.Extensions.Logging;

namespace InvestmentApp.Infrastructure.Services.Screener;

/// <summary>
/// Bối cảnh VN-Index cho bộ sàng lọc: đọc nến ngày qua <see cref="IMarketDataProvider"/> (đường UDF đã được thăm dò thật, 744 nến, nến cuối cách 2 ngày) rồi để
/// <see cref="MarketContextEvaluator"/> quyết. Không đệm thêm: provider đã đệm chuỗi ngày (một lần gọi nguồn cho mỗi mã mỗi ngày, có nghỉ khi lỗi), nên mỗi lần lọc chỉ tốn phép tính.
/// Không bao giờ ném lỗi nguồn: lỗi hay thiếu dữ liệu thì trả "Chưa có dữ liệu VN-Index" (không mặc định "thuận").
/// </summary>
public class MarketContextService : IMarketContextService
{
    public const string IndexSymbol = "VNINDEX";
    private const int WindowDays = 400;

    private readonly IMarketDataProvider _provider;
    private readonly TimeProvider _time;
    private readonly ILogger<MarketContextService> _logger;

    public MarketContextService(IMarketDataProvider provider, TimeProvider time, ILogger<MarketContextService> logger)
    {
        _provider = provider;
        _time = time;
        _logger = logger;
    }

    public async Task<MarketContext> GetAsync(CancellationToken ct = default)
        => (await GetSnapshotAsync(ct)).Context;

    public async Task<MarketSnapshot> GetSnapshotAsync(CancellationToken ct = default)
    {
        var now = _time.GetUtcNow().UtcDateTime;
        List<StockPriceData> bars;
        try
        {
            bars = await _provider.GetHistoricalPricesAsync(IndexSymbol, now.AddDays(-WindowDays), now, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "VN-Index: không đọc được nến ngày, biểu ngữ bối cảnh báo chưa có dữ liệu");
            return new MarketSnapshot(MarketContext.Unavailable("error"), Array.Empty<StockPriceData>());
        }

        var context = MarketContextEvaluator.Evaluate(bars, now);
        if (context.UnavailableCode == "scale-out-of-range")
        {
            var raw = bars.OrderBy(b => b.Date).Last().Close;
            _logger.LogWarning(
                "VN-Index: đóng cửa {Raw} sau khi chia {Scale} nằm ngoài [{Min}, {Max}] điểm; hệ số của nguồn có thể đã đổi, bối cảnh bị đóng (chưa có dữ liệu)",
                raw, MarketContextEvaluator.ProviderPriceScale, MarketContextEvaluator.MinPlausibleIndexPoints, MarketContextEvaluator.MaxPlausibleIndexPoints);
        }
        else if (!context.Available)
        {
            _logger.LogInformation("VN-Index: bối cảnh không dùng được ({Code})", context.UnavailableCode);
        }
        var points = context.Available ? IndexBarScaling.ToPoints(bars) : null;
        var ordered = points?.GroupBy(b => b.Date.Date).Select(g => g.Last()).Where(b => b.Close > 0).OrderBy(b => b.Date).ToList();
        return new MarketSnapshot(context, (IReadOnlyList<StockPriceData>?)ordered ?? Array.Empty<StockPriceData>());
    }
}
