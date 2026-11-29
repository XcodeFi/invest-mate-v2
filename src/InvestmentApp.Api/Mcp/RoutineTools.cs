using System.ComponentModel;
using InvestmentApp.Application.DailyRoutines.Queries.GetDailyRoutineForAgent;
using MediatR;
using Microsoft.AspNetCore.Http;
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
}
