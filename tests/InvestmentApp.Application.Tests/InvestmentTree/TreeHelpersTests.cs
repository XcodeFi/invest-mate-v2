using FluentAssertions;
using InvestmentApp.Application.Common;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.InvestmentTree;
using Xunit;

namespace InvestmentApp.Application.Tests.InvestmentTree;

public class TreeCalendarTests
{
    [Fact]
    public void Window12_EndsLastDayOfPreviousMonth_AndStartsOneYearBefore()
    {
        var (from, to) = TreeCalendar.Window12(new DateTime(2026, 12, 6));
        to.Should().Be(new DateTime(2026, 11, 30));
        from.Should().Be(new DateTime(2025, 11, 30));
    }

    [Fact]
    public void Window12_InJanuary_UsesDecemberAsEnd()
    {
        var (from, to) = TreeCalendar.Window12(new DateTime(2027, 1, 15));
        to.Should().Be(new DateTime(2026, 12, 31));
        from.Should().Be(new DateTime(2025, 12, 31));
    }

    [Theory]
    [InlineData(2026, 11, 15, 2026, 10, 1)]
    [InlineData(2026, 1, 1, 2026, 1, 1)]
    [InlineData(2026, 12, 31, 2026, 10, 1)]
    [InlineData(2026, 4, 30, 2026, 4, 1)]
    public void StartOfQuarter_IsFirstDayOfThatQuarter(int y, int m, int d, int ey, int em, int ed)
        => TreeCalendar.StartOfQuarter(new DateTime(y, m, d)).Should().Be(new DateTime(ey, em, ed));

    [Fact]
    public void StartOfMonthAndYear()
    {
        TreeCalendar.StartOfMonth(new DateTime(2026, 11, 15)).Should().Be(new DateTime(2026, 11, 1));
        TreeCalendar.StartOfYear(new DateTime(2026, 11, 15)).Should().Be(new DateTime(2026, 1, 1));
    }
}

public class TreeFruitTests
{
    private static RealizedEvent Ev(DateTime date, decimal pnl) => new("t", "p", "HPG", date, pnl, date);

    [Fact]
    public void SplitsByMonthQuarterYear_WithExactSums()
    {
        var today = new DateTime(2026, 11, 20);
        var events = new[]
        {
            Ev(new DateTime(2026, 11, 3), 1_000),   // month, quarter, year
            Ev(new DateTime(2026, 11, 4), -400),
            Ev(new DateTime(2026, 10, 10), 500),    // quarter, year
            Ev(new DateTime(2026, 2, 1), -200),     // year only
            Ev(new DateTime(2025, 12, 31), 9_999),  // previous year: ignored
        };

        var r = TreeFruit.Summarize(events, today);

        r.Month.Should().BeEquivalentTo(new PeriodFruit { SweetCount = 1, SweetSum = 1_000, FallenCount = 1, FallenSum = -400 });
        r.Quarter.Should().BeEquivalentTo(new PeriodFruit { SweetCount = 2, SweetSum = 1_500, FallenCount = 1, FallenSum = -400 });
        r.Year.Should().BeEquivalentTo(new PeriodFruit { SweetCount = 2, SweetSum = 1_500, FallenCount = 2, FallenSum = -600 });
    }

    [Fact]
    public void SellOnLastDayOfNovember_IsNotInDecemberMonth()
    {
        var r = TreeFruit.Summarize(new[] { Ev(new DateTime(2026, 11, 30), 100) }, new DateTime(2026, 12, 1));

        r.Month.SweetCount.Should().Be(0);
        r.Quarter.SweetCount.Should().Be(1);
    }

    [Fact]
    public void TradeStoredAsVnMidnight_1700ZPreviousDay_CountsOnTheVnDay()
    {
        var ev = new RealizedEvent("t", "p", "HPG", new DateTime(2026, 11, 30), 100, new DateTime(2026, 11, 30, 17, 0, 0, DateTimeKind.Utc));

        var r = TreeFruit.Summarize(new[] { ev }, new DateTime(2026, 12, 1));

        r.Month.SweetCount.Should().Be(1, "17:00Z on 30/11 is 00:00 on 01/12 in Vietnam");
    }

    [Fact]
    public void ZeroPnl_CountsInNeitherBucket()
    {
        var r = TreeFruit.Summarize(new[] { Ev(new DateTime(2026, 11, 3), 0) }, new DateTime(2026, 11, 20));

        r.Month.SweetCount.Should().Be(0);
        r.Month.FallenCount.Should().Be(0);
    }

