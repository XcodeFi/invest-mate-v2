using System.Text.Json.Serialization;
using MediatR;

namespace InvestmentApp.Application.Lessons;

/// <summary>
/// Đánh dấu một bài đã xong. Khách chỉ gửi <see cref="FirstTryCorrect"/>; số câu hỏi lấy từ danh mục (không tin client) và phải nằm trong 0..số câu.
/// Mã bài lạ là 404, số ngoài khoảng là 400. UserId chỉ lấy từ token. Hoàn thành lại chỉ tăng số lần (kho giữ lần đầu).
/// </summary>
public class CompleteLessonCommand : IRequest<LessonCompletionDto>
{
    [JsonIgnore] public string UserId { get; set; } = null!;
    [JsonIgnore] public string LessonId { get; set; } = null!;
    public int FirstTryCorrect { get; set; }
}

public class CompleteLessonCommandHandler : IRequestHandler<CompleteLessonCommand, LessonCompletionDto>
{
    private readonly ILessonCatalog _catalog;
    private readonly ILessonProgressRepository _progress;
    private readonly TimeProvider _time;

    public CompleteLessonCommandHandler(ILessonCatalog catalog, ILessonProgressRepository progress, TimeProvider time)
    {
        _catalog = catalog;
        _progress = progress;
        _time = time;
    }

    public async Task<LessonCompletionDto> Handle(CompleteLessonCommand request, CancellationToken cancellationToken)
    {
        var lesson = _catalog.Find(request.LessonId)
            ?? throw new KeyNotFoundException($"Không có bài học '{request.LessonId}'.");

        if (request.FirstTryCorrect < 0 || request.FirstTryCorrect > lesson.QuizCount)
            throw new ArgumentException($"firstTryCorrect phải từ 0 đến {lesson.QuizCount} (số câu hỏi của bài).");

        var now = _time.GetUtcNow().UtcDateTime;
        var saved = await _progress.RecordCompletionAsync(request.UserId, lesson.Id, now, request.FirstTryCorrect, lesson.QuizCount, cancellationToken);

        var rows = await _progress.GetByUserAsync(request.UserId, cancellationToken);
        var overview = LessonOverviewBuilder.Build(_catalog, rows, now);

        return new LessonCompletionDto
        {
            LessonId = saved.LessonId, FirstTryCorrect = saved.FirstTryCorrect, QuizCount = saved.QuizCount, Attempts = saved.Attempts,
            Streak = overview.Streak, NextLessonId = overview.NextLessonId,
        };
    }
}
