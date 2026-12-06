using System.ComponentModel;
using InvestmentApp.Application.InvestmentTree;
using MediatR;
using Microsoft.AspNetCore.Http;
using ModelContextProtocol.Server;

namespace InvestmentApp.Api.Mcp;

[McpServerToolType]
public static class InvestmentTreeTools
{
    [McpServerTool(Name = "get_investment_tree", ReadOnly = true)]
    [Description("Cây đầu tư của người dùng (mọi danh mục gộp lại), đúng các con số trang Cây đầu tư in ra: "
               + "lợi suất TWR 12 tháng và tháng này (đã loại nạp/rút, đơn vị phần trăm), VN-Index tháng này, "
               + "số cành (kế hoạch đã thực hiện trong 12 tháng), rễ (bài học, review, review lỗ), lá (điểm kỷ luật, số ngày chăm trong 14 ngày), "
               + "trái ngọt/trái rụng theo tháng-quý-năm, trái xanh (vị thế đang lãi), mã cắt lỗ bị bỏ qua, trạng thái dữ liệu (Seedling/Young/Growing, dữ liệu cũ) "
               + "và một gợi ý duy nhất. MtdSuspect/Twr12mSuspect = true khi lợi suất tương ứng thấp hơn −100% (người chỉ mua không thể lỗ quá mức đó): "
               + "số vẫn được trả nguyên, nhưng là dữ liệu nạp/rút/snapshot lệch, đừng suy ra kết luận từ nó. Chỉ đọc, KHÔNG phải lời khuyên mua bán.")]
    public static async Task<InvestmentTreeDto> GetInvestmentTree(
        IMediator mediator, IHttpContextAccessor http, CancellationToken ct)
        => await mediator.Send(new GetInvestmentTreeQuery { UserId = http.GetUserId() }, ct);
}
