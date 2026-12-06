using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.TradePlans.Services;
using MediatR;

namespace InvestmentApp.Application.Trades.Commands.LinkTradeToPlan;

public class LinkTradeToPlanCommand : IRequest<bool>
{
    public string TradeId { get; set; } = null!;
    public string PlanId { get; set; } = null!;
    public string UserId { get; set; } = null!;
}

public class LinkTradeToPlanCommandHandler : IRequestHandler<LinkTradeToPlanCommand, bool>
{
    private readonly ITradeRepository _tradeRepository;
    private readonly ITradePlanRepository _tradePlanRepository;
    private readonly IPortfolioRepository _portfolioRepository;
    private readonly PlanSnapshotCapture? _capture;

    public LinkTradeToPlanCommandHandler(
        ITradeRepository tradeRepository,
        ITradePlanRepository tradePlanRepository,
        IPortfolioRepository portfolioRepository,
        PlanSnapshotCapture? capture = null)
    {
        _capture = capture;
        _tradeRepository = tradeRepository;
        _tradePlanRepository = tradePlanRepository;
        _portfolioRepository = portfolioRepository;
    }

    public async Task<bool> Handle(LinkTradeToPlanCommand request, CancellationToken cancellationToken)
    {
        var trade = await _tradeRepository.GetByIdAsync(request.TradeId, cancellationToken);
        if (trade == null) return false;

        // Verify user owns this trade's portfolio
        var portfolio = await _portfolioRepository.GetByIdAsync(trade.PortfolioId, cancellationToken);
        if (portfolio == null || portfolio.UserId != request.UserId) return false;

        var plan = await _tradePlanRepository.GetByIdAsync(request.PlanId, cancellationToken);
        if (plan == null || plan.UserId != request.UserId) return false;

        // Cùng chuỗi và cùng kiểm tra với CreateTrade(PlanId): chạy trong bộ nhớ TRƯỚC khi ghi để không còn trạng thái dở
        // (lệnh đã gắn kế hoạch nhưng kế hoạch từ chối chuyển).
        PlanFillChain.EnsureMatches(plan, trade.PortfolioId, trade.Symbol, trade.TradeType, null);
        var planChanged = plan.TradeId == null && plan.TradeIds?.Contains(trade.Id) != true;
        if (planChanged)
            await new PlanFillChain(_capture).ApplyAsync(plan, trade.Id, null, trade.Price, cancellationToken);

        // Link trade → plan
        trade.LinkTradePlan(plan.Id);
        await _tradeRepository.UpdateAsync(trade, cancellationToken);

        if (planChanged)
            await _tradePlanRepository.UpdateAsync(plan, cancellationToken);

        return true;
    }
}
