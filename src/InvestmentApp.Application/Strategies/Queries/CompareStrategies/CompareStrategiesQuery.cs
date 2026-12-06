using InvestmentApp.Application.Common.Interfaces;
using MediatR;

namespace InvestmentApp.Application.Strategies.Queries.CompareStrategies;

/// <summary>
/// So sánh hiệu suất nhiều chiến lược của CHÍNH người gọi. Việc kiểm chủ nằm trong
/// <see cref="IStrategyPerformanceService.CompareStrategiesAsync"/> (từng id một, id lạ hoặc của người khác bị từ chối),
/// handler chỉ chuyển UserId của người gọi xuống.
/// </summary>
public class CompareStrategiesQuery : IRequest<IEnumerable<StrategyComparisonItem>>
{
    public string UserId { get; set; } = null!;
    public List<string> StrategyIds { get; set; } = new();
}

public class CompareStrategiesQueryHandler : IRequestHandler<CompareStrategiesQuery, IEnumerable<StrategyComparisonItem>>
{
    private readonly IStrategyPerformanceService _performanceService;

    public CompareStrategiesQueryHandler(IStrategyPerformanceService performanceService)
        => _performanceService = performanceService;

    public Task<IEnumerable<StrategyComparisonItem>> Handle(CompareStrategiesQuery request, CancellationToken cancellationToken)
        => _performanceService.CompareStrategiesAsync(request.StrategyIds, request.UserId, cancellationToken);
}
