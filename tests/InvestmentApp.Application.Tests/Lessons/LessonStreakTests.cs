using FluentAssertions;
using InvestmentApp.Application.Lessons;
using Xunit;

namespace InvestmentApp.Application.Tests.Lessons;

public class LessonStreakTests
{
    private static DateTime Utc(int d, int h, int m = 0) => new(2026, 12, d, h, m, 0, DateTimeKind.Utc);

    [Fact]
    public void No_completions_is_zero() =>
        LessonStreak.Compute(Array.Empty<DateTime>(), Utc(5, 3)).Should().Be(0);

    [Fact]
    public void Completed_today_counts_one() =>
        LessonStreak.Compute(new[] { Utc(5, 1) }, Utc(5, 3)).Should().Be(1);

    [Fact]
    public void Last_completion_yesterday_keeps_the_streak_alive() =>
        LessonStreak.Compute(new[] { Utc(4, 1), Utc(3, 1) }, Utc(5, 3)).Should().Be(2);

    [Fact]
    public void Last_completion_two_days_ago_resets_to_zero() =>
        LessonStreak.Compute(new[] { Utc(3, 1) }, Utc(5, 3)).Should().Be(0);

    [Fact]
    public void Consecutive_days_ending_today_count_each_day_once_even_with_several_completions()
    {
        var done = new[] { Utc(5, 1), Utc(5, 2), Utc(4, 1), Utc(3, 1), Utc(3, 5) };
        LessonStreak.Compute(done, Utc(5, 3)).Should().Be(3);
    }

    [Fact]
    public void A_gap_day_ends_the_run_and_older_days_do_not_count()
    {
        // 5, 4, (gap 3), 2, 1
        var done = new[] { Utc(5, 1), Utc(4, 1), Utc(2, 1), Utc(1, 1) };
        LessonStreak.Compute(done, Utc(5, 3)).Should().Be(2);
    }

    [Fact]
    public void Vietnam_midnight_boundary_uses_the_VN_calendar_day_not_the_UTC_day()
    {
        // 17:30Z ngày 4 = 00:30 ngày 5 giờ VN; 16:59Z ngày 4 = 23:59 ngày 4 giờ VN.
        var done = new[] { Utc(4, 17, 30), Utc(4, 16, 59) };   // hai ngày VN khác nhau (4 và 5)
        LessonStreak.Compute(done, Utc(5, 3)).Should().Be(2);
    }

    [Fact]
    public void Just_before_VN_midnight_a_same_day_completion_is_today_and_just_after_it_is_yesterday()
    {
        var done = new[] { Utc(5, 10) };   // 17:00 ngày 5 VN
        LessonStreak.Compute(done, Utc(5, 16, 59)).Should().Be(1);   // 23:59 ngày 5 VN: hôm nay
        LessonStreak.Compute(done, Utc(5, 17, 0)).Should().Be(1);    // 00:00 ngày 6 VN: hôm qua, vẫn còn chuỗi
        LessonStreak.Compute(done, Utc(6, 17, 0)).Should().Be(0);    // ngày 7 VN: đã đứt
    }

    [Fact]
    public void A_completion_in_the_future_is_ignored_not_counted()
    {
        LessonStreak.Compute(new[] { Utc(9, 1) }, Utc(5, 3)).Should().Be(0);
    }
}
