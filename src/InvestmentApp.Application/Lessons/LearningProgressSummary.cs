namespace InvestmentApp.Application.Lessons;

public sealed record TopicProgress(string TopicId, int Done, int Total);
public sealed record NextLesson(string Id, string Title, string TopicId);
public sealed record LearningProgressDto(int Streak, int Done, int Total, IReadOnlyList<TopicProgress> Topics, NextLesson? NextLesson);

/// <summary>
/// Tóm tắt cho trợ lý: đã học/tổng theo chủ đề, chuỗi ngày, bài tiếp theo. Chỉ ĐỌC (hoàn thành bài cần người dùng trả lời trong giao diện).
/// <paramref name="topicId"/> chỉ thu hẹp danh sách chủ đề; chuỗi ngày, tổng và bài tiếp theo vẫn là của toàn bộ.
/// </summary>
public static class LearningProgressSummary
{
    public static LearningProgressDto From(LessonsOverviewDto overview, string? topicId)
    {
        var topics = overview.Lessons
            .GroupBy(l => l.TopicId)
            .Where(g => string.IsNullOrEmpty(topicId) || g.Key == topicId)
            .Select(g => new TopicProgress(g.Key, g.Count(l => l.Completed), g.Count()))
            .ToList();

        var next = overview.Lessons.FirstOrDefault(l => l.Id == overview.NextLessonId);
        return new LearningProgressDto(
            overview.Streak, overview.CompletedCount, overview.TotalCount, topics,
            next is null ? null : new NextLesson(next.Id, next.Title, next.TopicId));
    }
}
