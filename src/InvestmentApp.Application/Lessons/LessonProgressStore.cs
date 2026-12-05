namespace InvestmentApp.Application.Lessons;

/// <summary>Một dòng tiến độ như đang lưu: lần hoàn thành ĐẦU TIÊN giữ nguyên, chỉ <see cref="Attempts"/> tăng.</summary>
public sealed record LessonProgressRecord(string LessonId, DateTime CompletedAt, int FirstTryCorrect, int QuizCount, int Attempts);

public interface ILessonProgressRepository
{
    Task<IReadOnlyList<LessonProgressRecord>> GetByUserAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Upsert nguyên tử theo (userId, lessonId): lần đầu ghi CompletedAt/FirstTryCorrect/QuizCount, mọi lần đều tăng Attempts.
    /// Hai POST đồng thời không thể đâm unique index. Trả dòng sau khi ghi.
    /// </summary>
    Task<LessonProgressRecord> RecordCompletionAsync(
        string userId, string lessonId, DateTime completedAtUtc, int firstTryCorrect, int quizCount, CancellationToken cancellationToken = default);
}
