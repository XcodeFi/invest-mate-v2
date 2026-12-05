using FluentAssertions;
using Microsoft.Extensions.Caching.Memory;

namespace InvestmentApp.Infrastructure.Tests.Services.Signals;

public class ClockedMemoryCacheTests
{
    [Fact]
    public void An_entry_that_expires_after_the_fake_now_survives_even_when_the_real_clock_is_later()
    {
        var fakeNow = new DateTimeOffset(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);   // xa trong quá khứ so với đồng hồ thật
        var cache = ClockedMemoryCache.At(fakeNow);

        cache.Set("k", "v", fakeNow.AddDays(1));

        cache.TryGetValue("k", out string? got).Should().BeTrue("hạn tuyệt đối đo theo đồng hồ giả, không theo đồng hồ thật");
        got.Should().Be("v");
    }
}
