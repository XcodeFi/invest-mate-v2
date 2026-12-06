using System.ComponentModel;
using InvestmentApp.Application.PersonalFinance.Dtos;
using InvestmentApp.Application.PersonalFinance.Queries.GetFinancialProfile;
using InvestmentApp.Application.PersonalFinance.Queries.GetGoldPrices;
using MediatR;
using Microsoft.AspNetCore.Http;
using ModelContextProtocol.Server;

namespace InvestmentApp.Api.Mcp;

/// <summary>Tài chính cá nhân (chỉ đọc): hồ sơ tài chính của chính người gọi và giá vàng công khai. Cùng query với PersonalFinanceController.</summary>
[McpServerToolType]
public static class PersonalFinanceTools
{
    [McpServerTool(Name = "get_financial_profile", ReadOnly = true)]
    [Description("Hồ sơ tài chính cá nhân của bạn (thu nhập, chi tiêu, mục tiêu...). Null nếu bạn chưa thiết lập.")]
    public static async Task<FinancialProfileDto?> GetFinancialProfile(
        IMediator mediator, IHttpContextAccessor http, CancellationToken ct)
        => await mediator.Send(new GetFinancialProfileQuery { UserId = http.GetUserId() }, ct);

    [McpServerTool(Name = "get_gold_prices", ReadOnly = true)]
    [Description("Giá vàng hiện tại theo loại (mua vào, bán ra, đơn vị đồng/lượng). Dữ liệu công khai.")]
    public static async Task<IReadOnlyList<GoldPriceDto>> GetGoldPrices(IMediator mediator, CancellationToken ct)
        => await mediator.Send(new GetGoldPricesQuery(), ct);
}
