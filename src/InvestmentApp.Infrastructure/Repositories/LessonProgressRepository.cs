using InvestmentApp.Application.Lessons;
using InvestmentApp.Domain.Entities;
using MongoDB.Driver;

namespace InvestmentApp.Infrastructure.Repositories;

public class LessonProgressRepository : ILessonProgressRepository
{
    private readonly IMongoCollection<LessonProgress> _collection;

    public LessonProgressRepository(IMongoDatabase database)
    {
        _collection = database.GetCollection<LessonProgress>("lesson_progress");

        // Một bản ghi cho mỗi (user, bài). Upsert bên dưới lọc đúng cặp này nên hai POST đồng thời không thể đâm index.
        _collection.Indexes.CreateOne(UniqueIndexModel());
    }

    public async Task<IReadOnlyList<LessonProgressRecord>> GetByUserAsync(string userId, CancellationToken cancellationToken = default)
    {
        var rows = await _collection.Find(UserFilter(userId)).ToListAsync(cancellationToken);
        return rows.Select(ToRecord).ToList();
    }

    public async Task<LessonProgressRecord> RecordCompletionAsync(
        string userId, string lessonId, DateTime completedAtUtc, int firstTryCorrect, int quizCount, CancellationToken cancellationToken = default)
    {
        // Glue Mongo, không dựng được trong test đơn vị: hình dạng bộ lọc và cập nhật được khoá ở LessonProgressRepositoryShapeTests (ADR-0030).
        var after = await _collection.FindOneAndUpdateAsync(
            KeyFilter(userId, lessonId),
            CompletionUpdate(Guid.NewGuid().ToString(), userId, lessonId, completedAtUtc, firstTryCorrect, quizCount),
            CompletionOptions(),
            cancellationToken);
        return ToRecord(after);
    }

    /// <summary>Unique (UserId, LessonId): hai POST đồng thời không thể tạo hai bản ghi cho cùng cặp.</summary>
    internal static CreateIndexModel<LessonProgress> UniqueIndexModel()
        => new(
            Builders<LessonProgress>.IndexKeys.Ascending(p => p.UserId).Ascending(p => p.LessonId),
            new CreateIndexOptions { Unique = true, Name = "ux_user_lesson" });

    /// <summary>Upsert (chưa có thì tạo) và trả bản ghi SAU khi cập nhật để Attempts là số đã cộng.</summary>
    internal static FindOneAndUpdateOptions<LessonProgress> CompletionOptions()
        => new() { IsUpsert = true, ReturnDocument = ReturnDocument.After };

    /// <summary>Luôn kèm UserId: chỉ tiến độ của chính người gọi.</summary>
    internal static FilterDefinition<LessonProgress> UserFilter(string userId)
        => Builders<LessonProgress>.Filter.Eq(p => p.UserId, userId);

    internal static FilterDefinition<LessonProgress> KeyFilter(string userId, string lessonId)
        => Builders<LessonProgress>.Filter.And(
            Builders<LessonProgress>.Filter.Eq(p => p.UserId, userId),
            Builders<LessonProgress>.Filter.Eq(p => p.LessonId, lessonId));

    /// <summary>
    /// Lần đầu: $setOnInsert ghi mọi trường. Mọi lần: $inc Attempts. Không có $set nên hoàn thành lại GIỮ NGUYÊN CompletedAt,
    /// FirstTryCorrect và QuizCount của lần đầu (chuỗi ngày không bị kéo sang hôm nay bằng cách làm lại bài cũ).
    /// </summary>
    internal static UpdateDefinition<LessonProgress> CompletionUpdate(
        string newId, string userId, string lessonId, DateTime completedAtUtc, int firstTryCorrect, int quizCount)
    {
        var u = Builders<LessonProgress>.Update;
        return u.Combine(
            u.SetOnInsert(p => p.Id, newId),
            u.SetOnInsert(p => p.UserId, userId),
            u.SetOnInsert(p => p.LessonId, lessonId),
            u.SetOnInsert(p => p.CompletedAt, completedAtUtc),
            u.SetOnInsert(p => p.FirstTryCorrect, firstTryCorrect),
            u.SetOnInsert(p => p.QuizCount, quizCount),
            u.Inc(p => p.Attempts, 1));
    }

    internal static LessonProgressRecord ToRecord(LessonProgress p)
        => new(p.LessonId, p.CompletedAt, p.FirstTryCorrect, p.QuizCount, p.Attempts);
}
