using MongoDB.Bson.Serialization.Attributes;
using InvestmentApp.Domain.ValueObjects;

namespace InvestmentApp.Domain.Entities;

public class DailyRoutine : AggregateRoot
{
    public string UserId { get; private set; } = null!;
    public DateTime Date { get; private set; }
    public string TemplateId { get; private set; } = null!;
    public string TemplateName { get; private set; } = null!;
    public List<RoutineItem> Items { get; private set; } = new();
    public int CompletedCount { get; private set; }
    public int TotalCount { get; private set; }

    /// <summary>Số mục bắt buộc; tiến độ và chuỗi chỉ tính các mục này.</summary>
    [BsonIgnore] public int RequiredCount => Items.Count(i => i.IsRequired);
    [BsonIgnore] public int RequiredCompletedCount => Items.Count(i => i.IsRequired && i.IsCompleted);
    public bool IsFullyCompleted { get; private set; }
    public int CurrentStreak { get; private set; }
    public int LongestStreak { get; private set; }
    public DateTime? CompletedAt { get; private set; }
    public bool IsDeleted { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    [BsonConstructor]
    public DailyRoutine() { } // MongoDB

    public static DailyRoutine CreateFromTemplate(string userId, DateTime date,
        RoutineTemplate template, int currentStreak, int longestStreak)
    {
        var routine = new DailyRoutine
        {
            Id = Guid.NewGuid().ToString(),
            UserId = userId ?? throw new ArgumentNullException(nameof(userId)),
            Date = date.Date,
            TemplateId = template.Id,
            TemplateName = template.Name,
            Items = template.Items.Select(t => new RoutineItem
            {
                Index = t.Index,
                Label = t.Label,
                Group = t.Group,
                Link = t.Link,
                IsRequired = t.IsRequired,
                IsCompleted = false,
                Emoji = t.Emoji,
                Hint = t.Hint,
                AutoCheck = t.AutoCheck
            }).ToList(),
            CompletedCount = 0,
            TotalCount = template.Items.Count,
            IsFullyCompleted = false,
            CurrentStreak = currentStreak,
            LongestStreak = longestStreak,
            IsDeleted = false,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        return routine;
    }

    public void CompleteItem(int index)
    {
        var item = Items.FirstOrDefault(i => i.Index == index)
            ?? throw new ArgumentException($"Item index {index} not found.");
        if (item.IsCompleted) return;

        item.IsCompleted = true;
        item.CompletedAt = DateTime.UtcNow;
        RecalculateCounts();
    }

    public void UncompleteItem(int index)
    {
        var item = Items.FirstOrDefault(i => i.Index == index)
            ?? throw new ArgumentException($"Item index {index} not found.");
        if (!item.IsCompleted) return;

        item.IsCompleted = false;
        item.CompletedAt = null;
        RecalculateCounts();
    }

    public const int MaxNoteLength = 500;

    /// <summary>Ghi chú của một mục (rút gọn khoảng trắng; trống thì xoá). Quá <see cref="MaxNoteLength"/> thì không lưu và trả false. Không đụng tới trạng thái hoàn thành hay chuỗi.</summary>
    public bool SetItemNote(int index, string? note)
    {
        var item = Items.FirstOrDefault(i => i.Index == index)
            ?? throw new ArgumentException($"Item index {index} not found.");
        var trimmed = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (trimmed != null && trimmed.Length > MaxNoteLength) return false;

        item.Note = trimmed;
        UpdatedAt = DateTime.UtcNow;
        IncrementVersion();
        return true;
    }

    public void ResetFromTemplate(RoutineTemplate template)
    {
        TemplateId = template.Id;
        TemplateName = template.Name;
        Items = template.Items.Select(t => new RoutineItem
        {
            Index = t.Index,
            Label = t.Label,
            Group = t.Group,
            Link = t.Link,
            IsRequired = t.IsRequired,
            IsCompleted = false,
            Emoji = t.Emoji,
            Hint = t.Hint,
            AutoCheck = t.AutoCheck
        }).ToList();
        CompletedCount = 0;
        TotalCount = template.Items.Count;
        IsFullyCompleted = false;
        CompletedAt = null;
        UpdatedAt = DateTime.UtcNow;
        IncrementVersion();
    }

    public void UpdateStreak(int currentStreak, int longestStreak)
    {
        CurrentStreak = currentStreak;
        LongestStreak = longestStreak;
        UpdatedAt = DateTime.UtcNow;
    }

    public void SoftDelete()
    {
        IsDeleted = true;
        UpdatedAt = DateTime.UtcNow;
        IncrementVersion();
    }

    private void RecalculateCounts()
    {
        CompletedCount = Items.Count(i => i.IsCompleted);
        // Ngày đủ khi mọi mục BẮT BUỘC xong: ngày không có lệnh (mục Trong phiên tuỳ chọn) vẫn là một ngày đủ. Mẫu không có mục bắt buộc nào thì cần xong hết.
        var target = Items.Any(i => i.IsRequired) ? Items.Where(i => i.IsRequired) : Items;
        var allRequiredDone = Items.Count > 0 && target.All(i => i.IsCompleted);
        var wasCompleted = IsFullyCompleted;
        IsFullyCompleted = allRequiredDone;

        if (IsFullyCompleted && !wasCompleted)
        {
            CompletedAt = DateTime.UtcNow;
            // Recalculate streak when fully completed
            CurrentStreak = CurrentStreak + 1;
            if (CurrentStreak > LongestStreak) LongestStreak = CurrentStreak;
        }
        else if (!IsFullyCompleted && wasCompleted)
        {
            CompletedAt = null;
            if (CurrentStreak > 0) CurrentStreak--;
        }

        UpdatedAt = DateTime.UtcNow;
        IncrementVersion();
    }
}
