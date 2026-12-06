using FluentAssertions;
using InvestmentApp.Application.Lessons;
using Moq;
using Xunit;

namespace InvestmentApp.Application.Tests.Lessons;

public class GetLessonsQueryTests
{
    private static readonly DateTime Now = new(2026, 12, 5, 3, 0, 0, DateTimeKind.Utc);
    private readonly Mock<ILessonProgressRepository> _repo = new();

    private GetLessonsQueryHandler Sut(params Lesson[] lessons) => new(new TestCatalog(lessons), _repo.Object, new FixedClock(Now));

    private void Progress(params LessonProgressRecord[] rows) =>
        _repo.Setup(r => r.GetByUserAsync("u1", It.IsAny<CancellationToken>())).ReturnsAsync(rows.ToList());

    [Fact]
    public async Task Merges_catalog_with_the_callers_progress_in_catalog_order()
    {
        Progress(new LessonProgressRecord("b", Now.AddHours(-1), 1, 1, 2));
        var dto = await Sut(TestCatalog.Quiz("b", 2, 1), TestCatalog.Quiz("a", 1, 3)).Handle(new GetLessonsQuery { UserId = "u1" }, default);

        dto.Lessons.Select(l => l.Id).Should().Equal("a", "b");
        dto.Lessons[0].Completed.Should().BeFalse();
        dto.Lessons[0].QuizCount.Should().Be(3);
        dto.Lessons[1].Completed.Should().BeTrue();
        dto.Lessons[1].Attempts.Should().Be(2);
        dto.TotalCount.Should().Be(2);
        dto.CompletedCount.Should().Be(1);
    }

    [Fact]
    public async Task Next_lesson_is_the_lowest_order_not_completed_even_when_a_later_one_is_done()
    {
        Progress(new LessonProgressRecord("c", Now, 0, 1, 1), new LessonProgressRecord("a", Now, 0, 3, 1));
        var dto = await Sut(TestCatalog.Quiz("a", 1, 3), TestCatalog.Quiz("b", 2, 1), TestCatalog.Quiz("c", 3, 1))
            .Handle(new GetLessonsQuery { UserId = "u1" }, default);
        dto.NextLessonId.Should().Be("b");
    }

    [Fact]
    public async Task Next_lesson_is_the_first_of_several_unfinished_ones()
    {
        Progress(new LessonProgressRecord("a", Now, 0, 3, 1));
        var dto = await Sut(TestCatalog.Quiz("a", 1, 3), TestCatalog.Quiz("b", 2, 1), TestCatalog.Quiz("c", 3, 1))
            .Handle(new GetLessonsQuery { UserId = "u1" }, default);
        dto.NextLessonId.Should().Be("b");
    }

    [Fact]
    public async Task Next_lesson_is_null_when_everything_is_done()
    {
        Progress(new LessonProgressRecord("a", Now, 0, 3, 1));
        var dto = await Sut(TestCatalog.Quiz("a", 1, 3)).Handle(new GetLessonsQuery { UserId = "u1" }, default);
        dto.NextLessonId.Should().BeNull();
    }

    [Fact]
    public async Task Progress_rows_for_lessons_no_longer_in_the_catalog_are_ignored()
    {
        Progress(new LessonProgressRecord("da-xoa", Now, 0, 1, 1));
        var dto = await Sut(TestCatalog.Quiz("a", 1, 1)).Handle(new GetLessonsQuery { UserId = "u1" }, default);
        dto.CompletedCount.Should().Be(0);
    }

    [Fact]
    public async Task Streak_comes_from_completion_days_in_Vietnam_time()
    {
        Progress(new LessonProgressRecord("a", Now.AddDays(-1), 0, 1, 1), new LessonProgressRecord("b", Now, 0, 1, 1));
        var dto = await Sut(TestCatalog.Quiz("a", 1, 1), TestCatalog.Quiz("b", 2, 1)).Handle(new GetLessonsQuery { UserId = "u1" }, default);
        dto.Streak.Should().Be(2);
    }

    [Fact]
    public async Task Reads_only_the_callers_rows()
    {
        Progress();
        await Sut(TestCatalog.Quiz("a", 1, 1)).Handle(new GetLessonsQuery { UserId = "u1" }, default);
        _repo.Verify(r => r.GetByUserAsync("u1", It.IsAny<CancellationToken>()), Times.Once);
        _repo.VerifyNoOtherCalls();
    }
}

public class LearningProgressSummaryTests
{
    private static LessonDto L(string id, string topic, int order, bool done) =>
        new() { Id = id, TopicId = topic, Order = order, Title = "Bài " + id, Completed = done };

    private static LessonsOverviewDto Overview(params LessonDto[] lessons) =>
        new() { Lessons = lessons.ToList(), Streak = 3, NextLessonId = lessons.Where(l => !l.Completed).OrderBy(l => l.Order).FirstOrDefault()?.Id, TotalCount = lessons.Length, CompletedCount = lessons.Count(l => l.Completed) };

    [Fact]
    public void Groups_done_and_total_per_topic_and_names_the_next_lesson()
    {
        var s = LearningProgressSummary.From(Overview(L("a", "t1", 1, true), L("b", "t1", 2, false), L("c", "t2", 3, false)), null);

        s.Streak.Should().Be(3);
        s.Done.Should().Be(1);
        s.Total.Should().Be(3);
        s.Topics.Should().HaveCount(2);
        s.Topics.Single(t => t.TopicId == "t1").Should().BeEquivalentTo(new { Done = 1, Total = 2 });
        s.NextLesson!.Id.Should().Be("b");
        s.NextLesson.Title.Should().Be("Bài b");
    }

    [Fact]
    public void Topic_filter_narrows_topics_but_not_the_overall_next_lesson_or_streak()
    {
        var s = LearningProgressSummary.From(Overview(L("a", "t1", 1, true), L("c", "t2", 2, false)), "t1");
        s.Topics.Select(t => t.TopicId).Should().Equal("t1");
        s.Streak.Should().Be(3);
        s.NextLesson!.Id.Should().Be("c");
    }

    [Fact]
    public void Unknown_topic_filter_is_empty_not_an_error_and_everything_done_has_no_next()
    {
        var s = LearningProgressSummary.From(Overview(L("a", "t1", 1, true)), "khong-co");
        s.Topics.Should().BeEmpty();
        s.NextLesson.Should().BeNull();
    }
}
