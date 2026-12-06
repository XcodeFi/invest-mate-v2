using InvestmentApp.Application.Common;
using InvestmentApp.Application.Common.Interfaces;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Domain.Entities;
using MediatR;

namespace InvestmentApp.Application.TradePlans.Queries.GetOpenExitPlans;

/// <summary>
/// Kế hoạch Mua đang giữ vị thế (Đang chạy / Đã khớp, số đang giữ &gt; 0) của một danh mục + mã: danh sách để chọn khi ghi lệnh BÁN
/// (lệnh bán vào kế hoạch Mua là lần thoát của kế hoạch, FIFO #35 E1b). Cùng cổng với CreateTrade: số đang giữ lấy từ
/// <see cref="ReviewMetricsLoader"/>, không có công thức riêng.
/// </summary>
public class GetOpenExitPlansQuery : IRequest<List<OpenExitPlanDto>>
{
    public string UserId { get; set; } = null!;
    public string PortfolioId { get; set; } = null!;
    public string Symbol { get; set; } = null!;
}

public class OpenExitPlanDto
{
    public string PlanId { get; set; } = null!;
    public string Status { get; set; } = null!;
    public decimal EntryPrice { get; set; }
    public decimal OpenQuantity { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<OpenExitTargetDto> ExitTargets { get; set; } = new();
}

public class OpenExitTargetDto
{
    public int Level { get; set; }
    public decimal Price { get; set; }
    public string? Label { get; set; }
    public bool IsTriggered { get; set; }
}

public class GetOpenExitPlansQueryHandler : IRequestHandler<GetOpenExitPlansQuery, List<OpenExitPlanDto>>
{
    private readonly IPortfolioRepository _portfolioRepository;
    private readonly ITradePlanRepository _planRepository;
    private readonly ITradeRepository _tradeRepository;
    private readonly ICorporateActionRepository _corporateActionRepository;
    private readonly ICampaignReviewService _reviewService;

    public GetOpenExitPlansQueryHandler(
        IPortfolioRepository portfolioRepository, ITradePlanRepository planRepository, ITradeRepository tradeRepository,
        ICorporateActionRepository corporateActionRepository, ICampaignReviewService reviewService)
    {
        _portfolioRepository = portfolioRepository;
        _planRepository = planRepository;
        _tradeRepository = tradeRepository;
        _corporateActionRepository = corporateActionRepository;
        _reviewService = reviewService;
    }

    public async Task<List<OpenExitPlanDto>> Handle(GetOpenExitPlansQuery request, CancellationToken cancellationToken)
    {
        var portfolio = await _portfolioRepository.GetByIdAsync(request.PortfolioId, cancellationToken);
        if (portfolio == null || portfolio.UserId != request.UserId)
            throw new ArgumentException("Portfolio not found or access denied");

        var symbol = request.Symbol.Trim().ToUpperInvariant();
        var candidates = (await _planRepository.GetOpenByPortfolioIdAsync(request.PortfolioId, cancellationToken))
            .Where(p => p.UserId == request.UserId
                && string.Equals(p.Symbol, symbol, StringComparison.OrdinalIgnoreCase)
                // Hướng rỗng/null (kế hoạch cũ) là Mua, cùng luật với CreateTrade và RiskCalculationService: chỉ loại Bán.
                && !string.Equals(p.Direction, "Sell", StringComparison.OrdinalIgnoreCase)
                && p.Status is TradePlanStatus.InProgress or TradePlanStatus.Executed)
            .OrderBy(p => p.CreatedAt)
            .ToList();

        var result = new List<OpenExitPlanDto>();
        foreach (var plan in candidates)
        {
            var metrics = await ReviewMetricsLoader.ComputeAsync(
                plan, request.UserId, _tradeRepository, _portfolioRepository, _corporateActionRepository, _reviewService, cancellationToken);
            if (metrics.OpenQuantity is not > 0m) continue;

            result.Add(new OpenExitPlanDto
            {
                PlanId = plan.Id,
                Status = plan.Status.ToString(),
                EntryPrice = plan.EntryPrice,
                OpenQuantity = metrics.OpenQuantity.Value,
                CreatedAt = plan.CreatedAt,
                ExitTargets = (plan.ExitTargets ?? new()).OrderBy(t => t.Level)
                    .Select(t => new OpenExitTargetDto { Level = t.Level, Price = t.Price, Label = t.Label, IsTriggered = t.IsTriggered })
                    .ToList()
            });
        }
        return result;
    }
}
