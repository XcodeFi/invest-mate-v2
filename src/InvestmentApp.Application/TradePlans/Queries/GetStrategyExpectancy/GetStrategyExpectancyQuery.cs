using InvestmentApp.Application.Interfaces;
using InvestmentApp.Domain.Entities;
using InvestmentApp.Domain.Services;
using MediatR;

namespace InvestmentApp.Application.TradePlans.Queries.GetStrategyExpectancy;

/// <summary>
/// Kỳ vọng theo R của các chiến dịch ĐÃ ĐÓNG (kế hoạch đã review), nhóm theo chiến lược của kế hoạch.
/// Chỉ lệnh mua; kế hoạch không tính được R (thiếu rủi ro ban đầu) bị loại khỏi mẫu chứ không tính 0R.
/// Số liệu cũ theo lệnh (win rate/expectancy theo tiền) giữ nguyên ở nơi khác.
/// </summary>
public class GetStrategyExpectancyQuery : IRequest<StrategyExpectancyDto>
{
    public string UserId { get; set; } = null!;

    /// <summary>Loại các kế hoạch Experiment đã khoá TRƯỚC lần khớp (đầu vào của Kelly). Mặc định false: thống kê kỳ vọng vẫn gồm mọi lệnh.</summary>
    public bool ExcludeLockedExperiments { get; set; }
}

public class StrategyExpectancyDto
{
    /// <summary>Tất cả chiến dịch đã đóng của người dùng (gồm cả nhóm không gắn chiến lược).</summary>
    public ExpectancyStatsDto Total { get; set; } = new();
    public List<ExpectancyStatsDto> Strategies { get; set; } = new();

    /// <summary>
    /// Cùng các chiến dịch đã đóng của <see cref="Total"/>, tách theo việc đã qua cổng kỳ vọng lúc chốt như thế nào
    /// (qua cổng, vượt cổng có lý do, bỏ qua cổng, không có dữ liệu cổng). Tổng bốn nhóm bằng <c>Total.N</c>.
    /// </summary>
    public EvStatusBreakdownDto EvStatus { get; set; } = new();
}

/// <summary>Thống kê theo R của một nhóm trạng thái cổng kỳ vọng. Nhóm rỗng: n = 0, các số còn lại vắng mặt (không phải 0).</summary>
public class EvStatusBucketDto
{
    public int N { get; set; }
    public int Wins { get; set; }
    public int Losses { get; set; }
    public int Draws { get; set; }

    /// <summary>Thắng / (thắng + thua), hoà không tính; vắng mặt khi chưa có lệnh thắng hay thua.</summary>
    public decimal? WinRate { get; set; }

    /// <summary>R trung bình của mọi chiến dịch trong nhóm (kể cả hoà); vắng mặt khi nhóm rỗng.</summary>
    public decimal? AvgR { get; set; }

    /// <summary>Tổng R của nhóm; vắng mặt khi nhóm rỗng.</summary>
    public decimal? TotalR { get; set; }
}

/// <summary>Một lần vượt cổng kỳ vọng: lý do người dùng đã ghi cùng kết quả R thật của chiến dịch.</summary>
public class OverrideReasonDto
{
    public string PlanId { get; set; } = string.Empty;
    public string Symbol { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public decimal RealizedR { get; set; }
}

public class EvStatusBreakdownDto
{
    /// <summary>Số lý do tối đa được liệt kê (mới nhất trước).</summary>
    public const int MaxReasons = 50;

    public EvStatusBucketDto Passed { get; set; } = new();
    public EvStatusBucketDto Overridden { get; set; } = new();
    public EvStatusBucketDto Skipped { get; set; } = new();

    /// <summary>Kế hoạch cũ trước khi có ước lượng và cổng: không phân loại được.</summary>
    public EvStatusBucketDto NoGateData { get; set; } = new();

    public List<OverrideReasonDto> OverrideReasons { get; set; } = new();
}

public class ExpectancyStatsDto
{
    public string? StrategyId { get; set; }
    public string StrategyName { get; set; } = string.Empty;
    /// <summary>Số chiến dịch đã đóng có R (gồm cả hoà).</summary>
    public int N { get; set; }
    public int Wins { get; set; }
    public int Losses { get; set; }
    public int Draws { get; set; }
    public decimal? WinRate { get; set; }
    public decimal? WinRateLow95 { get; set; }
    public decimal? WinRateHigh95 { get; set; }
    public decimal? AvgWinR { get; set; }
    public decimal? AvgLossR { get; set; }
    public decimal? ExpectancyR { get; set; }
    public decimal? ProfitFactorR { get; set; }
}

public class GetStrategyExpectancyQueryHandler : IRequestHandler<GetStrategyExpectancyQuery, StrategyExpectancyDto>
{
    public const string NoStrategyName = "Không gắn chiến lược";
    public const string DeletedStrategyName = "Chiến lược không còn tồn tại";
    public const string TotalName = "Tất cả";

