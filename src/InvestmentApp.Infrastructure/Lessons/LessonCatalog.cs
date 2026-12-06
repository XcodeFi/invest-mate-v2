using System.Reflection;
using System.Text.Json;
using InvestmentApp.Application.Lessons;
using InvestmentApp.Infrastructure.Seed;

namespace InvestmentApp.Infrastructure.Lessons;

/// <summary>
/// Danh mục bài học nhúng (<c>lessons.vi.json</c>), nạp MỘT lần khi dựng (đăng ký singleton), không vào Mongo: đổi nội dung là một lần triển khai (ADR-0030).
/// File hỏng thì nổ ngay lúc khởi động chứ không để người dùng gặp trang trống.
/// </summary>
public sealed class LessonCatalog : ILessonCatalog
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly Dictionary<string, Lesson> _byId;

    public IReadOnlyList<Lesson> Lessons { get; }

    public LessonCatalog()
        : this(EmbeddedJson.Load<List<Lesson>>(Assembly.GetExecutingAssembly(), "lessons.vi.json", JsonOptions)
               ?? throw new InvalidOperationException("lessons.vi.json rỗng."))
    {
    }

    public LessonCatalog(IEnumerable<Lesson> lessons)
    {
        Lessons = lessons.OrderBy(l => l.Order).ToList();
        _byId = Lessons.ToDictionary(l => l.Id, StringComparer.Ordinal);
    }

    public Lesson? Find(string id) => id is not null && _byId.TryGetValue(id, out var l) ? l : null;
}
