using InvestmentApp.Application.Interfaces;
using InvestmentApp.Domain.Entities;
using InvestmentApp.Domain.ValueObjects;
using MediatR;

namespace InvestmentApp.Application.Fees.Queries.CalculateTransferFees;

/// <summary>Phí chuyển nhượng: đúng các lời gọi <see cref="IFeeCalculationService"/> mà <c>FeesController.CalculateTransferFees</c> đang gọi.</summary>
public class CalculateTransferFeesQuery : IRequest<TransferFeesResult>
{
    public decimal TransferAmount { get; set; }
    public string? Currency { get; set; }
    public SecurityType SecurityType { get; set; } = SecurityType.Stock;
}

public record TransferFeesResult(Money TransferAmount, SecurityType SecurityType, Money BaseTransferFee, Money VAT, Money TotalFee);

public class CalculateTransferFeesQueryHandler : IRequestHandler<CalculateTransferFeesQuery, TransferFeesResult>
{
    private readonly IFeeCalculationService _fees;
    public CalculateTransferFeesQueryHandler(IFeeCalculationService fees) => _fees = fees;

    public Task<TransferFeesResult> Handle(CalculateTransferFeesQuery request, CancellationToken cancellationToken)
    {
        var transferAmount = new Money(request.TransferAmount, request.Currency ?? "VND");
        var transferFee = _fees.CalculateTransferFee(transferAmount, request.SecurityType);
        var vat = _fees.CalculateVAT(transferFee, "TransferFee");
        var total = new Money(transferFee.Amount + vat.Amount, transferAmount.Currency);
        return Task.FromResult(new TransferFeesResult(transferAmount, request.SecurityType, transferFee, vat, total));
    }
}
