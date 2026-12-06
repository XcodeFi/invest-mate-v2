using System.Text.Json.Serialization;
using InvestmentApp.Application.Common;
using InvestmentApp.Application.Common.Interfaces;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.TradePlans.Services;
using InvestmentApp.Domain.Entities;
using MediatR;

namespace InvestmentApp.Application.Trades.Commands.CreateTrade;

public class CreateTradeCommand : IRequest<string>
{
    [JsonIgnore] public string UserId { get; set; } = null!;   // server-set từ sub; dùng để kiểm sở hữu portfolio
    [JsonIgnore] public string? Origin { get; set; }           // "AI_AGENT" khi tạo qua agent surface (audit)
    public string PortfolioId { get; set; } = null!;
    public string Symbol { get; set; } = null!;
    public string TradeType { get; set; } = null!;
    public decimal Quantity { get; set; }
    public decimal Price { get; set; }
    /// <summary>Phí môi giới (VND, không gồm thuế). Bỏ trống ở REST/MCP = tự tính; gửi 0 = giữ 0.</summary>
    public decimal? Fee { get; set; }
    /// <summary>Thuế TNCN (VND), lưu riêng khỏi Fee (ADR-0006). Bỏ trống ở REST/MCP = tự tính.</summary>
    public decimal? Tax { get; set; }
    public DateTime? TradeDate { get; set; }
    /// <summary>Ghi lệnh VÀ chuyển kế hoạch này trong một lời gọi (E1). Bỏ trống = lệnh tự do như trước.</summary>
    public string? PlanId { get; set; }
    /// <summary>Lô của kế hoạch nhiều lô được khớp bằng lệnh này (chỉ dùng cùng PlanId).</summary>
    public int? LotNumber { get; set; }
    /// <summary>Chỉ với lệnh BÁN vào kế hoạch Mua: mốc chốt lời (Level) mà lệnh này kích hoạt. Bỏ trống = thoát không gắn mốc.</summary>
    public int? ExitLevel { get; set; }
}

public class CreateTradeCommandHandler : IRequestHandler<CreateTradeCommand, string>
{
    private readonly ITradeRepository _tradeRepository;
    private readonly IPortfolioRepository _portfolioRepository;
    private readonly IAuditService _auditService;
    private readonly ITradePlanRepository? _planRepository;
    private readonly PlanFillChain? _fillChain;
    private readonly ICorporateActionRepository? _corporateActionRepository;
    private readonly ICampaignReviewService? _reviewService;

    public CreateTradeCommandHandler(
        ITradeRepository tradeRepository,
        IPortfolioRepository portfolioRepository,
        IAuditService auditService,
        ITradePlanRepository? planRepository = null,
        PlanFillChain? fillChain = null,
        ICorporateActionRepository? corporateActionRepository = null,
        ICampaignReviewService? reviewService = null)
    {
        _corporateActionRepository = corporateActionRepository;
        _reviewService = reviewService;
        _planRepository = planRepository;
        _fillChain = fillChain;
        _tradeRepository = tradeRepository;
        _portfolioRepository = portfolioRepository;
        _auditService = auditService;
    }

