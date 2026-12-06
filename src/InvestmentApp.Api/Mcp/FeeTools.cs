using System.ComponentModel;
using InvestmentApp.Application.Fees.Queries.CalculateCustodyFees;
using InvestmentApp.Application.Fees.Queries.CalculateTransferFees;
using InvestmentApp.Domain.Entities;
using MediatR;
using ModelContextProtocol.Server;

namespace InvestmentApp.Api.Mcp;

/// <summary>Máy tính phí lưu ký và chuyển nhượng (chỉ tính, không ghi gì). Cùng lời gọi dịch vụ phí với FeesController.</summary>
[McpServerToolType]
public static class FeeTools
{
    [McpServerTool(Name = "calculate_custody_fees", ReadOnly = true)]
    [Description("Tính phí lưu ký chứng khoán: phí gốc, VAT và tổng, theo số cổ phiếu, số trái phiếu và số tháng (bỏ trống months = 1). Chỉ tính toán.")]
    public static async Task<CustodyFeesResult> CalculateCustodyFees(
        [Description("Số cổ phiếu lưu ký.")] int stockCount,
        [Description("Số trái phiếu lưu ký.")] int bondCount,
        IMediator mediator, CancellationToken ct,
        [Description("Số tháng (tuỳ chọn, mặc định 1).")] int? months = null)
        => await mediator.Send(new CalculateCustodyFeesQuery { StockCount = stockCount, BondCount = bondCount, Months = months ?? 1 }, ct);

    [McpServerTool(Name = "calculate_transfer_fees", ReadOnly = true)]
    [Description("Tính phí chuyển nhượng chứng khoán: phí gốc, VAT và tổng, theo giá trị chuyển và loại chứng khoán (Stock, Bond, ETF, Derivative, Fund; bỏ trống = Stock). transferAmount phải lớn hơn 0. Tiền tệ VND. Chỉ tính toán.")]
    public static async Task<TransferFeesResult> CalculateTransferFees(
        [Description("Giá trị chuyển nhượng (VND), lớn hơn 0.")] decimal transferAmount,
        IMediator mediator, CancellationToken ct,
        [Description("Loại chứng khoán: Stock, Bond, ETF, Derivative hoặc Fund (tuỳ chọn, mặc định Stock).")] string? security = null)
    {
        if (transferAmount <= 0) throw new ArgumentException("transferAmount phải lớn hơn 0.", nameof(transferAmount));
        var type = SecurityType.Stock;
        if (!string.IsNullOrWhiteSpace(security) && (!Enum.TryParse(security.Trim(), ignoreCase: true, out type) || !Enum.IsDefined(type)))
            throw new ArgumentException($"security \"{security}\" không hợp lệ. Dùng một trong: {string.Join(", ", Enum.GetNames<SecurityType>())}.", nameof(security));
        return await mediator.Send(new CalculateTransferFeesQuery { TransferAmount = transferAmount, SecurityType = type }, ct);
    }
}
