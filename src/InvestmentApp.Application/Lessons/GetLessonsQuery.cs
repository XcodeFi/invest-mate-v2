using System.Text.Json.Serialization;
using MediatR;

namespace InvestmentApp.Application.Lessons;

public class GetLessonsQuery : IRequest<LessonsOverviewDto>
{
    [JsonIgnore]
    public string UserId { get; set; } = null!;
}

public class GetLessonsQueryHandler : IRequestHandler<GetLessonsQuery, LessonsOverviewDto>
{
    private readonly ILessonCatalog _catalog;
    private readonly ILessonProgressRepository _progress;
    private readonly TimeProvider _time;

    public GetLessonsQueryHandler(ILessonCatalog catalog, ILessonProgressRepository progress, TimeProvider time)
    {
        _catalog = catalog;
        _progress = progress;
        _time = time;
    }

    public async Task<LessonsOverviewDto> Handle(GetLessonsQuery request, CancellationToken cancellationToken)
    {
        var rows = await _progress.GetByUserAsync(request.UserId, cancellationToken);
        return LessonOverviewBuilder.Build(_catalog, rows, _time.GetUtcNow().UtcDateTime);
    }
}

internal static class LessonOverviewBuilder
{
    /// <summary>Bản ghi tiến độ của bài đã bị gỡ khỏi danh mục bị bỏ qua (không tính vào số đã học, chuỗi ngày vẫn tính theo MỌI lần hoàn thành thật).</summary>
    public static LessonsOverviewDto Build(ILessonCatalog catalog, IReadOnlyList<LessonProgressRecord> rows, DateTime nowUtc)
    {
        var byLesson = rows.ToDictionary(r => r.LessonId);
        var lessons = catalog.Lessons.OrderBy(l => l.Order).Select(l =>
        {
            byLesson.TryGetValue(l.Id, out var p);
            return new LessonDto
            {
                Id = l.Id, TopicId = l.TopicId, Kind = l.Kind, Order = l.Order, Title = l.Title, Minutes = l.Minutes,
                QuizCount = l.QuizCount, Steps = l.Steps,
                Completed = p is not null, CompletedAt = p?.CompletedAt, FirstTryCorrect = p?.FirstTryCorrect, Attempts = p?.Attempts ?? 0,
            };
        }).ToList();

        return new LessonsOverviewDto
        {
            Lessons = lessons,
            Streak = LessonStreak.Compute(rows.Select(r => r.CompletedAt), nowUtc),
            NextLessonId = lessons.FirstOrDefault(l => !l.Completed)?.Id,
            CompletedCount = lessons.Count(l => l.Completed),
            TotalCount = lessons.Count,
        };
    }
}
