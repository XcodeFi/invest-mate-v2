using MongoDB.Bson.Serialization.Attributes;

namespace InvestmentApp.Domain.Entities;

/// <summary>
/// Tiến độ một bài học của một người dùng (ADR-0030). Một bản ghi cho mỗi (UserId, LessonId): hoàn thành lại chỉ tăng
/// <see cref="Attempts"/>, GIỮ NGUYÊN <see cref="CompletedAt"/>, <see cref="FirstTryCorrect"/> và <see cref="QuizCount"/> của lần đầu.
/// Bản ghi chỉ do kho tạo bằng upsert nguyên tử ($setOnInsert + $inc); entity này chỉ là hình dạng đọc ra.
/// </summary>
public class LessonProgress : AggregateRoot
{
    public string UserId { get; private set; } = null!;
    public string LessonId { get; private set; } = null!;

    /// <summary>UTC. Ngày lịch VN của mốc này là thứ tính chuỗi ngày học.</summary>
    public DateTime CompletedAt { get; private set; }

    /// <summary>Số câu hỏi trả lời đúng ngay lần đầu ở LẦN HOÀN THÀNH ĐẦU TIÊN (0..QuizCount). Người dùng tự báo, không phải bằng chứng.</summary>
    public int FirstTryCorrect { get; private set; }

    /// <summary>Số câu hỏi của bài lúc hoàn thành lần đầu (lấy từ danh mục, không từ client).</summary>
    public int QuizCount { get; private set; }

    /// <summary>Số lần bấm hoàn thành (≥ 1).</summary>
    public int Attempts { get; private set; }

    [BsonConstructor]
    public LessonProgress() { }
}