    private readonly ITradePlanRepository _plans;
    private readonly IStrategyRepository _strategies;

    public GetStrategyExpectancyQueryHandler(ITradePlanRepository plans, IStrategyRepository strategies)
    {
        _plans = plans;
        _strategies = strategies;
    }

    public async Task<StrategyExpectancyDto> Handle(GetStrategyExpectancyQuery request, CancellationToken ct)
    {
        var plans = await _plans.GetByUserIdAsync(request.UserId, ct);
        var strategies = await _strategies.GetByUserIdAsync(request.UserId, ct);
        var names = strategies.ToDictionary(s => s.Id, s => s.Name);

        // R tính một lần cho mỗi kế hoạch: giá trị đã lưu, hoặc tính khi đọc cho review cũ (không ghi lại).
        var rated = plans
            .Where(p => p.UserId == request.UserId
                        && !p.IsDeleted
                        && p.Status == TradePlanStatus.Reviewed
                        && !(request.ExcludeLockedExperiments && p.IsExcludedFromKellyInput)
                        && string.Equals(p.Direction, "Buy", StringComparison.OrdinalIgnoreCase))
            .Select(p => (Plan: p, R: RMath.ClosedRealizedR(p)))
            .Where(x => x.R.HasValue)
            .Select(x => (x.Plan, R: x.R!.Value))
            .ToList();

        var samples = rated.Select(x => (x.Plan.StrategyId, x.R)).ToList();

        var groups = samples
            .GroupBy(x => string.IsNullOrEmpty(x.StrategyId) ? null : x.StrategyId)
            .Select(g => ToDto(g.Key, NameOf(g.Key, names), g.Select(x => x.R)))
            .OrderBy(d => d.StrategyId == null ? 1 : 0)       // "Không gắn chiến lược" xuống cuối
            .ThenByDescending(d => d.N)
            .ThenBy(d => d.StrategyName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        return new StrategyExpectancyDto
        {
            Total = ToDto(null, TotalName, samples.Select(x => x.R)),
            Strategies = groups,
            // TODO(FIFO #23 P1b, sau khi #237 merge): loại các kế hoạch Experiment đã khoá khỏi bốn nhóm chính (p.IsExcludedFromKellyInput) và hiện riêng.
            EvStatus = BuildEvStatus(rated)
        };
    }

    private static EvStatusBreakdownDto BuildEvStatus(List<(TradePlan Plan, decimal R)> rated)
    {
        EvStatusBucketDto Bucket(EvStatus status)
        {
            var rs = rated.Where(x => EvStatusClassifier.Classify(x.Plan) == status).Select(x => x.R).ToList();
            if (rs.Count == 0) return new EvStatusBucketDto();
            var s = ExpectancyCalculator.Compute(rs);
            return new EvStatusBucketDto
            {
                N = s.N, Wins = s.Wins, Losses = s.Losses, Draws = s.Draws,
                WinRate = s.WinRate, AvgR = rs.Average(), TotalR = rs.Sum()
            };
        }

        var reasons = rated
            .Where(x => EvStatusClassifier.Classify(x.Plan) == EvStatus.Overridden)
            .OrderByDescending(x => x.Plan.UpdatedAt)
            .Take(EvStatusBreakdownDto.MaxReasons)
            .Select(x => new OverrideReasonDto
            {
                PlanId = x.Plan.Id, Symbol = x.Plan.Symbol, Reason = x.Plan.EvGateReason!.Trim(), RealizedR = x.R
            })
            .ToList();

        return new EvStatusBreakdownDto
        {
            Passed = Bucket(EvStatus.Passed),
            Overridden = Bucket(EvStatus.Overridden),
            Skipped = Bucket(EvStatus.Skipped),
            NoGateData = Bucket(EvStatus.NoGateData),
            OverrideReasons = reasons
        };
    }

    private static string NameOf(string? strategyId, Dictionary<string, string> names)
        => strategyId == null ? NoStrategyName
            : names.TryGetValue(strategyId, out var name) ? name : DeletedStrategyName;

    private static ExpectancyStatsDto ToDto(string? strategyId, string name, IEnumerable<decimal> rs)
    {
        var s = ExpectancyCalculator.Compute(rs);
        return new ExpectancyStatsDto
        {
            StrategyId = strategyId,
            StrategyName = name,
            N = s.N, Wins = s.Wins, Losses = s.Losses, Draws = s.Draws,
            WinRate = s.WinRate, WinRateLow95 = s.WinRateLow95, WinRateHigh95 = s.WinRateHigh95,
            AvgWinR = s.AvgWinR, AvgLossR = s.AvgLossR,
            ExpectancyR = s.ExpectancyR, ProfitFactorR = s.ProfitFactorR
        };
    }
}
