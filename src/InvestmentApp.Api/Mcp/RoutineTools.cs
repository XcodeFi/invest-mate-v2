using System.ComponentModel;
using InvestmentApp.Application.DailyRoutines.Queries.GetDailyRoutineForAgent;
using MediatR;
using Microsoft.AspNetCore.Http;
using InvestmentApp.Application.DailyRoutines.Dtos;
using InvestmentApp.Application.DailyRoutines.Queries.GetRoutineHistory;
using InvestmentApp.Application.DailyRoutines.Queries.GetRoutineTemplates;
using InvestmentApp.Application.DailyRoutines.Queries.GetSuggestedTemplate;
using ModelContextProtocol.Server;

namespace InvestmentApp.Api.Mcp;

/// <summary>Routine hàng ngày trong app: agent chỉ ĐỌC để nhắc người dùng đúng việc, không tạo, không tick, không đổi mẫu.</summary>
[McpServerToolType]
public static class RoutineTools
{
    [McpServerTool(Name = "get_daily_routine", ReadOnly = true)]
    [Description("Routine hôm nay của người dùng (giờ Việt Nam): mẫu đang dùng, từng mục kèm nhóm, đường dẫn trong app, lý do ngắn (hint), bắt buộc hay tuỳ chọn, đã tick chưa và mục nào đã được tự xác nhận (hiện chỉ 'ghi tâm trạng hôm nay'; tự xác nhận không làm mục thành hoàn thành). exists = false nghĩa là người dùng CHƯA mở routine hôm nay: kết quả là bản xem trước của mẫu được gợi ý (onboarding lần đầu, crisis khi VN-Index giảm mạnh, thứ Hai nhà đầu tư tuần, thứ Ba đến thứ Sáu giao dịch viên ngày, cuối tuần review) và công cụ này không tạo gì. Ngày không có lệnh vẫn là ngày đủ: chỉ mục bắt buộc tính vào tiến độ và chuỗi. Chỉ đọc.")]
    public static async Task<DailyRoutineForAgentDto> GetDailyRoutine(IMediator mediator, IHttpContextAccessor http, CancellationToken ct)
        => await mediator.Send(new GetDailyRoutineForAgentQuery { UserId = http.GetUserId() }, ct);

    // ---- FIFO #27 R3a: đọc lịch sử và mẫu, không tạo, không tick, không đổi mẫu ----

    private const int DefaultHistoryDays = 30, MaxHistoryDays = 365;

    [McpServerTool(Name = "get_routine_history", ReadOnly = true)]
    [Description("Lịch sử hoàn thành routine của bạn trong N ngày gần nhất (mặc định 30, tối đa 365): tỷ lệ hoàn thành và chuỗi ngày.")]
    public static async Task<RoutineHistoryDto> GetRoutineHistory(
        IMediator mediator, IHttpContextAccessor http, CancellationToken ct,
        [Description("Số ngày, 1 đến 365 (bỏ trống = 30).")] int? days = null)
        => await mediator.Send(new GetRoutineHistoryQuery
        {
            UserId = http.GetUserId(),
            Days = Math.Clamp(days ?? DefaultHistoryDays, 1, MaxHistoryDays)
        }, ct);

    [McpServerTool(Name = "list_routine_templates", ReadOnly = true)]
    [Description("Các mẫu routine có sẵn và mẫu tuỳ chỉnh của bạn, kèm các mục của từng mẫu.")]
    public static async Task<IEnumerable<RoutineTemplateDto>> ListRoutineTemplates(
        IMediator mediator, IHttpContextAccessor http, CancellationToken ct)
        => await mediator.Send(new GetRoutineTemplatesQuery { UserId = http.GetUserId() }, ct);

    [McpServerTool(Name = "get_suggested_routine_template", ReadOnly = true)]
    [Description("Mẫu routine hệ thống gợi ý cho một ngày (giờ Việt Nam). Null nếu không có gợi ý.")]
    public static async Task<RoutineTemplateDto?> GetSuggestedRoutineTemplate(
        IMediator mediator, IHttpContextAccessor http, CancellationToken ct,
        [Description("Ngày cần gợi ý, YYYY-MM-DD (tuỳ chọn, mặc định hôm nay giờ Việt Nam).")] string? localDate = null)
        => await mediator.Send(new GetSuggestedTemplateQuery { UserId = http.GetUserId(), LocalDate = localDate }, ct);
}
