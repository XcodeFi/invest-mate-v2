using System.ComponentModel;
using InvestmentApp.Api.Controllers;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.Portfolios.Queries.GetAllPortfolios;
using InvestmentApp.Application.Trades.Commands.CreateTrade;
using InvestmentApp.Application.Trades.Queries.GetLastTradeActivity;
using InvestmentApp.Application.Trades.Queries.GetTradesByPortfolio;
using MediatR;
using Microsoft.AspNetCore.Http;
using ModelContextProtocol.Server;

namespace InvestmentApp.Api.Mcp;

[McpServerToolType]
public static class TradeTools
{
    [McpServerTool(Name = "calculate_fees", ReadOnly = true)]
    [Description("Ước tính phí + thuế cho một lệnh (BUY/SELL). Không ghi dữ liệu.")]
    public static FeeCalculationResponse CalculateFees(
        [Description("Loại lệnh: BUY hoặc SELL.")] string tradeType,
        [Description("Khối lượng.")] decimal quantity,
        [Description("Giá mỗi cổ phiếu (VND).")] decimal price,
        IFeeCalculationService feeService)
        => AgentTradeFeeCalculator.Calculate(feeService, tradeType, quantity, price);

    /// <summary>Trần số lệnh mỗi trang: REST không chặn, nhưng agent không cần kéo cả sổ lệnh vào một câu trả lời.</summary>
    private const int MaxTradesPageSize = 100;
    private const int DefaultTradesPageSize = 20;

    [McpServerTool(Name = "list_trades", ReadOnly = true)]
    [Description("Liệt kê lệnh đã ghi của một danh mục, mới nhất trước, có phân trang (items, totalCount, page, pageSize, totalPages). Danh mục không tồn tại hoặc không thuộc chủ khóa cho danh sách rỗng, giống REST. Lọc theo mã và loại lệnh (BUY/SELL, loại không hợp lệ thì bỏ qua lọc loại).")]
    public static async Task<TradeListDto> ListTrades(
        [Description("ID danh mục (lấy từ list_portfolios).")] string portfolioId,
        IMediator mediator, IHttpContextAccessor http, CancellationToken ct,
        [Description("Chỉ lấy lệnh của mã này, ví dụ FPT (tuỳ chọn).")] string? symbol = null,
        [Description("BUY hoặc SELL (tuỳ chọn).")] string? tradeType = null,
        [Description("Trang, từ 1 (tuỳ chọn, mặc định 1).")] int? page = null,
        [Description("Số lệnh mỗi trang, 1–100 (tuỳ chọn, mặc định 20).")] int? pageSize = null)
        => await mediator.Send(new GetTradesByPortfolioQuery
        {
            PortfolioId = portfolioId,
            UserId = http.GetUserId(),
            Symbol = symbol,
            TradeType = tradeType,
            Page = Math.Max(1, page ?? 1),
            PageSize = Math.Clamp(pageSize ?? DefaultTradesPageSize, 1, MaxTradesPageSize)
        }, ct);

    [McpServerTool(Name = "get_last_trade_activity", ReadOnly = true)]
    [Description("Ngày đặt lệnh gần nhất của chủ khóa (trên mọi danh mục) và số ngày lịch Việt Nam kể từ đó. Cả hai vắng mặt khi chưa có lệnh nào (không phải 0 ngày).")]
    public static async Task<LastTradeActivityDto> GetLastTradeActivity(
        IMediator mediator, IHttpContextAccessor http, CancellationToken ct)
        => await mediator.Send(new GetLastTradeActivityQuery { UserId = http.GetUserId() }, ct);

    [McpServerTool(Name = "create_trade", Destructive = true)]
    [Description("Ghi một lệnh thật. Bỏ trống portfolioId để tự chọn (khi chỉ có 1 danh mục); bỏ trống fee/tax để tự tính (fee KHÔNG gồm thuế). Truyền planId (và lotNumber cho kế hoạch nhiều lô) để ghi lệnh VÀ chuyển kế hoạch trong một lời gọi — lệnh phải cùng danh mục và cùng mã với kế hoạch; sai thì không ghi gì. Lệnh SELL với planId của kế hoạch Mua là lần THOÁT của kế hoạch đó (kế hoạch phải đang giữ vị thế, số bán không vượt số đang giữ, trạng thái kế hoạch giữ nguyên).")]
    public static async Task<string> CreateTrade(
        [Description("Mã chứng khoán.")] string symbol,
        [Description("Loại lệnh: BUY hoặc SELL.")] string tradeType,
        [Description("Khối lượng.")] decimal quantity,
        [Description("Giá mỗi cổ phiếu (VND).")] decimal price,
        IMediator mediator, IFeeCalculationService feeService, IHttpContextAccessor http, CancellationToken ct,
        [Description("ID danh mục. Bỏ trống = tự chọn nếu chỉ 1 danh mục.")] string? portfolioId = null,
        [Description("Phí môi giới (VND). Bỏ trống = tự tính.")] decimal? fee = null,
        [Description("Thuế TNCN (VND). Bỏ trống = tự tính.")] decimal? tax = null,
        [Description("Ngày giao dịch (bỏ trống = hôm nay).")] DateTime? tradeDate = null,
        [Description("ID kế hoạch giao dịch cần chuyển trạng thái bằng lệnh này (bỏ trống = lệnh tự do).")] string? planId = null,
        [Description("Số lô của kế hoạch nhiều lô được khớp bằng lệnh này (chỉ dùng cùng planId, lệnh BUY).")] int? lotNumber = null,
        [Description("Chỉ cho lệnh SELL kèm planId của kế hoạch Mua: số mốc chốt lời (level) mà lệnh này kích hoạt. Bỏ trống = thoát không gắn mốc.")] int? exitLevel = null)
    {
        var userId = http.GetUserId();

        if (string.IsNullOrWhiteSpace(portfolioId))
        {
            var portfolios = await mediator.Send(new GetAllPortfoliosQuery { UserId = userId }, ct);
            if (portfolios.Count == 0)
                throw new InvalidOperationException("Chưa có danh mục nào — tạo danh mục trước khi ghi lệnh.");
            if (portfolios.Count > 1)
                throw new InvalidOperationException(
                    "Có nhiều danh mục — cần chỉ định portfolioId. Danh mục: " +
                    string.Join(", ", portfolios.Select(p => $"{p.Name} ({p.Id})")));
            portfolioId = portfolios[0].Id;
        }

        var resolvedFee = fee ?? 0m;
        var resolvedTax = tax ?? 0m;
        if (fee is null || tax is null)
        {
            var calc = AgentTradeFeeCalculator.Calculate(feeService, tradeType, quantity, price);
            // Fee = broker cost only (TransactionFee + VAT); Tax stored SEPARATELY (ADR-0006) — no double-count.
            if (fee is null) resolvedFee = calc.TransactionFee + calc.Vat;
            if (tax is null) resolvedTax = calc.Breakdown.Tax;
        }

        return await mediator.Send(new CreateTradeCommand
        {
            UserId = userId, Origin = "AI_AGENT", PortfolioId = portfolioId,
            Symbol = symbol, TradeType = tradeType, Quantity = quantity, Price = price,
            Fee = resolvedFee, Tax = resolvedTax, TradeDate = tradeDate,
            PlanId = planId, LotNumber = lotNumber, ExitLevel = exitLevel
        }, ct);
    }
}
