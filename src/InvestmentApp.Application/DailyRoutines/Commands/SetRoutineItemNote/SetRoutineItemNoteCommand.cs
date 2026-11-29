using System.Text.Json.Serialization;
using InvestmentApp.Application.DailyRoutines.Dtos;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Domain.Entities;
using MediatR;

namespace InvestmentApp.Application.DailyRoutines.Commands.SetRoutineItemNote;

/// <summary>Ghi chú một mục của ngày (ô "một điều chỉnh cho tuần tới" của Cuối tuần — review). Trống thì xoá.</summary>
public class SetRoutineItemNoteCommand : IRequest<DailyRoutineDto>
{
    [JsonIgnore] public string Id { get; set; } = null!;
    [JsonIgnore] public string UserId { get; set; } = null!;
    [JsonIgnore] public int ItemIndex { get; set; }
    public string? Note { get; set; }
}

public class SetRoutineItemNoteCommandHandler : IRequestHandler<SetRoutineItemNoteCommand, DailyRoutineDto>
{
    private readonly IDailyRoutineRepository _repo;
    private readonly IMoodCheckInRepository _moodRepo;

    public SetRoutineItemNoteCommandHandler(IDailyRoutineRepository repo, IMoodCheckInRepository moodRepo)
    {
        _repo = repo;
        _moodRepo = moodRepo;
    }

    public async Task<DailyRoutineDto> Handle(SetRoutineItemNoteCommand request, CancellationToken ct)
    {
        var routine = await _repo.GetByIdAsync(request.Id, ct)
            ?? throw new KeyNotFoundException($"Daily routine '{request.Id}' not found.");

        if (routine.UserId != request.UserId)
            throw new UnauthorizedAccessException();

        if (!routine.SetItemNote(request.ItemIndex, request.Note))
            throw new ArgumentException($"Ghi chú tối đa {DailyRoutine.MaxNoteLength} ký tự.");

        await _repo.UpdateAsync(routine, ct);
        return await RoutineDtoMapper.MapAsync(routine, _moodRepo, ct);
    }
}
