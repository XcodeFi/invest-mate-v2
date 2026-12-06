using InvestmentApp.Application.Interfaces;
using MediatR;

namespace InvestmentApp.Application.Analytics.Queries.GetHouseholdPerformance;

/// <summary>TWR + CAGR gộp mọi danh mục của CHÍNH người gọi: chuyển 1:1 sang <see cref="ICashFlowAdjustedReturnService.GetHouseholdReturnSummaryAsync"/> như controller.</summary>
public class GetHouseholdPerformanceQuery : IRequest<HouseholdReturnSummary>
{
    public string UserId { get; set; } = null!;
}

public class GetHouseholdPerformanceQueryHandler : IRequestHandler<GetHouseholdPerformanceQuery, HouseholdReturnSummary>
{
    private readonly ICashFlowAdjustedReturnService _service;
    public GetHouseholdPerformanceQueryHandler(ICashFlowAdjustedReturnService service) => _service = service;

    public Task<HouseholdReturnSummary> Handle(GetHouseholdPerformanceQuery request, CancellationToken cancellationToken)
        => _service.GetHouseholdReturnSummaryAsync(request.UserId, cancellationToken);
}
