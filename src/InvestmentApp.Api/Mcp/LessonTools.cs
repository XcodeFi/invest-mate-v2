using System.ComponentModel;
using InvestmentApp.Application.Lessons;
using MediatR;
using Microsoft.AspNetCore.Http;
using ModelContextProtocol.Server;

namespace InvestmentApp.Api.Mcp;

/// <summary>
/// Tiến độ bài học của người dùng (ADR-0030). CHỈ ĐỌC: hoàn thành một bài cần người dùng tự trả lời các câu hỏi trong giao diện,
/// nên không có công cụ ghi (khai ở danh sách loại trừ của rà soát MCP).
/// </summary>
[McpServerToolType]
public static class LessonTools
{
    [McpServerTool(Name = "get_learning_progress", ReadOnly = true)]
    [Description("Tiến độ học của người dùng trong phần Bài học của ứng dụng: số bài đã xong trên tổng số theo từng chủ đề trợ giúp, chuỗi ngày học (ngày lịch giờ Việt Nam liên tiếp có ít nhất một bài xong, tính đến hôm nay hoặc hôm qua) và bài tiếp theo (tên + mã, bài đầu tiên chưa xong theo thứ tự). Chỉ đọc: bài học chỉ hoàn thành được khi người dùng tự trả lời trong giao diện. Có thể lọc danh sách chủ đề bằng topicId (tên chủ đề trợ giúp, ví dụ quan-ly-rui-ro); chuỗi ngày, tổng và bài tiếp theo luôn tính trên toàn bộ.")]
    public static async Task<LearningProgressDto> GetLearningProgress(
        IMediator mediator, IHttpContextAccessor http, CancellationToken ct,
        // topicId phải nằm SAU ct và có `= null`: nullable một mình không đủ để schema đánh dấu optional.
        [Description("Chỉ liệt kê chủ đề này (mã chủ đề trợ giúp, ví dụ quan-ly-rui-ro). Bỏ trống: mọi chủ đề.")] string? topicId = null)
    {
        var overview = await mediator.Send(new GetLessonsQuery { UserId = http.GetUserId() }, ct);
        return LearningProgressSummary.From(overview, topicId?.Trim());
    }
}
