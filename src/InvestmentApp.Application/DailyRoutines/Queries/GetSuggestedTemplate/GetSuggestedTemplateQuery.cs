using InvestmentApp.Application.DailyRoutines.Dtos;
using InvestmentApp.Application.Interfaces;
using MediatR;

namespace InvestmentApp.Application.DailyRoutines.Queries.GetSuggestedTemplate;

public class GetSuggestedTemplateQuery : IRequest<RoutineTemplateDto?>
{
    public string UserId { get; set; } = null!;
    public string? LocalDate { get; set; }
}

public class GetSuggestedTemplateQueryHandler
    : IRequestHandler<GetSuggestedTemplateQuery, RoutineTemplateDto?>
{
    private readonly IDailyRoutineRepository _routineRepo;
    private readonly IRoutineTemplateRepository _templateRepo;
    private readonly IMarketIndexRepository _marketIndexRepo;

    public GetSuggestedTemplateQueryHandler(
        IDailyRoutineRepository routineRepo,
        IRoutineTemplateRepository templateRepo,
        IMarketIndexRepository marketIndexRepo)
    {
        _routineRepo = routineRepo;
        _templateRepo = templateRepo;
        _marketIndexRepo = marketIndexRepo;
    }

    public async Task<RoutineTemplateDto?> Handle(GetSuggestedTemplateQuery request, CancellationToken ct)
    {
        var today = string.IsNullOrEmpty(request.LocalDate)
            ? DateTime.UtcNow.Date
            : DateTime.Parse(request.LocalDate).Date;

        var templates = (await _templateRepo.GetBuiltInAsync(ct)).ToList();
        if (templates.Count == 0) return null;

        var latest = await _routineRepo.GetLatestByUserIdAsync(request.UserId, ct);
        var firstTime = latest == null;

        // Thị trường lao dốc (VN-Index ≤ -3%) chỉ tra khi đã có ngày trước đó; không có dữ liệu thị trường thì rơi về luật theo thứ.
        var crisis = false;
        if (!firstTime)
        {
            try
            {
                var marketIndex = await _marketIndexRepo.GetBySymbolAndDateAsync("VNINDEX", today, ct);
                crisis = marketIndex != null && marketIndex.ChangePercent <= -3.0m;
            }
            catch
            {
                // Market data unavailable — use day-based logic only
            }
        }

        var suggestedId = PickTemplateId(firstTime, crisis, today.DayOfWeek);
        var suggested = templates.FirstOrDefault(t => t.Id == suggestedId) ?? templates.First();

        return RoutineDtoMapper.MapTemplate(suggested, true);
    }

    /// <summary>Một gợi ý duy nhất: lần đầu → onboarding; lao dốc → crisis; thứ Hai → nhà đầu tư (tuần); thứ Ba đến thứ Sáu → giao dịch viên (ngày); thứ Bảy, Chủ nhật → review cuối tuần.</summary>
    public static string PickTemplateId(bool firstTime, bool crisis, DayOfWeek day)
    {
        if (firstTime) return "onboarding";
        if (crisis) return "crisis";
        return day switch
        {
            DayOfWeek.Saturday or DayOfWeek.Sunday => "research",
            DayOfWeek.Monday => "investor-weekly",
            _ => "swing-trading"
        };
    }
}
