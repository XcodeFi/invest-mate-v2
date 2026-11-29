using InvestmentApp.Application.Common;
using InvestmentApp.Application.DailyRoutines.Dtos;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Domain.Entities;
using InvestmentApp.Domain.ValueObjects;

namespace InvestmentApp.Application.DailyRoutines;

/// <summary>
/// Dựng DTO của ngày và của mẫu. Tự xác nhận (<see cref="RoutineAutoCheck"/>) được SUY RA lúc đọc từ dữ liệu có sẵn, không bao giờ ghi: mục không bị đánh dấu hoàn thành,
/// chỉ hiện "đã tự xác nhận lúc hh:mm"; người dùng vẫn tự tick được.
/// </summary>
public static class RoutineDtoMapper
{
    /// <summary>Tâm trạng tính là "đã ghi hôm nay" khi có bản ghi, trừ "Bình tĩnh" do agent ghi (không phải tự chấm, cùng luật với GetTodayMood).</summary>
    public static bool MoodCounts(MoodCheckIn? mood) =>
        mood != null && !(mood.LatestSource == MoodChange.SourceMcp && mood.Mood == MoodState.Calm);

    public static async Task<DailyRoutineDto> MapAsync(DailyRoutine r, IMoodCheckInRepository moods, CancellationToken ct)
        => Map(r, await LoadMoodAsync(r, moods, ct));

    public static Task<MoodCheckIn?> LoadMoodAsync(DailyRoutine r, IMoodCheckInRepository moods, CancellationToken ct)
        => moods.GetByUserAndDateAsync(r.UserId, VietnamDate.ToDateKey(r.Date), ct);

    public static DailyRoutineDto Map(DailyRoutine r, MoodCheckIn? mood)
    {
        var moodDone = MoodCounts(mood);
        var required = r.RequiredCount;
        return new DailyRoutineDto
        {
            Id = r.Id,
            Date = r.Date,
            TemplateId = r.TemplateId,
            TemplateName = r.TemplateName,
            Items = r.Items.Select(i =>
            {
                var auto = i.AutoCheck == RoutineAutoCheck.MoodLoggedToday && moodDone;
                return new RoutineItemDto
                {
                    Index = i.Index,
                    Label = i.Label,
                    Group = i.Group,
                    Link = i.Link,
                    IsRequired = i.IsRequired,
                    IsCompleted = i.IsCompleted,
                    CompletedAt = i.CompletedAt,
                    Note = i.Note,
                    Emoji = i.Emoji,
                    Hint = i.Hint,
                    AutoCheck = RoutineAutoCheck.IsKnown(i.AutoCheck) ? i.AutoCheck : null,
                    AutoChecked = auto,
                    AutoCheckedAt = auto ? mood!.CheckedAt : null
                };
            }).ToList(),
            CompletedCount = r.CompletedCount,
            TotalCount = r.TotalCount,
            RequiredCount = required,
            RequiredCompletedCount = r.RequiredCompletedCount,
            // Tiến độ tính theo mục bắt buộc (ngày không có lệnh vẫn đạt 100%); mẫu không có mục bắt buộc thì theo tất cả.
            ProgressPercent = required > 0
                ? Math.Round((decimal)r.RequiredCompletedCount / required * 100, 1)
                : r.TotalCount > 0 ? Math.Round((decimal)r.CompletedCount / r.TotalCount * 100, 1) : 0,
            IsFullyCompleted = r.IsFullyCompleted,
            CurrentStreak = r.CurrentStreak,
            LongestStreak = r.LongestStreak,
            CompletedAt = r.CompletedAt
        };
    }

    public static RoutineTemplateDto MapTemplate(RoutineTemplate t, bool suggested) => new()
    {
        Id = t.Id,
        Name = t.Name,
        Description = t.Description,
        Emoji = t.Emoji,
        Category = t.Category,
        EstimatedMinutes = t.EstimatedMinutes,
        IsOneTime = t.IsOneTime,
        IsUrgent = t.IsUrgent,
        Items = t.Items.Select(i => new RoutineItemTemplateDto
        {
            Index = i.Index,
            Label = i.Label,
            Group = i.Group,
            Link = i.Link,
            IsRequired = i.IsRequired,
            Emoji = i.Emoji,
            Hint = i.Hint,
            AutoCheck = RoutineAutoCheck.IsKnown(i.AutoCheck) ? i.AutoCheck : null
        }).ToList(),
        IsBuiltIn = t.UserId == null,
        IsSuggested = suggested
    };
}