    public async Task<string> Handle(CreateTradeCommand request, CancellationToken cancellationToken)
    {
        // Validate portfolio exists and belongs to user
        var portfolio = await _portfolioRepository.GetByIdAsync(request.PortfolioId, cancellationToken);
        if (portfolio == null)
            throw new InvalidOperationException("Portfolio not found");

        if (portfolio.UserId != request.UserId)
            throw new UnauthorizedAccessException("Not authorized to create a trade in this portfolio");

        // Parse trade type
        if (!Enum.TryParse<TradeType>(request.TradeType, true, out var tradeType))
            throw new ArgumentException("Invalid trade type");

        var trade = new Trade(
            request.PortfolioId,
            request.Symbol,
            tradeType,
            request.Quantity,
            request.Price,
            request.Fee ?? 0m,
            request.Tax ?? 0m,
            request.TradeDate);

        // E1: kiểm và chuyển kế hoạch HOÀN TOÀN trong bộ nhớ trước khi ghi gì. Kế hoạch không có / của người khác cho cùng một
        // phản hồi 404; sai danh mục/mã/hướng/lô → 400; chuyển trạng thái không hợp lệ → 409. Chưa ghi gì thì lỗi không để lại dấu vết.
        TradePlan? plan = null;
        if (!string.IsNullOrWhiteSpace(request.PlanId))
        {
            if (_planRepository == null || _fillChain == null)
                throw new InvalidOperationException("Plan linking is not available");
            plan = await _planRepository.GetByIdAsync(request.PlanId, cancellationToken);
            if (plan == null || plan.UserId != request.UserId)
                throw new KeyNotFoundException($"Trade plan {request.PlanId} not found");
            var isExit = tradeType == TradeType.SELL && !string.Equals(plan.Direction, "Sell", StringComparison.OrdinalIgnoreCase);
            PlanFillChain.EnsureMatches(plan, request.PortfolioId, request.Symbol, tradeType, request.LotNumber, allowExit: true);
            if (isExit)
            {
                if (request.LotNumber != null) throw new ArgumentException("Lô chỉ dùng cho lệnh mua của kế hoạch.");
                await RecordExitAsync(plan, trade, request, cancellationToken);
            }
            else
            {
                if (request.ExitLevel != null) throw new ArgumentException("Mốc chốt lời chỉ dùng cho lệnh bán vào kế hoạch Mua.");
                await _fillChain.ApplyAsync(plan, trade.Id, request.LotNumber, request.Price, cancellationToken);
            }
            trade.LinkTradePlan(plan.Id);
        }

        await _tradeRepository.AddAsync(trade, cancellationToken);

        // Update portfolio with new trade
        portfolio.AddTrade(trade);
        await _portfolioRepository.UpdateAsync(portfolio, cancellationToken);

        if (plan != null)
        {
            try
            {
                await _planRepository!.UpdateAsync(plan, cancellationToken);
            }
            catch
            {
                // Không có giao dịch Mongo: lưu kế hoạch lỗi thì gỡ lệnh vừa ghi để không còn lệnh mồ côi, rồi ném lại lỗi gốc.
                try
                {
                    await _tradeRepository.DeleteAsync(trade.Id, CancellationToken.None);
                    portfolio.RemoveTrade(trade.Id);
                    await _portfolioRepository.UpdateAsync(portfolio, CancellationToken.None);
                }
                catch { /* bù trừ tốt nhất có thể; lỗi gốc mới là thứ cần báo */ }
                throw;
            }
        }

        await _auditService.LogAsync(new AuditEntry
        {
            UserId = portfolio.UserId,
            Action = "CREATE_TRADE",
            EntityId = trade.Id,
            Metadata = new
            {
                request.Symbol,
                request.TradeType,
                request.Quantity,
                request.Price,
                request.Fee,
                request.Tax,
                request.PlanId,
                request.LotNumber,
                request.ExitLevel,
                Source = request.Origin ?? "USER"
            }
        }, cancellationToken);

        return trade.Id;
    }

    /// <summary>
    /// SELL vào kế hoạch Mua = lần THOÁT của kế hoạch (chủ chốt, FIFO #35): gắn lệnh vào kế hoạch, trạng thái giữ nguyên.
    /// Kế hoạch phải đang giữ vị thế (InProgress/Executed) và số bán không vượt số đang giữ. Số đang giữ lấy từ ĐÚNG đường của
    /// báo cáo review (PositionBuilder qua ReviewMetricsLoader, đã điều chỉnh sự kiện quyền), không có công thức MUA−BÁN riêng.
    /// Hai lệnh bán đồng thời cùng thấy số đang giữ cũ: chấp nhận, sổ lệnh vẫn đúng và review đánh dấu bán vượt.
    /// </summary>
    private async Task RecordExitAsync(TradePlan plan, Trade trade, CreateTradeCommand request, CancellationToken ct)
    {
        switch (plan.Status)
        {
            case TradePlanStatus.Draft:
            case TradePlanStatus.Ready:
                throw new ArgumentException("Kế hoạch chưa có vị thế để ghi nhận lệnh bán (chưa có lệnh mua nào khớp vào kế hoạch).");
            case TradePlanStatus.Cancelled:
                throw new ArgumentException("Kế hoạch đã hủy, chưa có vị thế để ghi nhận lệnh bán.");
            case TradePlanStatus.Reviewed:
                throw new ArgumentException("Kế hoạch đã review nên không ghi thêm lệnh thoát được.");
        }

        if (_reviewService == null || _corporateActionRepository == null)
            throw new InvalidOperationException("Exit recording is not available");
        var metrics = await ReviewMetricsLoader.ComputeAsync(
            plan, request.UserId, _tradeRepository, _portfolioRepository, _corporateActionRepository, _reviewService, ct);
        var open = metrics.OpenQuantity ?? 0m;
        if (open <= 0m || trade.Quantity > open)
            throw new ArgumentException($"Số lượng bán ({trade.Quantity:0.####}) vượt số đang giữ của kế hoạch ({open:0.####}).");

        if (request.ExitLevel is { } level) plan.TriggerExitTarget(level, trade.Id);
        else plan.RecordExit(trade.Id);
    }
}