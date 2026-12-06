using InvestmentApp.Application.Common.Interfaces;
using MediatR;

namespace InvestmentApp.Application.Analytics.Queries.GetBankRates;

/// <summary>Lãi suất ngân hàng cao nhất theo kỳ hạn (dữ liệu công khai): chuyển 1:1 sang <see cref="IBankRateProvider.GetTopRatesAsync"/> như controller.</summary>
public class GetBankRatesQuery : IRequest<BankRateSnapshot> { }

public class GetBankRatesQueryHandler : IRequestHandler<GetBankRatesQuery, BankRateSnapshot>
{
    private readonly IBankRateProvider _provider;
    public GetBankRatesQueryHandler(IBankRateProvider provider) => _provider = provider;

    public Task<BankRateSnapshot> Handle(GetBankRatesQuery request, CancellationToken cancellationToken)
        => _provider.GetTopRatesAsync(cancellationToken);
}
