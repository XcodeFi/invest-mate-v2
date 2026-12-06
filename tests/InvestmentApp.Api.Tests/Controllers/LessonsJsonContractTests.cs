using System.Text.Json;
using FluentAssertions;
using InvestmentApp.Api.Configuration;
using InvestmentApp.Application.Lessons;
using Xunit;

namespace InvestmentApp.Api.Tests.Controllers;

/// <summary>Khoá tên khoá JSON camelCase mà giao diện (PR-2) và trợ lý đọc: đổi tên thuộc tính là đổi hợp đồng.</summary>
public class LessonsJsonContractTests
{
    private static JsonElement Json<T>(T value)
    {
        var o = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        ApiJsonConfig.Configure(o);
        return JsonSerializer.SerializeToElement(value, o);
    }

    private static string[] Keys(JsonElement e) => e.EnumerateObject().Select(p => p.Name).OrderBy(n => n).ToArray();

    [Fact]
    public void Overview_keys()
    {
        var e = Json(new LessonsOverviewDto());
        Keys(e).Should().Equal("completedCount", "lessons", "nextLessonId", "streak", "totalCount");
    }

    [Fact]
    public void Lesson_keys_include_steps_with_quiz_fields()
    {
        var step = new LessonStep("quiz", null, "Q?", new[] { "a", "b" }, 1, "vì sao", null, null);
        var e = Json(new LessonDto { Id = "a", TopicId = "t", Kind = "concept", Title = "T", Steps = new[] { step } });
        Keys(e).Should().Equal("attempts", "completed", "completedAt", "firstTryCorrect", "id", "kind", "minutes", "order", "quizCount", "steps", "title", "topicId");
        Keys(e.GetProperty("steps")[0]).Should().Equal("answerIndex", "explain", "markdown", "options", "question", "route", "tourId", "type");
    }

    [Fact]
    public void Completion_keys() =>
        Keys(Json(new LessonCompletionDto { LessonId = "a" })).Should().Equal("attempts", "firstTryCorrect", "lessonId", "nextLessonId", "quizCount", "streak");

    [Fact]
    public void Learning_progress_keys()
    {
        var e = Json(new LearningProgressDto(2, 1, 3, new[] { new TopicProgress("t", 1, 3) }, new NextLesson("b", "Bài b", "t")));
        Keys(e).Should().Equal("done", "nextLesson", "streak", "topics", "total");
        Keys(e.GetProperty("topics")[0]).Should().Equal("done", "topicId", "total");
        Keys(e.GetProperty("nextLesson")).Should().Equal("id", "title", "topicId");
    }

    [Fact]
    public void Complete_request_accepts_camel_case_first_try_correct()
    {
        var o = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        JsonSerializer.Deserialize<CompleteLessonCommand>("{\"firstTryCorrect\":2}", o)!.FirstTryCorrect.Should().Be(2);
    }
}
