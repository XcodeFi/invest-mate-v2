namespace InvestmentApp.Application.Lessons;

public class LessonDto
{
    public string Id { get; set; } = null!;
    public string TopicId { get; set; } = null!;
    public string Kind { get; set; } = null!;
    public int Order { get; set; }
    public string Title { get; set; } = null!;
    public int Minutes { get; set; }
    public int QuizCount { get; set; }
    public IReadOnlyList<LessonStep> Steps { get; set; } = Array.Empty<LessonStep>();
    public bool Completed { get; set; }
    public DateTime? CompletedAt { get; set; }
    public int? FirstTryCorrect { get; set; }
    public int Attempts { get; set; }
}

public class LessonsOverviewDto
{
    public List<LessonDto> Lessons { get; set; } = new();
    public int Streak { get; set; }
    public string? NextLessonId { get; set; }
    public int CompletedCount { get; set; }
    public int TotalCount { get; set; }
}

public class LessonCompletionDto
{
    public string LessonId { get; set; } = null!;
    public int FirstTryCorrect { get; set; }
    public int QuizCount { get; set; }
    public int Attempts { get; set; }
    public int Streak { get; set; }
    public string? NextLessonId { get; set; }
}
