using FluentAssertions;
using InvestmentApp.Domain.Entities;
using InvestmentApp.Domain.ValueObjects;

namespace InvestmentApp.Domain.Tests.Entities;

/// <summary>Ghi chú của từng mục trong ngày (ví dụ "một điều chỉnh cho tuần tới"): chỉ chữ, rút gọn, có trần độ dài, không đụng tới trạng thái hoàn thành.</summary>
public class DailyRoutineNoteTests
{
    private static DailyRoutine Day() => DailyRoutine.CreateFromTemplate("u", new DateTime(2026, 11, 28), new RoutineTemplate(null, "Mẫu", "📋", "Research", 20, new List<RoutineItemTemplate>
    {
        new() { Index = 0, Label = "a", Group = "Sáng", IsRequired = true },
        new() { Index = 1, Label = "b", Group = "Sáng", IsRequired = false }
    }), 0, 0);

    [Fact]
    public void a_note_is_saved_trimmed_on_the_chosen_item_only()
    {
        var r = Day();

        r.SetItemNote(1, "  hạ cỡ vị thế  ");

        r.Items[1].Note.Should().Be("hạ cỡ vị thế");
        r.Items[0].Note.Should().BeNull();
    }

    [Fact]
    public void a_blank_note_clears_it()
    {
        var r = Day();
        r.SetItemNote(0, "x");

        r.SetItemNote(0, "   ");

        r.Items[0].Note.Should().BeNull();
    }

    [Fact]
    public void a_note_is_capped_at_five_hundred_characters()
    {
        var r = Day();

        r.SetItemNote(0, new string('a', 501)).Should().BeFalse("quá dài thì không lưu");
        r.Items[0].Note.Should().BeNull();
        r.SetItemNote(0, new string('a', 500)).Should().BeTrue();
        r.Items[0].Note!.Length.Should().Be(500);
    }

    [Fact]
    public void an_unknown_item_index_is_rejected()
    {
        var act = () => Day().SetItemNote(9, "x");

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void saving_a_note_changes_neither_completion_nor_the_streak_and_bumps_the_version()
    {
        var r = Day();
        r.CompleteItem(0);
        var version = r.Version;
        var streak = r.CurrentStreak;

        r.SetItemNote(0, "ghi chú");

        r.IsFullyCompleted.Should().BeTrue();
        r.CurrentStreak.Should().Be(streak);
        r.Items[0].IsCompleted.Should().BeTrue();
        r.Version.Should().BeGreaterThan(version);
    }

    [Fact]
    public void a_note_survives_ticking_and_unticking_the_item()
    {
        var r = Day();
        r.SetItemNote(0, "giữ lại");

        r.CompleteItem(0);
        r.UncompleteItem(0);

        r.Items[0].Note.Should().Be("giữ lại");
    }
}
