using InvestmentApp.Application.Interfaces;
using InvestmentApp.Domain.ValueObjects;
using MediatR;

namespace InvestmentApp.Application.Fees.Queries.CalculateCustodyFees;

/// <summary>Phí lưu ký: đúng các lời gọi <see cref="IFeeCalculationService"/> mà <c>FeesController.CalculateCustodyFees</c> đang gọi.</summary>
public class CalculateCustodyFeesQuery : IRequest<CustodyFeesResult>
{
    public int StockCount { get; set; }
    public int BondCount { get; set; }
    public int Months { get; set; } = 1;
}

public record CustodyFeesResult(int StockCount, int BondCount, int Months, Money BaseCustodyFee, Money VAT, Money TotalFee);

public class CalculateCustodyFeesQueryHandler : IRequestHandler<CalculateCustodyFeesQuery, CustodyFeesResult>
{
    private readonly IFeeCalculationService _fees;
    public CalculateCustodyFeesQueryHandler(IFeeCalculationService fees) => _fees = fees;

    public Task<CustodyFeesResult> Handle(CalculateCustodyFeesQuery request, CancellationToken cancellationToken)
    {
        var custodyFee = _fees.CalculateCustodyFee(request.StockCount, request.BondCount, request.Months);
        var vat = _fees.CalculateVAT(custodyFee, "CustodyFee");
        var total = new Money(custodyFee.Amount + vat.Amount, custodyFee.Currency);
        return Task.FromResult(new CustodyFeesResult(request.StockCount, request.BondCount, request.Months, custodyFee, vat, total));
    }
}
