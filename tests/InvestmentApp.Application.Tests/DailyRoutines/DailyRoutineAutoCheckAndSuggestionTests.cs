using FluentAssertions;
using InvestmentApp.Application.Common;
using InvestmentApp.Application.DailyRoutines;
using InvestmentApp.Application.DailyRoutines.Commands.CompleteRoutineItem;
using InvestmentApp.Application.DailyRoutines.Commands.GetOrCreateTodayRoutine;
using InvestmentApp.Application.DailyRoutines.Commands.SwitchTemplate;
using InvestmentApp.Application.DailyRoutines.Dtos;
using InvestmentApp.Application.DailyRoutines.Queries.GetDailyRoutineForAgent;
using InvestmentApp.Application.DailyRoutines.Queries.GetRoutineTemplates;
using InvestmentApp.Application.DailyRoutines.Queries.GetSuggestedTemplate;
using InvestmentApp.Application.DailyRoutines.Queries.GetTodayRoutine;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Domain.Entities;
using InvestmentApp.Domain.ValueObjects;
using MediatR;
using Moq;
using Xunit;

namespace InvestmentApp.Application.Tests.DailyRoutines;

public class DailyRoutineAutoCheckAndSuggestionTests
{
    private const string Me = "u-1";
    private static readonly DateTime Day = new(2026, 11, 30);   // thứ Hai

    private readonly Mock<IDailyRoutineRepository> _routines = new();
    private readonly Mock<IRoutineTemplateRepository> _templates = new();
    private readonly Mock<IMoodCheckInRepository> _moods = new();
    private readonly Mock<IMarketIndexRepository> _index = new();

    private static RoutineTemplate Template(string id = "swing-trading", string? userId = null)
    {
        var t = new RoutineTemplate(userId, "Giao dịch viên — ngày", "📈", "Trading", 20, new List<RoutineItemTemplate>
        {
            new() { Index = 0, Label = "Ghi tâm trạng", Group = "Trước phiên", IsRequired = true, Hint = "vì sao", AutoCheck = RoutineAutoCheck.MoodLoggedToday },
            new() { Index = 1, Label = "Xem cảnh báo", Group = "Trước phiên", IsRequired = true },
            new() { Index = 2, Label = "Lập kế hoạch", Group = "Trong phiên", IsRequired = false }
        });
        t.Id = id;
        return t;
    }

    private static MoodCheckIn Mood(MoodState mood, string source = MoodChange.SourceWeb, string key = "2026-11-30")
        => MoodCheckIn.Create(Me, key, mood, new DateTime(2026, 11, 30, 1, 30, 0, DateTimeKind.Utc), source);

    private void MoodIs(MoodCheckIn? m) =>
        _moods.Setup(r => r.GetByUserAndDateAsync(Me, "2026-11-30", It.IsAny<CancellationToken>())).ReturnsAsync(m);

    private DailyRoutine Routine() => DailyRoutine.CreateFromTemplate(Me, Day, Template(), 0, 0);

    // ---------------- tự xác nhận

    [Fact]
    public async Task a_mood_logged_today_auto_checks_the_mood_item_without_completing_it()
    {
        var r = Routine();
        _routines.Setup(x => x.GetByUserIdAndDateAsync(Me, Day, It.IsAny<CancellationToken>())).ReturnsAsync(r);
        MoodIs(Mood(MoodState.Fomo));

        var dto = (await new GetTodayRoutineQueryHandler(_routines.Object, _moods.Object).Handle(new GetTodayRoutineQuery { UserId = Me, LocalDate = "2026-11-30" }, default))!;

        var item = dto.Items.Single(i => i.Index == 0);
        item.AutoChecked.Should().BeTrue();
        item.AutoCheckedAt.Should().Be(new DateTime(2026, 11, 30, 1, 30, 0, DateTimeKind.Utc));
        item.IsCompleted.Should().BeFalse("tự xác nhận chỉ hiển thị, không ghi");
        dto.CompletedCount.Should().Be(0);
        dto.Items.Where(i => i.Index != 0).Should().OnlyContain(i => !i.AutoChecked && i.AutoCheckedAt == null, "chỉ mục có khoá tự xác nhận mới mang giờ");
        _routines.Verify(x => x.UpdateAsync(It.IsAny<DailyRoutine>(), It.IsAny<CancellationToken>()), Times.Never, "đọc không được ghi");
    }

