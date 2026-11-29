using InvestmentApp.Application.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace InvestmentApp.Infrastructure.Services.ProviderHealth;

/// <summary>Ngưỡng cảnh báo lệch hợp đồng. Giá trị cấu hình bị KẸP: cấu hình sai (0, âm, quá lớn) không được tắt cảnh báo trong im lặng.</summary>
public class ProviderHealthOptions
{
    public const int MinSymbols = 2, MaxSymbols = 50, MinHours = 1, MaxHours = 48;

    /// <summary>Số mã phân biệt cùng hỏng kiểu lệch hợp đồng ở MỘT khối thì mới bắn (mặc định 3).</summary>
    public int DriftDistinctSymbols { get; set; } = 3;

    /// <summary>Cửa sổ trượt tính bằng giờ (mặc định 6).</summary>
    public int WindowHours { get; set; } = 6;

    public int EffectiveDistinctSymbols => Math.Clamp(DriftDistinctSymbols, MinSymbols, MaxSymbols);

    public TimeSpan EffectiveWindow => TimeSpan.FromHours(Math.Clamp(WindowHours, MinHours, MaxHours));
}

/// <summary>
/// Bộ đếm sức khoẻ provider (ADR-0027), đăng ký SINGLETON. Giữ, theo từng khối, các mã phân biệt đã hỏng kiểu <see cref="SectionFailure.ContractDrift"/> kèm thời điểm thấy gần nhất
/// trong <see cref="IMemoryCache"/> (hết hạn theo cửa sổ nên không phình bộ nhớ; chỉ giữ mã, không giữ payload). Đồng hồ là <see cref="TimeProvider"/> để test được cửa sổ.
/// </summary>
public sealed class ProviderHealthTracker : IProviderHealthTracker
{
    private const string Title = "Lệch hợp đồng 24hmoney";

    private sealed class SectionState
    {
        public readonly object Gate = new();
        public readonly Dictionary<string, DateTimeOffset> SeenAt = new(StringComparer.Ordinal);
        public DateTimeOffset? AlertedAt;
        public string? LastDetail;
    }

    private readonly IMemoryCache _cache;
    private readonly IOptions<ProviderHealthOptions> _options;
    private readonly IOpsAlertChannel _channel;
    private readonly TimeProvider _time;
    private readonly ILogger<ProviderHealthTracker> _logger;

    public ProviderHealthTracker(IMemoryCache cache, IOptions<ProviderHealthOptions> options, IOpsAlertChannel channel, TimeProvider time, ILogger<ProviderHealthTracker> logger)
    {
        _cache = cache;
        _options = options;
        _channel = channel;
        _time = time;
        _logger = logger;
    }

    public void Record(string section, SectionFailure failure, string symbol, string? detail)
    {
        // Chỉ lệch hợp đồng mới đếm: nguồn chập chờn (Upstream) và mã không có dữ liệu (NoData) là chuyện thường.
        if (failure != SectionFailure.ContractDrift || string.IsNullOrWhiteSpace(section) || string.IsNullOrWhiteSpace(symbol)) return;

        OpsAlert? alert = null;
        try
        {
            var opts = _options.Value;
            var window = opts.EffectiveWindow;
            var threshold = opts.EffectiveDistinctSymbols;
            var now = _time.GetUtcNow();

            var state = _cache.GetOrCreate("provider-health:" + section, e =>
            {
                e.AbsoluteExpirationRelativeToNow = window + window;   // chỉ để bộ nhớ không phình; logic cửa sổ dùng mốc thời gian bên dưới
                return new SectionState();
            })!;

            lock (state.Gate)
            {
                foreach (var old in state.SeenAt.Where(kv => now - kv.Value > window).Select(kv => kv.Key).ToList()) state.SeenAt.Remove(old);
                state.SeenAt[symbol.Trim().ToUpperInvariant()] = now;
                if (!string.IsNullOrWhiteSpace(detail)) state.LastDetail = detail;

                var alertedRecently = state.AlertedAt is { } at && now - at <= window;
                if (state.SeenAt.Count >= threshold && !alertedRecently)
                {
                    // Ghi dấu đã-bắn NGAY tại cổng, trước khi gửi: hai request song song cùng vượt ngưỡng không bắn đôi.
                    state.AlertedAt = now;
                    alert = new OpsAlert(Title, section, state.LastDetail ?? "(không có chi tiết)",
                        state.SeenAt.OrderBy(kv => kv.Value).Select(kv => kv.Key).ToList(), state.SeenAt.Values.Min());
                }
            }
        }
        catch (Exception ex)
        {
            // Bộ đếm hỏng không được làm hỏng request.
            _logger.LogWarning(ex, "Bộ đếm sức khoẻ provider lỗi khi ghi nhận khối {Section}", section);
            return;
        }

        if (alert != null) _ = SendSafelyAsync(alert);
    }

    /// <summary>Kênh cảnh báo không bao giờ làm hỏng request: nuốt lỗi của chính nó nhưng ghi log ở mức Error bằng một thông điệp riêng (bộ báo động hỏng mà im lặng còn tệ hơn không có).</summary>
    private async Task SendSafelyAsync(OpsAlert alert)
    {
        try
        {
            await _channel.SendAsync(alert).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Kênh cảnh báo vận hành gửi thất bại cho khối {Section} ({Count} mã); cảnh báo này đã KHÔNG tới người vận hành", alert.Section, alert.Symbols.Count);
        }
    }
}
