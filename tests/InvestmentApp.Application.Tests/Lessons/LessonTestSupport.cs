using InvestmentApp.Application.Lessons;

namespace InvestmentApp.Application.Tests.Lessons;

internal sealed class FixedClock : TimeProvider
{
    private readonly DateTimeOffset _now;
    public FixedClock(DateTime utc) => _now = new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc));
    public override DateTimeOffset GetUtcNow() => _now;
}

internal sealed class TestCatalog : ILessonCatalog
{
    public IReadOnlyList<Lesson> Lessons { get; }
    public TestCatalog(params Lesson[] lessons) => Lessons = lessons;
    public Lesson? Find(string id) => Lessons.FirstOrDefault(l => l.Id == id);

    public static Lesson Quiz(string id, int order, int quizzes, string topic = "quan-ly-rui-ro")
    {
        var steps = new List<LessonStep> { new("read", "Nội dung", null, null, null, null, null, null) };
        for (var i = 0; i < quizzes; i++)
            steps.Add(new LessonStep("quiz", null, "Câu hỏi?", new[] { "A", "B" }, 0, "Vì sao", null, null));
        return new Lesson(id, topic, "concept", order, "Bài " + id, 3, steps);
    }
}