    [Fact]
    public async Task no_mood_today_means_no_auto_check()
    {
        var r = Routine();
        _routines.Setup(x => x.GetByUserIdAndDateAsync(Me, Day, It.IsAny<CancellationToken>())).ReturnsAsync(r);
        MoodIs(null);

        var dto = (await new GetTodayRoutineQueryHandler(_routines.Object, _moods.Object).Handle(new GetTodayRoutineQuery { UserId = Me, LocalDate = "2026-11-30" }, default))!;

        dto.Items.Should().OnlyContain(i => !i.AutoChecked && i.AutoCheckedAt == null);
    }

    [Fact]
    public async Task a_calm_written_by_the_agent_is_not_a_self_check_in()
    {
        var r = Routine();
        _routines.Setup(x => x.GetByUserIdAndDateAsync(Me, Day, It.IsAny<CancellationToken>())).ReturnsAsync(r);
        MoodIs(Mood(MoodState.Calm, MoodChange.SourceMcp));

        var dto = (await new GetTodayRoutineQueryHandler(_routines.Object, _moods.Object).Handle(new GetTodayRoutineQuery { UserId = Me, LocalDate = "2026-11-30" }, default))!;

        dto.Items.Single(i => i.Index == 0).AutoChecked.Should().BeFalse();
    }

    [Fact]
    public async Task an_emotional_state_written_by_the_agent_still_counts()
    {
        var r = Routine();
        _routines.Setup(x => x.GetByUserIdAndDateAsync(Me, Day, It.IsAny<CancellationToken>())).ReturnsAsync(r);
        MoodIs(Mood(MoodState.Fear, MoodChange.SourceMcp));

        var dto = (await new GetTodayRoutineQueryHandler(_routines.Object, _moods.Object).Handle(new GetTodayRoutineQuery { UserId = Me, LocalDate = "2026-11-30" }, default))!;

        dto.Items.Single(i => i.Index == 0).AutoChecked.Should().BeTrue("trạng thái cảm xúc do agent ghi là chiều an toàn, giữ hiệu lực");
    }

