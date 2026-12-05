using Microsoft.Extensions.Caching.Memory;

namespace InvestmentApp.Infrastructure.Tests.Services.Signals;

/// <summary>
/// Kho đệm bộ nhớ chạy theo ĐỒNG HỒ GIẢ của test. <c>MemoryCache</c> mặc định đo hạn tuyệt đối theo đồng hồ hệ thống thật,
/// còn các dịch vụ tín hiệu đặt hạn theo <c>TimeProvider</c> được tiêm vào: test ghim ngày 2026-11-30 thì mục đệm có hạn
/// 2026-12-01 đã hết hạn ngay khi ghi từ khi đồng hồ thật qua ngày đó (lỗi "bom hẹn giờ" làm 7 test đỏ từ 2026-12-01).
/// </summary>
internal static class ClockedMemoryCache
{
#pragma warning disable CS0618 // MemoryCacheOptions.Clock (ISystemClock) là cách duy nhất ở bản 9.0 để đổi đồng hồ của kho đệm
    private sealed class FixedSystemClock(DateTimeOffset now) : Microsoft.Extensions.Internal.ISystemClock
    {
        public DateTimeOffset UtcNow => now;
    }

    public static IMemoryCache At(DateTimeOffset now)
        => new MemoryCache(new MemoryCacheOptions { Clock = new FixedSystemClock(now) });
#pragma warning restore CS0618
}
