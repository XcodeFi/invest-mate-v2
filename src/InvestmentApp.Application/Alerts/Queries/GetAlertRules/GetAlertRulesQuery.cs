using InvestmentApp.Application.Interfaces;
using MediatR;

namespace InvestmentApp.Application.Alerts.Queries.GetAlertRules;

public class GetAlertRulesQuery : IRequest<IEnumerable<AlertRuleDto>>
{
    public string UserId { get; set; } = null!;
}

public class AlertRuleDto
{
    public string Id { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string AlertType { get; set; } = null!;
    public string Condition { get; set; } = null!;
    public decimal Threshold { get; set; }
    public string? PortfolioId { get; set; }
    public string? Symbol { get; set; }
    public string Channel { get; set; } = null!;
    public bool IsActive { get; set; }
    public DateTime? LastTriggeredAt { get; set; }
    public DateTime CreatedAt { get; set; }

    /// <summary>Còn lên đạn: false = đã bắn, cần theo dõi lại (rearm) mới bắn tiếp.</summary>
    public bool IsArmed { get; set; } = true;

    /// <summary>Lần kiểm tra gần nhất của job giá (UTC); vắng mặt = chưa kiểm tra lần nào.</summary>
    public DateTime? LastCheckedAt { get; set; }

    /// <summary>ok | stale (chưa có giá mới) | no_price (chưa có giá) | not_applicable; vắng mặt = chưa kiểm tra.</summary>
    public string? LastCheckNote { get; set; }
}

public class GetAlertRulesQueryHandler : IRequestHandler<GetAlertRulesQuery, IEnumerable<AlertRuleDto>>
{
    private readonly IAlertRuleRepository _alertRuleRepository;

    public GetAlertRulesQueryHandler(IAlertRuleRepository alertRuleRepository)
    {
        _alertRuleRepository = alertRuleRepository;
    }

    public async Task<IEnumerable<AlertRuleDto>> Handle(GetAlertRulesQuery request, CancellationToken cancellationToken)
    {
        var rules = await _alertRuleRepository.GetByUserIdAsync(request.UserId, cancellationToken);
        return rules.Select(r => new AlertRuleDto
        {
            Id = r.Id,
            Name = r.Name,
            AlertType = r.AlertType,
            Condition = r.Condition,
            Threshold = r.Threshold,
            PortfolioId = r.PortfolioId,
            Symbol = r.Symbol,
            Channel = r.EffectiveChannel,
            IsActive = r.IsActive,
            LastTriggeredAt = r.LastTriggeredAt,
            CreatedAt = r.CreatedAt,
            IsArmed = r.IsArmed,
            LastCheckedAt = r.LastCheckedAt,
            LastCheckNote = r.LastCheckNote
        });
    }
}
