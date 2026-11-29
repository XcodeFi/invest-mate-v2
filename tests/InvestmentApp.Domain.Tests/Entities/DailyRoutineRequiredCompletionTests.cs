using FluentAssertions;
using InvestmentApp.Domain.Entities;
using InvestmentApp.Domain.ValueObjects;

namespace InvestmentApp.Domain.Tests.Entities;

/// <summary>
/// Ngày không có lệnh là một ngày đủ: ngày hoàn thành khi MỌI mục bắt buộc xong, mục tuỳ chọn (Trong phiên) bỏ trống không phá chuỗi.
/// Cộng thêm: Hint và AutoCheck đi theo mục từ mẫu sang bản của ngày ở cả hai đường sao chép.
/// </summary>
public class DailyRoutineRequiredCompletionTests
{
    private static RoutineItemTemplate Item(int i, bool required, string? hint = null, string? auto = null) => new()
    {
        Index = i, Label = $"Mục {i}", Group = required ? "Trước phiên" : "Trong phiên", IsRequired = required, Hint = hint, AutoCheck = auto
    };

    private static RoutineTemplate Template(params RoutineItemTemplate[] items) => new(null, "Mẫu", "📋", "Trading", 20, items.ToList());

    [Fact]
    public void a_day_with_every_required_item_done_is_complete_even_when_optional_items_are_untouched()
    {
        var r = DailyRoutine.CreateFromTemplate("u", new DateTime(2026, 11, 30), Template(Item(0, true), Item(1, true), Item(2, false), Item(3, false)), 4, 9);

        r.CompleteItem(0);
        r.IsFullyCompleted.Should().BeFalse("còn một mục bắt buộc");
        r.CompleteItem(1);

        r.IsFullyCompleted.Should().BeTrue("ngày không có lệnh là một ngày đủ");
        r.CompletedAt.Should().NotBeNull();
        r.CurrentStreak.Should().Be(5);
        r.LongestStreak.Should().Be(9);
    }

    [Fact]
    public void completing_optional_items_alone_never_completes_the_day()
    {
        var r = DailyRoutine.CreateFromTemplate("u", new DateTime(2026, 11, 30), Template(Item(0, true), Item(1, false)), 0, 0);

        r.CompleteItem(1);

        r.IsFullyCompleted.Should().BeFalse();
        r.CurrentStreak.Should().Be(0);
    }

    [Fact]
    public void unticking_a_required_item_after_completion_reopens_the_day_and_takes_the_streak_back()
    {
        var r = DailyRoutine.CreateFromTemplate("u", new DateTime(2026, 11, 30), Template(Item(0, true), Item(1, false)), 2, 2);
        r.CompleteItem(0);
        r.CurrentStreak.Should().Be(3);

        r.UncompleteItem(0);

        r.IsFullyCompleted.Should().BeFalse();
        r.CurrentStreak.Should().Be(2);
        r.CompletedAt.Should().BeNull();
    }

    [Fact]
    public void ticking_an_optional_item_after_the_day_is_complete_does_not_add_a_second_streak_day()
    {
        var r = DailyRoutine.CreateFromTemplate("u", new DateTime(2026, 11, 30), Template(Item(0, true), Item(1, false)), 0, 0);
        r.CompleteItem(0);
        r.CurrentStreak.Should().Be(1);

        r.CompleteItem(1);

        r.IsFullyCompleted.Should().BeTrue();
        r.CurrentStreak.Should().Be(1);
    }

    [Fact]
    public void a_template_with_no_required_item_completes_when_every_item_is_done()
    {
        var r = DailyRoutine.CreateFromTemplate("u", new DateTime(2026, 11, 30), Template(Item(0, false), Item(1, false)), 0, 0);

        r.CompleteItem(0);
        r.IsFullyCompleted.Should().BeFalse();
        r.CompleteItem(1);

        r.IsFullyCompleted.Should().BeTrue();
    }

    [Fact]
    public void required_counts_are_exposed_for_progress()
    {
        var r = DailyRoutine.CreateFromTemplate("u", new DateTime(2026, 11, 30), Template(Item(0, true), Item(1, true), Item(2, false)), 0, 0);
        r.CompleteItem(0);
        r.CompleteItem(2);

        r.RequiredCount.Should().Be(2);
        r.RequiredCompletedCount.Should().Be(1);
    }

    [Fact]
    public void hint_and_auto_check_survive_creating_the_day_from_a_template()
    {
        var r = DailyRoutine.CreateFromTemplate("u", new DateTime(2026, 11, 30),
            Template(Item(0, true, "vì sao", RoutineAutoCheck.MoodLoggedToday), Item(1, true)), 0, 0);

        r.Items[0].Hint.Should().Be("vì sao");
        r.Items[0].AutoCheck.Should().Be("MoodLoggedToday");
        r.Items[1].Hint.Should().BeNull();
        r.Items[1].AutoCheck.Should().BeNull();
    }

    [Fact]
    public void hint_and_auto_check_survive_switching_the_day_to_another_template()
    {
        var r = DailyRoutine.CreateFromTemplate("u", new DateTime(2026, 11, 30), Template(Item(0, true)), 0, 0);

        r.ResetFromTemplate(Template(Item(0, true, "lý do", RoutineAutoCheck.MoodLoggedToday)));

        r.Items[0].Hint.Should().Be("lý do");
        r.Items[0].AutoCheck.Should().Be("MoodLoggedToday");
    }

    [Fact]
    public void only_the_known_auto_check_key_is_recognised()
    {
        RoutineAutoCheck.IsKnown("MoodLoggedToday").Should().BeTrue();
        RoutineAutoCheck.IsKnown("JournalWrittenToday").Should().BeFalse("nhật ký và giao dịch hoãn sang đợt sau");
        RoutineAutoCheck.IsKnown(null).Should().BeFalse();
        RoutineAutoCheck.IsKnown("").Should().BeFalse();
    }
}
