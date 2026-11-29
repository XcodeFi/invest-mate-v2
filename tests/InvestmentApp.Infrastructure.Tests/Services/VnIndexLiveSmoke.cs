using InvestmentApp.Infrastructure.Services.Hmoney;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace InvestmentApp.Infrastructure.Tests.Services;

/// <summary>
/// Thăm dò thật, CHỈ chạy khi đặt VNINDEX_LIVE=1 (mặc định bỏ qua để bộ test không phụ thuộc mạng). Chỉ đọc: MỘT lần GET trơn qua đúng đường mã sản phẩm dùng
/// (<c>HmoneyMarketDataProvider.GetHistoricalPricesAsync("VNINDEX")</c>), không thêm header, không lưu gì. In ra số nến, ngày đầu/cuối, tuổi nến cuối, nến có đủ OHLC hay chỉ giá đóng,
/// và có điều chỉnh hay không. Chạy: <c>VNINDEX_LIVE=1 dotnet test tests/InvestmentApp.Infrastructure.Tests --filter VnIndexLiveSmoke</c>.
/// Ngưỡng dùng được (FIFO #26): đóng cửa ≥ 55 nến VÀ nến cuối không quá 4 ngày lịch.
/// </summary>
public class VnIndexLiveSmoke
{
    private sealed class RecordingHandler : DelegatingHandler
    {
        public List<string> Calls { get; } = new();

        public RecordingHandler() : base(new HttpClientHandler()) { }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var response = await base.SendAsync(request, ct);
            // chỉ máy chủ + đường dẫn + mã trạng thái; không in chuỗi truy vấn
            Calls.Add($"{request.Method} {request.RequestUri!.Host}{request.RequestUri.AbsolutePath} -> {(int)response.StatusCode}");
            return response;
        }
    }

    [Fact]
    public async Task live_vnindex_daily_history_shape()
    {
        if (Environment.GetEnvironmentVariable("VNINDEX_LIVE") != "1") return;

        var handler = new RecordingHandler();
        var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(30) };
        var provider = new HmoneyMarketDataProvider(
            http, new MemoryCache(new MemoryCacheOptions()), NullLogger<HmoneyMarketDataProvider>.Instance,
            Options.Create(new MarketDataProviderOptions()));

        var now = DateTime.UtcNow;
        var bars = await provider.GetHistoricalPricesAsync("VNINDEX", now.AddYears(-3), now);

        Console.WriteLine("LIVE calls: " + string.Join(" | ", handler.Calls));
        Console.WriteLine($"LIVE bars={bars.Count}");
        if (bars.Count == 0) return;

        var ordered = bars.OrderBy(b => b.Date).ToList();
        var last = ordered[^1];
        var ageDays = (now.Date - last.Date.Date).Days;
        var flat = ordered.Count(b => b.Open == b.High && b.High == b.Low && b.Low == b.Close);
        Console.WriteLine($"LIVE first={ordered[0].Date:yyyy-MM-dd} last={last.Date:yyyy-MM-dd} ageDays={ageDays} sorted={bars.SequenceEqual(ordered)}");
        Console.WriteLine($"LIVE adjusted={ordered.Count(b => b.IsAdjusted)}/{ordered.Count} flatOhlc={flat}/{ordered.Count} zeroVolume={ordered.Count(b => b.Volume == 0)}");
        Console.WriteLine($"LIVE lastBar O={last.Open} H={last.High} L={last.Low} C={last.Close} V={last.Volume}");
        Console.WriteLine($"LIVE closeRange min={ordered.Min(b => b.Close)} max={ordered.Max(b => b.Close)}");
        Console.WriteLine($"LIVE usable={(ordered.Count >= 55 && ageDays <= 4)} (>=55 bars and last bar <=4 days)");
    }
}
