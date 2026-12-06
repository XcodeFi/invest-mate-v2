using FluentAssertions;
using InvestmentApp.Application.Lessons;
using Moq;
using Xunit;

namespace InvestmentApp.Application.Tests.Lessons;

public class CompleteLessonCommandTests
{
    private static readonly DateTime Now = new(2026, 12, 5, 3, 0, 0, DateTimeKind.Utc);
    private readonly Mock<ILessonProgressRepository> _repo = new();
    private readonly TestCatalog _catalog = new(TestCatalog.Quiz("a", 1, 3), TestCatalog.Quiz("b", 2, 1));

    private CompleteLessonCommandHandler Sut() => new(_catalog, _repo.Object, new FixedClock(Now));

    private void RepoReturnsNothingElse() =>
        _repo.Setup(r => r.GetByUserAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
             .ReturnsAsync(new List<LessonProgressRecord>());

    [Fact]
    public async Task Unknown_lesson_is_not_found_and_nothing_is_written()
    {
        var act = () => Sut().Handle(new CompleteLessonCommand { UserId = "u1", LessonId = "khong-co", FirstTryCorrect = 0 }, default);
        await act.Should().ThrowAsync<KeyNotFoundException>();
        _repo.Verify(r => r.RecordCompletionAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    public async Task First_try_correct_outside_zero_to_catalog_quiz_count_is_a_bad_request(int firstTry)
    {
        var act = () => Sut().Handle(new CompleteLessonCommand { UserId = "u1", LessonId = "a", FirstTryCorrect = firstTry }, default);
        await act.Should().ThrowAsync<ArgumentException>();
        _repo.Verify(r => r.RecordCompletionAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public async Task Boundary_values_are_accepted_and_quiz_count_comes_from_the_catalog(int firstTry)
    {
        RepoReturnsNothingElse();
        _repo.Setup(r => r.RecordCompletionAsync("u1", "a", Now, firstTry, 3, It.IsAny<CancellationToken>()))
             .ReturnsAsync(new LessonProgressRecord("a", Now, firstTry, 3, 1));

        var result = await Sut().Handle(new CompleteLessonCommand { UserId = "u1", LessonId = "a", FirstTryCorrect = firstTry }, default);

        result.LessonId.Should().Be("a");
        result.QuizCount.Should().Be(3);
        _repo.VerifyAll();
    }

    [Fact]
    public async Task Re_completing_returns_whatever_the_store_kept_from_the_first_time_and_the_attempts_counter()
    {
        RepoReturnsNothingElse();
        _repo.Setup(r => r.RecordCompletionAsync("u1", "b", Now, 0, 1, It.IsAny<CancellationToken>()))
             .ReturnsAsync(new LessonProgressRecord("b", Now, 1, 1, 4));   // lần đầu đúng 1/1, nay báo 0 nhưng kho giữ lần đầu

        var result = await Sut().Handle(new CompleteLessonCommand { UserId = "u1", LessonId = "b", FirstTryCorrect = 0 }, default);

        result.FirstTryCorrect.Should().Be(1);
        result.Attempts.Should().Be(4);
    }

    [Fact]
    public async Task Result_carries_streak_and_next_lesson_after_the_write()
    {
        _repo.Setup(r => r.RecordCompletionAsync("u1", "a", Now, 3, 3, It.IsAny<CancellationToken>()))
             .ReturnsAsync(new LessonProgressRecord("a", Now, 3, 3, 1));
        _repo.Setup(r => r.GetByUserAsync("u1", It.IsAny<CancellationToken>()))
             .ReturnsAsync(new List<LessonProgressRecord> { new("a", Now, 3, 3, 1) });

        var result = await Sut().Handle(new CompleteLessonCommand { UserId = "u1", LessonId = "a", FirstTryCorrect = 3 }, default);

        result.Streak.Should().Be(1);
        result.NextLessonId.Should().Be("b");
    }
}
