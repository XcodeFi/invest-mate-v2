using System.Text.Json.Serialization;
using InvestmentApp.Application.Common;
using InvestmentApp.Application.DailyRoutines.Dtos;
using InvestmentApp.Application.DailyRoutines.Queries.GetSuggestedTemplate;
using InvestmentApp.Application.Interfaces;
using MediatR;

namespace InvestmentApp.Application.DailyRoutines.Queries.GetDailyRoutineForAgent;

/// <summary>
/// Routine hôm nay (giờ VN) cho agent, CHỈ ĐỌC. Có ngày hôm nay thì trả đúng ngày đó kèm trạng thái từng mục; chưa có thì trả bản XEM TRƯỚC của mẫu được gợi ý và
/// KHÔNG tạo gì (GetOrCreate là lệnh ghi nên không được gọi từ đây).
/// </summary>
public class GetDailyRoutineForAgentQuery : IRequest<DailyRoutineForAgentDto>
{
    [JsonIgnore]
    public string UserId { get; set; } = null!;
}

/// <summary>Danh sách trường cố định, có test phản chiếu: không điểm số hay phán quyết.</summary>
public class DailyRoutineForAgentDto
{
    /// <summary>Ngày lịch VN, YYYY-MM-DD.</summary>
    public string Date { get; set; } = null!;
    /// <summary>true = người dùng đã có routine hôm nay; false = chỉ là xem trước mẫu gợi ý, chưa lưu gì.</summary>
    public bool Exists { get; set; }
    public string TemplateId { get; set; } = null!;
    public string TemplateName { get; set; } = null!;
    public List<AgentRoutineItemDto> Items { get; set; } = new();
    public int RequiredCount { get; set; }
    public int RequiredCompletedCount { get; set; }
    public bool IsFullyCompleted { get; set; }
    public int CurrentStreak { get; set; }
    public int LongestStreak { get; set; }
}

public class AgentRoutineItemDto
{
    public int Index { get; set; }
    public string Label { get; set; } = null!;
    public string Group { get; set; } = null!;
    public string? Link { get; set; }
    public string? Hint { get; set; }
    public bool IsRequired { get; set; }
    public bool IsCompleted { get; set; }
    public DateTime? CompletedAt { get; set; }
    /// <summary>Tự xác nhận suy ra từ dữ liệu có sẵn (hiện chỉ tâm trạng hôm nay); không làm mục thành hoàn thành.</summary>
    public bool AutoChecked { get; set; }
    public DateTime? AutoCheckedAt { get; set; }
    public string? Note { get; set; }
}

public class GetDailyRoutineForAgentQueryHandler : IRequestHandler<GetDailyRoutineForAgentQuery, DailyRoutineForAgentDto>
{
    private readonly IDailyRoutineRepository _routineRepo;
    private readonly IMoodCheckInRepository _moodRepo;
    private readonly IMediator _mediator;
    private readonly TimeProvider _time;

    public GetDailyRoutineForAgentQueryHandler(IDailyRoutineRepository routineRepo, IMoodCheckInRepository moodRepo, IMediator mediator, TimeProvider? time = null)
    {
        _routineRepo = routineRepo;
        _moodRepo = moodRepo;
        _mediator = mediator;
        _time = time ?? TimeProvider.System;
    }

    public async Task<DailyRoutineForAgentDto> Handle(GetDailyRoutineForAgentQuery request, CancellationToken ct)
    {
        var today = VietnamDate.Today(_time.GetUtcNow().UtcDateTime);
        var existing = await _routineRepo.GetByUserIdAndDateAsync(request.UserId, today, ct);
        if (existing != null)
            return From(await RoutineDtoMapper.MapAsync(existing, _moodRepo, ct), today);

        var suggested = await _mediator.Send(new GetSuggestedTemplateQuery { UserId = request.UserId, LocalDate = today.ToString("yyyy-MM-dd") }, ct)
            ?? throw new InvalidOperationException("No routine templates available.");
        var required = suggested.Items.Count(i => i.IsRequired);
        return new DailyRoutineForAgentDto
        {
            Date = today.ToString("yyyy-MM-dd"),
            Exists = false,
            TemplateId = suggested.Id,
            TemplateName = suggested.Name,
            Items = suggested.Items.Select(i => new AgentRoutineItemDto
            {
                Index = i.Index, Label = i.Label, Group = i.Group, Link = i.Link, Hint = i.Hint, IsRequired = i.IsRequired
            }).ToList(),
            RequiredCount = required
        };
    }

    private static DailyRoutineForAgentDto From(DailyRoutineDto d, DateTime today) => new()
    {
        Date = today.ToString("yyyy-MM-dd"),
        Exists = true,
        TemplateId = d.TemplateId,
        TemplateName = d.TemplateName,
        Items = d.Items.Select(i => new AgentRoutineItemDto
        {
            Index = i.Index, Label = i.Label, Group = i.Group, Link = i.Link, Hint = i.Hint, IsRequired = i.IsRequired,
            IsCompleted = i.IsCompleted, CompletedAt = i.CompletedAt, AutoChecked = i.AutoChecked, AutoCheckedAt = i.AutoCheckedAt, Note = i.Note
        }).ToList(),
        RequiredCount = d.RequiredCount,
        RequiredCompletedCount = d.RequiredCompletedCount,
        IsFullyCompleted = d.IsFullyCompleted,
        CurrentStreak = d.CurrentStreak,
        LongestStreak = d.LongestStreak
    };
}