    [Fact]
    public void FutureDatedEvents_AreIgnored()
    {
        var r = TreeFruit.Summarize(new[] { Ev(new DateTime(2026, 11, 25), 100) }, new DateTime(2026, 11, 20));

        r.Year.SweetCount.Should().Be(0);
    }
}

public class VnIndexMonthTests
{
    private static StockPriceData Bar(DateTime d, decimal close) => new() { Symbol = "VNINDEX", Date = d, Close = close };

    [Fact]
    public void Drop_IsPercentVersusLastCloseOfPreviousMonth()
    {
        var bars = new[] { Bar(new DateTime(2026, 11, 27), 1_000m), Bar(new DateTime(2026, 11, 30), 1_000m), Bar(new DateTime(2026, 12, 2), 950m), Bar(new DateTime(2026, 12, 5), 900m) };

        VnIndexMonth.Change(bars, new DateTime(2026, 12, 6)).Should().Be(-10m);
    }

    [Fact]
    public void Gain_IsPositive()
    {
        var bars = new[] { Bar(new DateTime(2026, 11, 30), 1_000m), Bar(new DateTime(2026, 12, 5), 1_025m) };

        VnIndexMonth.Change(bars, new DateTime(2026, 12, 6)).Should().Be(2.5m);
    }

    [Fact]
    public void NoBars_Null() => VnIndexMonth.Change(Array.Empty<StockPriceData>(), new DateTime(2026, 12, 6)).Should().BeNull();

    [Fact]
    public void NoPreviousMonthBar_Null()
        => VnIndexMonth.Change(new[] { Bar(new DateTime(2026, 12, 2), 900m) }, new DateTime(2026, 12, 6)).Should().BeNull();

    [Fact]
    public void LastBarBeforeThisMonth_Null()
        => VnIndexMonth.Change(new[] { Bar(new DateTime(2026, 11, 20), 900m), Bar(new DateTime(2026, 11, 30), 950m) }, new DateTime(2026, 12, 6)).Should().BeNull();
}

public class TreeSuggestionPickerTests
{
    private static TreeSuggestionInputs None() => new(Array.Empty<string>(), 0, null, true, null);

    [Fact]
    public void StopLossBreach_WinsOverEverything()
    {
        var s = TreeSuggestionPicker.Pick(new TreeSuggestionInputs(new[] { "HPG" }, 3, new OverduePlanRef("p1", "FPT"), false, "l1"));

        s.Code.Should().Be("stop-loss");
        s.Route.Should().Be("/dashboard");
    }

    [Fact]
    public void PendingReviews_BeatOverduePlan()
    {
        var s = TreeSuggestionPicker.Pick(None() with { PendingReviewTradeCount = 2, OverduePlan = new OverduePlanRef("p1", "FPT"), TodayRoutineDone = false });

        s.Code.Should().Be("post-trade-review");
        s.Text.Should().Be("Viết nhận xét cho 2 lệnh đã đóng");
        s.Route.Should().Be("/pending-reviews");
    }

    [Fact]
    public void OverduePlan_BeatsRoutine()
    {
        var s = TreeSuggestionPicker.Pick(None() with { OverduePlan = new OverduePlanRef("p1", "FPT"), TodayRoutineDone = false });

        s.Code.Should().Be("plan-review");
        s.Text.Should().Be("Review kế hoạch FPT");
        s.Route.Should().Be("/trade-plan");
    }

    [Fact]
    public void RoutineNotDone_BeatsLesson()
    {
        var s = TreeSuggestionPicker.Pick(None() with { TodayRoutineDone = false, NextLessonId = "l1" });

        s.Code.Should().Be("routine");
        s.Route.Should().Be("/daily-routine");
    }

    [Fact]
    public void NextLesson_LinksToIt()
    {
        var s = TreeSuggestionPicker.Pick(None() with { NextLessonId = "r-multiple" });

        s.Code.Should().Be("lesson");
        s.Route.Should().Be("/help/lessons/r-multiple");
    }

    [Fact]
    public void Default_HasNoRoute()
    {
        var s = TreeSuggestionPicker.Pick(None());

        s.Code.Should().Be("steady");
        s.Text.Should().Be("Cây đang ổn — cứ chăm đều");
        s.Route.Should().BeNull();
    }
}
