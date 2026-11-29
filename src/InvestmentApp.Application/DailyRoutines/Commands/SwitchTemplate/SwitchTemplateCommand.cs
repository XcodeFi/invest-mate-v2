using System.Text.Json.Serialization;
using InvestmentApp.Application.DailyRoutines.Dtos;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Domain.Entities;
using MediatR;

namespace InvestmentApp.Application.DailyRoutines.Commands.SwitchTemplate;

public class SwitchTemplateCommand : IRequest<DailyRoutineDto>
{
    [JsonIgnore]
    public string UserId { get; set; } = null!;
    public string TemplateId { get; set; } = null!;
    public string? LocalDate { get; set; }
}

public class SwitchTemplateCommandHandler
    : IRequestHandler<SwitchTemplateCommand, DailyRoutineDto>
{
    private readonly IDailyRoutineRepository _routineRepo;
    private readonly IRoutineTemplateRepository _templateRepo;
    private readonly IMoodCheckInRepository _moodRepo;

    public SwitchTemplateCommandHandler(
        IDailyRoutineRepository routineRepo,
        IRoutineTemplateRepository templateRepo,
        IMoodCheckInRepository moodRepo)
    {
        _routineRepo = routineRepo;
        _templateRepo = templateRepo;
        _moodRepo = moodRepo;
    }

    public async Task<DailyRoutineDto> Handle(SwitchTemplateCommand request, CancellationToken ct)
    {
        var today = string.IsNullOrEmpty(request.LocalDate)
            ? DateTime.UtcNow.Date
            : DateTime.Parse(request.LocalDate).Date;

        var template = await _templateRepo.GetByIdAsync(request.TemplateId, ct)
            ?? throw new KeyNotFoundException($"Template '{request.TemplateId}' not found.");

        // Mẫu có sẵn của hệ thống (UserId null) hoặc mẫu của chính người gọi; mẫu tùy chỉnh của người khác bị từ chối
        if (template.UserId != null && template.UserId != request.UserId)
            throw new UnauthorizedAccessException("Not authorized to use this template");

        // Find active routine for today
        var existing = await _routineRepo.GetByUserIdAndDateAsync(request.UserId, today, ct);

        if (existing != null)
        {
            // Update in-place — preserves the document (no duplicate key issue)
            existing.ResetFromTemplate(template);
            await _routineRepo.UpdateAsync(existing, ct);
            return await RoutineDtoMapper.MapAsync(existing, _moodRepo, ct);
        }

        // Clean up any soft-deleted routine for today
        var deleted = await _routineRepo.GetAnyByUserIdAndDateAsync(request.UserId, today, ct);
        if (deleted != null)
            await _routineRepo.HardDeleteAsync(deleted.Id, ct);

        // Create new
        var routine = DailyRoutine.CreateFromTemplate(request.UserId, today, template, 0, 0);
        await _routineRepo.AddAsync(routine, ct);
        return await RoutineDtoMapper.MapAsync(routine, _moodRepo, ct);
    }
}
