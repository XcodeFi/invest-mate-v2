using InvestmentApp.Application.DailyRoutines.Dtos;
using InvestmentApp.Application.Interfaces;
using MediatR;

namespace InvestmentApp.Application.DailyRoutines.Queries.GetTodayRoutine;

public class GetTodayRoutineQuery : IRequest<DailyRoutineDto?>
{
    public string UserId { get; set; } = null!;
    public string? LocalDate { get; set; }
}

public class GetTodayRoutineQueryHandler
    : IRequestHandler<GetTodayRoutineQuery, DailyRoutineDto?>
{
    private readonly IDailyRoutineRepository _repo;
    private readonly IMoodCheckInRepository _moodRepo;

    public GetTodayRoutineQueryHandler(IDailyRoutineRepository repo, IMoodCheckInRepository moodRepo)
    {
        _repo = repo;
        _moodRepo = moodRepo;
    }

    public async Task<DailyRoutineDto?> Handle(GetTodayRoutineQuery request, CancellationToken ct)
    {
        var today = string.IsNullOrEmpty(request.LocalDate)
            ? DateTime.UtcNow.Date
            : DateTime.Parse(request.LocalDate).Date;

        var routine = await _repo.GetByUserIdAndDateAsync(request.UserId, today, ct);
        return routine == null ? null : await RoutineDtoMapper.MapAsync(routine, _moodRepo, ct);
    }
}
