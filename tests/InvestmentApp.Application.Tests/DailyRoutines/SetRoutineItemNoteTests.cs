using FluentAssertions;
using InvestmentApp.Application.DailyRoutines.Commands.SetRoutineItemNote;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Domain.Entities;
using InvestmentApp.Domain.ValueObjects;
using Moq;
using Xunit;

namespace InvestmentApp.Application.Tests.DailyRoutines;

public class SetRoutineItemNoteTests
{
    private readonly Mock<IDailyRoutineRepository> _repo = new();
    private readonly Mock<IMoodCheckInRepository> _moods = new();

    private DailyRoutine Day(string owner = "u-1")
    {
        var r = DailyRoutine.CreateFromTemplate(owner, new DateTime(2026, 11, 28), new RoutineTemplate(null, "Mẫu", "📋", "Research", 20,
            new List<RoutineItemTemplate> { new() { Index = 0, Label = "a", Group = "Sáng", IsRequired = true } }), 0, 0);
        _repo.Setup(x => x.GetByIdAsync(r.Id, It.IsAny<CancellationToken>())).ReturnsAsync(r);
        return r;
    }

    private SetRoutineItemNoteCommandHandler Sut() => new(_repo.Object, _moods.Object);

    [Fact]
    public async Task saves_the_note_and_returns_the_day()
    {
        var r = Day();

        var dto = await Sut().Handle(new SetRoutineItemNoteCommand { Id = r.Id, UserId = "u-1", ItemIndex = 0, Note = " giữ nguyên " }, default);

        dto.Items[0].Note.Should().Be("giữ nguyên");
        _repo.Verify(x => x.UpdateAsync(r, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task another_users_day_is_refused_and_nothing_is_written()
    {
        var r = Day("u-2");

        var act = () => Sut().Handle(new SetRoutineItemNoteCommand { Id = r.Id, UserId = "u-1", ItemIndex = 0, Note = "x" }, default);

        await act.Should().ThrowAsync<UnauthorizedAccessException>();
        _repo.Verify(x => x.UpdateAsync(It.IsAny<DailyRoutine>(), It.IsAny<CancellationToken>()), Times.Never);
        r.Items[0].Note.Should().BeNull();
    }

    [Fact]
    public async Task a_missing_day_is_not_found()
    {
        _repo.Setup(x => x.GetByIdAsync("nope", It.IsAny<CancellationToken>())).ReturnsAsync((DailyRoutine?)null);

        var act = () => Sut().Handle(new SetRoutineItemNoteCommand { Id = "nope", UserId = "u-1", ItemIndex = 0, Note = "x" }, default);

        await act.Should().ThrowAsync<KeyNotFoundException>();
    }

    [Fact]
    public async Task a_too_long_note_is_rejected_and_not_saved()
    {
        var r = Day();

        var act = () => Sut().Handle(new SetRoutineItemNoteCommand { Id = r.Id, UserId = "u-1", ItemIndex = 0, Note = new string('a', 501) }, default);

        await act.Should().ThrowAsync<ArgumentException>();
        _repo.Verify(x => x.UpdateAsync(It.IsAny<DailyRoutine>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
