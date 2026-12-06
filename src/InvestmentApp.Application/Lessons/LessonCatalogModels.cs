namespace InvestmentApp.Application.Lessons;

/// <summary>
/// Một bước của bài học: <c>read</c> (Markdown), <c>quiz</c> (câu hỏi 2–4 lựa chọn, kèm lời giải) hoặc <c>try</c> ("Làm thử trên trang":
/// mở trang <see cref="Route"/> và chạy tour <see cref="TourId"/>; tour chưa có thì chỉ hiện đường dẫn). Các trường khác để null.
/// </summary>
public sealed record LessonStep(
    string Type, string? Markdown, string? Question, IReadOnlyList<string>? Options, int? AnswerIndex, string? Explain, string? TourId, string? Route)
{
    public const string Read = "read";
    public const string Quiz = "quiz";
    public const string Try = "try";
}

/// <summary>Bài học trong danh mục. <see cref="TopicId"/> là mã chủ đề trợ giúp (tên tệp trong assets/docs); <see cref="Kind"/> là <c>app</c> hoặc <c>concept</c>.</summary>
public sealed record Lesson(string Id, string TopicId, string Kind, int Order, string Title, int Minutes, IReadOnlyList<LessonStep> Steps)
{
    public int QuizCount => Steps.Count(s => s.Type == LessonStep.Quiz);
}

/// <summary>
/// Danh mục bài học: nguồn duy nhất cho giao diện và trợ lý (MCP). Nhúng trong bản dựng, KHÔNG nạp vào Mongo: đổi nội dung là một lần triển khai (ADR-0030).
/// </summary>
public interface ILessonCatalog
{
    IReadOnlyList<Lesson> Lessons { get; }
    Lesson? Find(string id);
}
