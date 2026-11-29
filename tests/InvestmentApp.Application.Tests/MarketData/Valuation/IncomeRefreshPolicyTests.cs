using FluentAssertions;
using InvestmentApp.Application.MarketData.Valuation;

namespace InvestmentApp.Application.Tests.MarketData.Valuation;

public class IncomeRefreshPolicyTests
{
    private static int Q(int y, int q) => y * 4 + q - 1;

    [Theory]
    [InlineData(2026, 11, 29, 2026, 3)]   // Q3 kết thúc 30/9, +45 ngày = 14/11 <= 29/11
    [InlineData(2026, 11, 14, 2026, 3)]   // đúng hạn
    [InlineData(2026, 11, 13, 2026, 2)]   // một ngày trước hạn Q3
    [InlineData(2026, 5, 15, 2026, 1)]    // Q1 kết thúc 31/3, +45 = 15/5
    [InlineData(2026, 5, 14, 2025, 4)]
    [InlineData(2026, 2, 14, 2025, 4)]    // Q4/2025 kết thúc 31/12, +45 = 14/2
    [InlineData(2026, 2, 13, 2025, 3)]
    [InlineData(2026, 8, 14, 2026, 2)]
    public void Expected_latest_quarter_follows_the_45_day_reporting_lag(int y, int m, int d, int ey, int eq)
        => IncomeRefreshPolicy.ExpectedLatestQuarterIndex(new DateTime(y, m, d)).Should().Be(Q(ey, eq));

    [Fact]
    public void No_cache_always_refreshes()
        => IncomeRefreshPolicy.ShouldRefresh(null, null, new DateTime(2026, 11, 29, 3, 0, 0, DateTimeKind.Utc)).Should().BeTrue();

    [Fact]
    public void A_cache_that_already_has_the_expected_quarter_is_never_refreshed_however_old()
    {
        var now = new DateTime(2026, 11, 29, 3, 0, 0, DateTimeKind.Utc);

        IncomeRefreshPolicy.ShouldRefresh(Q(2026, 3), now.AddDays(-90), now).Should().BeFalse();
        IncomeRefreshPolicy.ShouldRefresh(Q(2026, 4), now.AddDays(-90), now).Should().BeFalse("cache có cả quý mới hơn mong đợi");
    }

    [Theory]
    [InlineData(6.99, false)]
    [InlineData(7, true)]
    [InlineData(30, true)]
    public void A_lagging_cache_is_rechecked_at_most_every_seven_days(double daysSinceCheck, bool refresh)
    {
        var now = new DateTime(2026, 11, 29, 3, 0, 0, DateTimeKind.Utc);

        IncomeRefreshPolicy.ShouldRefresh(Q(2026, 2), now.AddDays(-daysSinceCheck), now).Should().Be(refresh);
    }

    [Fact]
    public void A_lagging_cache_that_was_never_checked_refreshes()
        => IncomeRefreshPolicy.ShouldRefresh(Q(2026, 2), null, new DateTime(2026, 11, 29, 3, 0, 0, DateTimeKind.Utc)).Should().BeTrue();

    [Fact]
    public void The_vietnam_date_is_used_not_the_utc_date()
    {
        // 13/11 17:30 UTC = 14/11 00:30 giờ Việt Nam: đã tới hạn Q3
        var now = new DateTime(2026, 11, 13, 17, 30, 0, DateTimeKind.Utc);

        IncomeRefreshPolicy.ShouldRefresh(Q(2026, 2), null, now).Should().BeTrue();
        IncomeRefreshPolicy.ShouldRefresh(Q(2026, 3), null, now).Should().BeFalse();
    }
}
