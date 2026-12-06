namespace InvestmentApp.Application.InvestmentTree;

public sealed record OverduePlanRef(string Id, string Symbol);

public sealed record TreeSuggestionInputs(
    IReadOnlyList<string> BreachedSymbols,
    int PendingReviewTradeCount,
    OverduePlanRef? OverduePlan,
    bool TodayRoutineDone,
    string? NextLessonId);

/// <summary>Đúng một gợi ý, mục khớp đầu tiên thắng. Chỉ trỏ tới màn hình có sẵn, không khuyên mua bán.</summary>
public static class TreeSuggestionPicker
{
    public static TreeSuggestionDto Pick(TreeSuggestionInputs i)
    {
        if (i.BreachedSymbols.Count > 0)
            return new TreeSuggestionDto { Code = "stop-loss", Text = "Xử lý cắt lỗ đang bị vượt", Route = "/dashboard" };
        if (i.PendingReviewTradeCount > 0)
            return new TreeSuggestionDto { Code = "post-trade-review", Text = $"Viết nhận xét cho {i.PendingReviewTradeCount} lệnh đã đóng", Route = "/pending-reviews" };
        if (i.OverduePlan != null)
            return new TreeSuggestionDto { Code = "plan-review", Text = $"Review kế hoạch {i.OverduePlan.Symbol}", Route = "/trade-plan" };
        if (!i.TodayRoutineDone)
            return new TreeSuggestionDto { Code = "routine", Text = "Hoàn thành thói quen hôm nay", Route = "/daily-routine" };
        if (!string.IsNullOrEmpty(i.NextLessonId))
            return new TreeSuggestionDto { Code = "lesson", Text = "Học bài tiếp theo", Route = $"/help/lessons/{i.NextLessonId}" };
        return new TreeSuggestionDto { Code = "steady", Text = "Cây đang ổn — cứ chăm đều", Route = null };
    }
}
