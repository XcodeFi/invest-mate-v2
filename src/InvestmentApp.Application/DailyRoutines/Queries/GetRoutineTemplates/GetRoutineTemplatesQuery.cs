using InvestmentApp.Application.DailyRoutines.Dtos;
using InvestmentApp.Application.Interfaces;
using MediatR;

namespace InvestmentApp.Application.DailyRoutines.Queries.GetRoutineTemplates;

public class GetRoutineTemplatesQuery : IRequest<IEnumerable<RoutineTemplateDto>>
{
    public string UserId { get; set; } = null!;
}

public class GetRoutineTemplatesQueryHandler
    : IRequestHandler<GetRoutineTemplatesQuery, IEnumerable<RoutineTemplateDto>>
{
    private readonly IRoutineTemplateRepository _repo;

    public GetRoutineTemplatesQueryHandler(IRoutineTemplateRepository repo)
    {
        _repo = repo;
    }

    public async Task<IEnumerable<RoutineTemplateDto>> Handle(GetRoutineTemplatesQuery request, CancellationToken ct)
    {
        var templates = await _repo.GetAllForUserAsync(request.UserId, ct);

        return templates.Select(t => RoutineDtoMapper.MapTemplate(t, false)).ToList();
    }
}
