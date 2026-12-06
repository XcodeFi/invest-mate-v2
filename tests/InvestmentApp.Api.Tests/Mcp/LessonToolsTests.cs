using System.ComponentModel;
using System.Reflection;
using FluentAssertions;
using InvestmentApp.Api.Mcp;
using InvestmentApp.Application.Lessons;
using MediatR;
using Moq;
using Xunit;

namespace InvestmentApp.Api.Tests.Mcp;

public class LessonToolsTests
{
    private readonly Mock<IMediator> _mediator = new();

    private static LessonDto L(string id, string topic, int order, bool done) =>
        new() { Id = id, TopicId = topic, Order = order, Title = "Bài " + id, Completed = done };

    [Fact]
    public async Task Dispatches_with_the_callers_id_and_summarises_the_overview()
    {
        McpTestContext.Capture<LessonsOverviewDto, GetLessonsQuery>(_mediator, out var sent, new LessonsOverviewDto
        {
            Lessons = { L("a", "t1", 1, true), L("b", "t1", 2, false) }, Streak = 2, NextLessonId = "b", CompletedCount = 1, TotalCount = 2,
        });

        var dto = await LessonTools.GetLearningProgress(_mediator.Object, McpTestContext.WithUser("u-1"), CancellationToken.None);

        sent()!.UserId.Should().Be("u-1");
        dto.Streak.Should().Be(2);
        dto.Done.Should().Be(1);
        dto.Total.Should().Be(2);
        dto.NextLesson!.Id.Should().Be("b");
        dto.NextLesson.Title.Should().Be("Bài b");
        dto.Topics.Should().ContainSingle().Which.Should().BeEquivalentTo(new TopicProgress("t1", 1, 2));
    }

    [Fact]
    public async Task Topic_filter_is_trimmed_and_optional()
    {
        McpTestContext.Capture<LessonsOverviewDto, GetLessonsQuery>(_mediator, out _, new LessonsOverviewDto
        {
            Lessons = { L("a", "t1", 1, true), L("c", "t2", 2, false) }, TotalCount = 2, CompletedCount = 1, NextLessonId = "c",
        });

        (await LessonTools.GetLearningProgress(_mediator.Object, McpTestContext.WithUser("u-1"), CancellationToken.None, " t2 "))
            .Topics.Select(t => t.TopicId).Should().Equal("t2");
        (await LessonTools.GetLearningProgress(_mediator.Object, McpTestContext.WithUser("u-1"), CancellationToken.None))
            .Topics.Should().HaveCount(2);
    }

    [Fact]
    public void Description_pins_that_it_is_read_only_and_names_the_filter()
    {
        var m = typeof(LessonTools).GetMethod(nameof(LessonTools.GetLearningProgress))!;
        var d = m.GetCustomAttribute<DescriptionAttribute>()!.Description;
        d.Should().Contain("Chỉ đọc").And.Contain("chuỗi ngày").And.Contain("topicId").And.Contain("bài tiếp theo");
        m.GetParameters().Last().Name.Should().Be("topicId");
        m.GetParameters().Last().HasDefaultValue.Should().BeTrue("tham số tuỳ chọn phải có `= null` (sau ct)");
    }
}