    [Fact]
    public async Task the_mood_of_another_day_is_not_looked_up()
    {
        var r = Routine();
        _routines.Setup(x => x.GetByUserIdAndDateAsync(Me, Day, It.IsAny<CancellationToken>())).ReturnsAsync(r);

        await new GetTodayRoutineQueryHandler(_routines.Object, _moods.Object).Handle(new GetTodayRoutineQuery { UserId = Me, LocalDate = "2026-11-30" }, default);

        _moods.Verify(m => m.GetByUserAndDateAsync(Me, "2026-11-30", It.IsAny<CancellationToken>()), Times.Once);
        _moods.Verify(m => m.GetByUserAndDateAsync(It.IsAny<string>(), It.Is<string>(k => k != "2026-11-30"), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task completing_an_item_returns_the_auto_check_state_too()
    {
        var r = Routine();
        _routines.Setup(x => x.GetByIdAsync(r.Id, It.IsAny<CancellationToken>())).ReturnsAsync(r);
        MoodIs(Mood(MoodState.Calm));

        var dto = await new CompleteRoutineItemCommandHandler(_routines.Object, _moods.Object).Handle(new CompleteRoutineItemCommand { Id = r.Id, UserId = Me, ItemIndex = 1, IsCompleted = true }, default);

        dto.Items.Single(i => i.Index == 0).AutoChecked.Should().BeTrue();
        dto.Items.Single(i => i.Index == 1).IsCompleted.Should().BeTrue();
    }

    [Fact]
    public async Task get_or_create_and_switch_return_hint_auto_check_and_the_flag()
    {
        MoodIs(Mood(MoodState.Calm));
        _templates.Setup(t => t.GetByIdAsync("swing-trading", It.IsAny<CancellationToken>())).ReturnsAsync(Template());
        var created = await new GetOrCreateTodayRoutineCommandHandler(_routines.Object, _templates.Object, _moods.Object)
            .Handle(new GetOrCreateTodayRoutineCommand { UserId = Me, TemplateId = "swing-trading", LocalDate = "2026-11-30" }, default);

        var first = created.Items.Single(i => i.Index == 0);
        first.Hint.Should().Be("vì sao");
        first.AutoCheck.Should().Be("MoodLoggedToday");
        first.AutoChecked.Should().BeTrue();

        var existing = Routine();
        _routines.Setup(x => x.GetByUserIdAndDateAsync(Me, Day, It.IsAny<CancellationToken>())).ReturnsAsync(existing);
        var switched = await new SwitchTemplateCommandHandler(_routines.Object, _templates.Object, _moods.Object)
            .Handle(new SwitchTemplateCommand { UserId = Me, TemplateId = "swing-trading", LocalDate = "2026-11-30" }, default);
        switched.Items.Single(i => i.Index == 0).AutoChecked.Should().BeTrue();
        switched.Items.Single(i => i.Index == 0).Hint.Should().Be("vì sao");
    }

    [Fact]
    public void an_unknown_auto_check_key_is_never_exposed()
    {
        var t = Template();
        t.Items[1].AutoCheck = "DropDatabase";
        var r = DailyRoutine.CreateFromTemplate(Me, Day, t, 0, 0);

        RoutineDtoMapper.Map(r, null).Items.Single(i => i.Index == 1).AutoCheck.Should().BeNull();
        RoutineDtoMapper.MapTemplate(t, false).Items.Single(i => i.Index == 1).AutoCheck.Should().BeNull();
    }

    // ---------------- tiến độ theo mục bắt buộc

    [Fact]
    public void progress_counts_required_items_so_a_no_trade_day_reads_one_hundred_percent()
    {
        var r = Routine();
        r.CompleteItem(0);
        r.CompleteItem(1);

        var dto = RoutineDtoMapper.Map(r, null);

        dto.RequiredCount.Should().Be(2);
        dto.RequiredCompletedCount.Should().Be(2);
        dto.ProgressPercent.Should().Be(100m);
        dto.IsFullyCompleted.Should().BeTrue();
        dto.CompletedCount.Should().Be(2);
        dto.TotalCount.Should().Be(3);
    }

    [Fact]
    public void progress_of_one_required_item_out_of_two_is_fifty_percent_and_optional_items_do_not_move_it()
    {
        var r = Routine();
        r.CompleteItem(0);
        r.CompleteItem(2);

        RoutineDtoMapper.Map(r, null).ProgressPercent.Should().Be(50m);
    }

    [Fact]
    public void a_single_required_item_gives_progress_by_that_item_not_by_all_items()
    {
        var t = new RoutineTemplate(null, "Mẫu", "📋", "Trading", 10, new List<RoutineItemTemplate>
        {
            new() { Index = 0, Label = "a", Group = "Sáng", IsRequired = true },
            new() { Index = 1, Label = "b", Group = "Trong phiên", IsRequired = false },
            new() { Index = 2, Label = "c", Group = "Trong phiên", IsRequired = false }
        });
        var r = DailyRoutine.CreateFromTemplate(Me, Day, t, 0, 0);
        r.CompleteItem(0);

        RoutineDtoMapper.Map(r, null).ProgressPercent.Should().Be(100m);
    }

    [Fact]
    public async Task a_first_time_user_does_not_trigger_a_market_lookup()
    {
        BuiltIns();
        _routines.Setup(x => x.GetLatestByUserIdAsync(Me, It.IsAny<CancellationToken>())).ReturnsAsync((DailyRoutine?)null);

        var s = await Suggest().Handle(new GetSuggestedTemplateQuery { UserId = Me, LocalDate = "2026-11-30" }, default);

        s!.Id.Should().Be("onboarding");
        _index.Verify(m => m.GetBySymbolAndDateAsync(It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ---------------- gợi ý

    [Theory]
    [InlineData(false, false, DayOfWeek.Monday, "investor-weekly")]
    [InlineData(false, false, DayOfWeek.Tuesday, "swing-trading")]
    [InlineData(false, false, DayOfWeek.Wednesday, "swing-trading")]
    [InlineData(false, false, DayOfWeek.Thursday, "swing-trading")]
    [InlineData(false, false, DayOfWeek.Friday, "swing-trading")]
    [InlineData(false, false, DayOfWeek.Saturday, "research")]
    [InlineData(false, false, DayOfWeek.Sunday, "research")]
    [InlineData(false, true, DayOfWeek.Monday, "crisis")]
    [InlineData(false, true, DayOfWeek.Saturday, "crisis")]
    [InlineData(true, false, DayOfWeek.Monday, "onboarding")]
    [InlineData(true, true, DayOfWeek.Sunday, "onboarding")]
    public void one_suggestion_by_user_state_market_and_weekday(bool firstTime, bool crisis, DayOfWeek day, string expected)
        => GetSuggestedTemplateQueryHandler.PickTemplateId(firstTime, crisis, day).Should().Be(expected);

    private GetSuggestedTemplateQueryHandler Suggest() => new(_routines.Object, _templates.Object, _index.Object);

    private void BuiltIns() => _templates.Setup(t => t.GetBuiltInAsync(It.IsAny<CancellationToken>()))
        .ReturnsAsync(new[] { Template("swing-trading"), Template("investor-weekly"), Template("research"), Template("crisis"), Template("onboarding") });

    [Fact]
    public async Task monday_for_a_returning_user_suggests_the_weekly_investor_template_with_hints()
    {
        BuiltIns();
        _routines.Setup(x => x.GetLatestByUserIdAsync(Me, It.IsAny<CancellationToken>())).ReturnsAsync(Routine());
        _index.Setup(m => m.GetBySymbolAndDateAsync("VNINDEX", Day, It.IsAny<CancellationToken>())).ReturnsAsync((MarketIndex?)null);

        var s = (await Suggest().Handle(new GetSuggestedTemplateQuery { UserId = Me, LocalDate = "2026-11-30" }, default))!;

        s.Id.Should().Be("investor-weekly");
        s.IsSuggested.Should().BeTrue();
        s.Items[0].Hint.Should().Be("vì sao");
        s.Items[0].AutoCheck.Should().Be("MoodLoggedToday");
    }

    [Fact]
    public async Task a_market_data_failure_falls_back_to_the_weekday_rule()
    {
        BuiltIns();
        _routines.Setup(x => x.GetLatestByUserIdAsync(Me, It.IsAny<CancellationToken>())).ReturnsAsync(Routine());
        _index.Setup(m => m.GetBySymbolAndDateAsync("VNINDEX", It.IsAny<DateTime>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("down"));

        (await Suggest().Handle(new GetSuggestedTemplateQuery { UserId = Me, LocalDate = "2026-12-01" }, default))!.Id.Should().Be("swing-trading");
        (await Suggest().Handle(new GetSuggestedTemplateQuery { UserId = Me, LocalDate = "2026-12-05" }, default))!.Id.Should().Be("research");
    }

    [Fact]
    public async Task a_three_percent_drop_suggests_crisis_but_a_smaller_one_does_not()
    {
        BuiltIns();
        _routines.Setup(x => x.GetLatestByUserIdAsync(Me, It.IsAny<CancellationToken>())).ReturnsAsync(Routine());
        _index.Setup(m => m.GetBySymbolAndDateAsync("VNINDEX", It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MarketIndex("VNINDEX", new DateTime(2026, 12, 1), 100m, 100m, 96m, 97m, 1));
        (await Suggest().Handle(new GetSuggestedTemplateQuery { UserId = Me, LocalDate = "2026-12-01" }, default))!.Id.Should().Be("crisis");

        _index.Setup(m => m.GetBySymbolAndDateAsync("VNINDEX", It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MarketIndex("VNINDEX", new DateTime(2026, 12, 1), 100m, 100m, 96m, 97.1m, 1));
        (await Suggest().Handle(new GetSuggestedTemplateQuery { UserId = Me, LocalDate = "2026-12-01" }, default))!.Id.Should().Be("swing-trading");
    }

    [Fact]
    public async Task template_list_carries_hint_and_auto_check()
    {
        _templates.Setup(t => t.GetAllForUserAsync(Me, It.IsAny<CancellationToken>())).ReturnsAsync(new[] { Template() });

        var list = (await new GetRoutineTemplatesQueryHandler(_templates.Object).Handle(new GetRoutineTemplatesQuery { UserId = Me }, default)).ToList();

        list.Single().Items[0].Hint.Should().Be("vì sao");
        list.Single().Items[0].AutoCheck.Should().Be("MoodLoggedToday");
        list.Single().IsBuiltIn.Should().BeTrue();
        list.Single().IsSuggested.Should().BeFalse();
    }

    [Theory]
    [InlineData(2026, 11, 28, 17, DateTimeKind.Utc)]          // dạng thật trên Mongo: nửa đêm giờ VN 29/11 là 17:00Z ngày 28/11
    [InlineData(2026, 11, 29, 0, DateTimeKind.Unspecified)]   // dạng chỉ-ngày
    public async Task the_mood_is_looked_up_by_the_vietnam_calendar_date_of_the_routine_in_both_stored_shapes(int y, int m, int d, int h, DateTimeKind kind)
    {
        var r = DailyRoutine.CreateFromTemplate(Me, Day, Template(), 0, 0);
        // CreateFromTemplate cắt về .Date; dạng thật trên Mongo (17:00Z) chỉ có khi đọc từ DB, nên đặt trực tiếp như bộ đọc làm.
        typeof(DailyRoutine).GetProperty(nameof(DailyRoutine.Date))!.SetValue(r, new DateTime(y, m, d, h, 0, 0, kind));
        var checkedAt = new DateTime(2026, 11, 29, 2, 0, 0, DateTimeKind.Utc);
        _moods.Setup(x => x.GetByUserAndDateAsync(Me, "2026-11-29", It.IsAny<CancellationToken>()))
            .ReturnsAsync(MoodCheckIn.Create(Me, "2026-11-29", MoodState.Calm, checkedAt, MoodChange.SourceWeb));

        var dto = await RoutineDtoMapper.MapAsync(r, _moods.Object, default);

        dto.Items[0].AutoChecked.Should().BeTrue();
        dto.Items[0].AutoCheckedAt.Should().Be(checkedAt);
        _moods.Verify(x => x.GetByUserAndDateAsync(Me, "2026-11-28", It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void a_template_without_required_items_reports_progress_over_all_items()
    {
        var t = new RoutineTemplate(null, "Tuỳ chọn", "📋", "Research", 10, new List<RoutineItemTemplate>
        {
            new() { Index = 0, Label = "a", Group = "g", IsRequired = false },
            new() { Index = 1, Label = "b", Group = "g", IsRequired = false },
            new() { Index = 2, Label = "c", Group = "g", IsRequired = false }
        });
        var r = DailyRoutine.CreateFromTemplate(Me, Day, t, 0, 0);
        r.CompleteItem(0);

        var dto = RoutineDtoMapper.Map(r, null);

        dto.RequiredCount.Should().Be(0);
        dto.ProgressPercent.Should().Be(33.3m);
    }

    // ---------------- công cụ MCP: chỉ đọc

    private GetDailyRoutineForAgentQueryHandler Agent(Mock<IMediator>? mediator = null, TimeProvider? clock = null)
        => new(_routines.Object, _moods.Object, (mediator ?? new Mock<IMediator>()).Object, clock);

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static string TodayVn => VietnamDate.Today(DateTime.UtcNow).ToString("yyyy-MM-dd");

    [Fact]
    public async Task agent_view_of_an_existing_routine_returns_its_items_and_never_writes()
    {
        var today = VietnamDate.Today(DateTime.UtcNow);
        var r = DailyRoutine.CreateFromTemplate(Me, today, Template(), 3, 7);
        r.CompleteItem(1);
        r.Items[2].Note = "giữ nguyên";
        _routines.Setup(x => x.GetByUserIdAndDateAsync(Me, today, It.IsAny<CancellationToken>())).ReturnsAsync(r);
        _moods.Setup(m => m.GetByUserAndDateAsync(Me, TodayVn, It.IsAny<CancellationToken>())).ReturnsAsync(Mood(MoodState.Calm, MoodChange.SourceWeb, TodayVn));

        var d = await Agent().Handle(new GetDailyRoutineForAgentQuery { UserId = Me }, default);

        d.Exists.Should().BeTrue();
        d.Date.Should().Be(TodayVn);
        d.TemplateId.Should().Be("swing-trading");
        d.Items.Should().HaveCount(3);
        d.Items[0].AutoChecked.Should().BeTrue();
        d.Items[1].IsCompleted.Should().BeTrue();
        d.Items[2].Note.Should().Be("giữ nguyên");
        d.RequiredCount.Should().Be(2);
        d.RequiredCompletedCount.Should().Be(1);
        d.CurrentStreak.Should().Be(3);
        d.LongestStreak.Should().Be(7);
        _routines.Verify(x => x.AddAsync(It.IsAny<DailyRoutine>(), It.IsAny<CancellationToken>()), Times.Never);
        _routines.Verify(x => x.UpdateAsync(It.IsAny<DailyRoutine>(), It.IsAny<CancellationToken>()), Times.Never);
        _routines.Verify(x => x.HardDeleteAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task agent_view_reads_the_vietnam_calendar_day_not_the_utc_day()
    {
        // 18:00Z ngày 29/11 là 01:00 sáng 30/11 giờ Việt Nam: phải đọc routine của NGÀY VIỆT NAM (30/11), không phải ngày UTC (29/11).
        var r = Routine();
        _routines.Setup(x => x.GetByUserIdAndDateAsync(Me, new DateTime(2026, 11, 30), It.IsAny<CancellationToken>())).ReturnsAsync(r);
        MoodIs(null);

        var d = await Agent(clock: new FixedClock(new DateTimeOffset(2026, 11, 29, 18, 0, 0, TimeSpan.Zero)))
            .Handle(new GetDailyRoutineForAgentQuery { UserId = Me }, default);

        d.Exists.Should().BeTrue();
        d.Date.Should().Be("2026-11-30");
        _routines.Verify(x => x.GetByUserIdAndDateAsync(Me, new DateTime(2026, 11, 29), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task agent_view_carries_completion_times_and_counts_only_required_items_as_required_progress()
    {
        var today = VietnamDate.Today(DateTime.UtcNow);
        var r = DailyRoutine.CreateFromTemplate(Me, today, Template(), 0, 0);
        r.CompleteItem(1);   // bắt buộc
        r.CompleteItem(2);   // tuỳ chọn: CompletedCount = 2 nhưng RequiredCompletedCount = 1
        _routines.Setup(x => x.GetByUserIdAndDateAsync(Me, today, It.IsAny<CancellationToken>())).ReturnsAsync(r);
        MoodIs(null);
        _moods.Setup(m => m.GetByUserAndDateAsync(Me, TodayVn, It.IsAny<CancellationToken>())).ReturnsAsync((MoodCheckIn?)null);

        var d = await Agent().Handle(new GetDailyRoutineForAgentQuery { UserId = Me }, default);

        d.RequiredCompletedCount.Should().Be(1);
        d.Items[0].CompletedAt.Should().BeNull();
        d.Items[1].CompletedAt.Should().NotBeNull().And.Be(r.Items[1].CompletedAt);
        d.Items[2].CompletedAt.Should().NotBeNull().And.Be(r.Items[2].CompletedAt);
    }

    [Fact]
    public async Task agent_view_without_a_routine_today_previews_the_suggested_template_and_creates_nothing()
    {
        var today = VietnamDate.Today(DateTime.UtcNow);
        _routines.Setup(x => x.GetByUserIdAndDateAsync(Me, today, It.IsAny<CancellationToken>())).ReturnsAsync((DailyRoutine?)null);
        var mediator = new Mock<IMediator>();
        GetSuggestedTemplateQuery? sent = null;
        mediator.Setup(m => m.Send(It.IsAny<GetSuggestedTemplateQuery>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<RoutineTemplateDto?>, CancellationToken>((q, _) => sent = (GetSuggestedTemplateQuery)q)
            .ReturnsAsync(RoutineDtoMapper.MapTemplate(Template("research"), true));

        var d = await Agent(mediator).Handle(new GetDailyRoutineForAgentQuery { UserId = Me }, default);

        d.Exists.Should().BeFalse();
        d.TemplateId.Should().Be("research");
        d.Items.Should().HaveCount(3).And.OnlyContain(i => !i.IsCompleted && !i.AutoChecked);
        d.Items[0].Hint.Should().Be("vì sao");
        d.RequiredCount.Should().Be(2);
        d.RequiredCompletedCount.Should().Be(0);
        d.IsFullyCompleted.Should().BeFalse();
        sent!.UserId.Should().Be(Me);
        sent.LocalDate.Should().Be(TodayVn);
        _routines.Verify(x => x.AddAsync(It.IsAny<DailyRoutine>(), It.IsAny<CancellationToken>()), Times.Never);
        _templates.Verify(t => t.AddAsync(It.IsAny<RoutineTemplate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task agent_view_fails_loudly_when_no_template_exists()
    {
        _routines.Setup(x => x.GetByUserIdAndDateAsync(Me, It.IsAny<DateTime>(), It.IsAny<CancellationToken>())).ReturnsAsync((DailyRoutine?)null);
        var mediator = new Mock<IMediator>();
        mediator.Setup(m => m.Send(It.IsAny<GetSuggestedTemplateQuery>(), It.IsAny<CancellationToken>())).ReturnsAsync((RoutineTemplateDto?)null);

        var act = () => Agent(mediator).Handle(new GetDailyRoutineForAgentQuery { UserId = Me }, default);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public void the_agent_dto_exposes_a_fixed_allow_list_of_fields_and_no_verdict_words()
    {
        typeof(DailyRoutineForAgentDto).GetProperties().Select(p => p.Name).Should().BeEquivalentTo(new[]
        {
            "Date", "Exists", "TemplateId", "TemplateName", "Items", "RequiredCount", "RequiredCompletedCount", "IsFullyCompleted", "CurrentStreak", "LongestStreak"
        });
        typeof(AgentRoutineItemDto).GetProperties().Select(p => p.Name).Should().BeEquivalentTo(new[]
        {
            "Index", "Label", "Group", "Link", "Hint", "IsRequired", "IsCompleted", "CompletedAt", "AutoChecked", "AutoCheckedAt", "Note"
        });
    }
}
