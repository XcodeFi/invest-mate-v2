using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using FluentAssertions;
using InvestmentApp.Application.DailyRoutines.Queries.GetSuggestedTemplate;
using InvestmentApp.Domain.Entities;
using InvestmentApp.Domain.ValueObjects;
using InvestmentApp.Infrastructure.Seed;
using Xunit;

namespace InvestmentApp.Infrastructure.Tests.Seed;

public class RoutineSeedTests
{
    private static List<RoutineTemplate> Seed()
    {
        var asm = typeof(RoutineSeedPlanner).Assembly;
        var name = asm.GetManifestResourceNames().Single(n => n.EndsWith("routine_templates.json", StringComparison.OrdinalIgnoreCase));
        using var stream = asm.GetManifestResourceStream(name)!;
        return JsonSerializer.Deserialize<List<RoutineTemplate>>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
    }

    private static string RepoFile(string relative)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, relative))) dir = dir.Parent;
        return dir == null ? throw new FileNotFoundException(relative) : Path.Combine(dir.FullName, relative);
    }

    private static RoutineTemplate Get(string id) => Seed().Single(t => t.Id == id);

    // ---------------- nội dung các mẫu có sẵn

    [Fact]
    public void the_seed_holds_the_seven_built_in_templates_under_their_stable_ids()
    {
        Seed().Select(t => t.Id).Should().Equal("swing-trading", "dca", "research", "onboarding", "crisis", "investor-weekly", "office-worker");
        Seed().Should().OnlyContain(t => t.UserId == null && !t.IsDeleted);
        Seed().Select(t => t.SortOrder).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void renamed_templates_keep_their_ids_because_code_refers_to_them()
    {
        Get("swing-trading").Name.Should().Be("Giao dịch viên — ngày");
        Get("research").Name.Should().Be("Cuối tuần — review");
        Get("investor-weekly").Name.Should().Be("Nhà đầu tư — tuần");
        Get("office-worker").Name.Should().Be("Giao dịch viên văn phòng");
    }

    [Fact]
    public void every_template_has_unique_item_indexes_and_labels_and_at_least_one_required_item()
    {
        foreach (var t in Seed())
        {
            t.Items.Select(i => i.Index).Should().OnlyHaveUniqueItems($"{t.Id}: Index là khoá của mục trong ngày");
            t.Items.Select(i => i.Label).Should().OnlyHaveUniqueItems(t.Id);
            t.Items.Should().Contain(i => i.IsRequired, $"{t.Id}: cần ít nhất một mục bắt buộc để ngày có thể hoàn thành");
            t.Items.Should().OnlyContain(i => i.Group == "Sáng" || i.Group == "Trong phiên" || i.Group == "Cuối ngày", $"{t.Id}: giao diện chỉ gom ba nhóm này");
        }
    }

    [Fact]
    public void the_daily_trader_template_makes_an_empty_trading_day_complete()
    {
        var t = Get("swing-trading");
        t.Items.Where(i => i.Group == "Trong phiên").Should().OnlyContain(i => !i.IsRequired, "ngày không có lệnh là một ngày đủ");
        t.Items.Single(i => i.Label == "Ghi tâm trạng hôm nay").AutoCheck.Should().Be(RoutineAutoCheck.MoodLoggedToday);
    }

    [Fact]
    public void the_office_worker_template_has_three_touchpoints_with_default_times_and_never_relies_on_app_alerts()
    {
        var t = Get("office-worker");
        t.Items.Where(i => i.Group == "Sáng").Should().OnlyContain(i => i.Label.Contains("08:00"));
        t.Items.Where(i => i.Group == "Trong phiên").Should().OnlyContain(i => i.IsRequired == false);
        t.Items.Where(i => i.Group == "Cuối ngày" && i.Label.Contains("17:30")).Should().NotBeEmpty();
        t.Items.Should().OnlyContain(i => i.Link != "/alerts", "cảnh báo giá của app chưa có đường bắn thật nên không được là cột đỡ của routine");
        string.Join(' ', t.Items.Select(i => i.Label + " " + i.Hint)).Should().Contain("công ty chứng khoán").And.Contain("App không đặt lệnh");
    }

    [Fact]
    public void the_weekend_review_has_the_adjustment_step_as_required_and_makes_no_promise_about_drawdown_in_r()
    {
        var t = Get("research");
        var adjust = t.Items.Single(i => i.Label.StartsWith("MỘT điều chỉnh"));
        adjust.IsRequired.Should().BeTrue();
        adjust.Hint.Should().Contain("KHÔNG tự chỉnh công thức Half-Kelly theo tuần");
        string.Join(' ', t.Items.Select(i => i.Label)).Should().NotContainEquivalentOf("sụt giảm lớn nhất").And.NotContainEquivalentOf("drawdown");
        t.Items.Single(i => i.Label.StartsWith("Độ khớp ước lượng")).Label.Should().Contain("15");
    }

    [Fact]
    public void the_weekly_investor_template_does_not_name_a_valuation_feature_that_is_not_on_master()
    {
        string.Join(' ', Get("investor-weekly").Items.Select(i => i.Label + " " + i.Hint)).Should()
            .NotContainEquivalentOf("đắt").And.NotContainEquivalentOf("rẻ").And.NotContainEquivalentOf("ngành");
    }

    [Fact]
    public void only_the_known_auto_check_key_appears_and_only_on_the_mood_item()
    {
        var withAuto = Seed().SelectMany(t => t.Items.Select(i => (t.Id, i))).Where(x => x.i.AutoCheck != null).ToList();
        withAuto.Should().NotBeEmpty();
        withAuto.Should().OnlyContain(x => RoutineAutoCheck.IsKnown(x.i.AutoCheck));
        withAuto.Should().OnlyContain(x => x.i.Link == "/mood-journal");
    }

    [Fact]
    public void every_hint_is_one_line_and_every_label_is_non_empty()
    {
        foreach (var i in Seed().SelectMany(t => t.Items))
        {
            i.Label.Trim().Should().NotBeEmpty();
            if (i.Hint != null) i.Hint.Should().NotContain("\n").And.HaveLength(i.Hint.Trim().Length);
        }
    }

    // ---------------- liên kết là tuyến thật

    [Fact]
    public void every_seed_link_resolves_to_a_route_in_the_app()
    {
        var routes = File.ReadAllText(RepoFile("frontend/src/app/app.routes.ts"));
        var paths = Regex.Matches(routes, "path:\\s*'([^']*)'").Select(m => m.Groups[1].Value).ToHashSet();

        foreach (var t in Seed())
            foreach (var i in t.Items.Where(i => i.Link != null))
            {
                i.Link.Should().StartWith("/", $"{t.Id}#{i.Index}");
                var first = i.Link!.TrimStart('/').Split('/')[0];
                paths.Should().Contain(first, $"{t.Id}#{i.Index}: {i.Link} không có trong app.routes.ts");
            }
    }

    // ---------------- khớp với luật gợi ý

    [Fact]
    public void the_suggestion_rule_agrees_with_the_days_recorded_on_the_templates()
    {
        foreach (var t in Seed().Where(t => t.AutoSuggestDaysOfWeek != null))
            foreach (var d in t.AutoSuggestDaysOfWeek!)
                GetSuggestedTemplateQueryHandler.PickTemplateId(false, false, (DayOfWeek)d).Should().Be(t.Id, $"{t.Id} ghi ngày {d}");
        Seed().Where(t => t.AutoSuggestDaysOfWeek != null).SelectMany(t => t.AutoSuggestDaysOfWeek!).Should().OnlyHaveUniqueItems("mỗi thứ chỉ có một mẫu");
    }

    // ---------------- kế hoạch upsert

    private static RoutineTemplate Built(string id, string name = "Mẫu") => new(null, name, "📋", "Trading", 10, new List<RoutineItemTemplate>()) { Id = id };

    [Fact]
    public void a_missing_built_in_is_inserted_and_a_different_one_is_replaced_and_an_identical_one_is_left_alone()
    {
        var existing = new[] { Built("a", "Cũ"), Built("c") };
        var seed = new[] { Built("a", "Mới"), Built("b"), Built("c") };
        foreach (var t in existing.Concat(seed)) { t.CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc); t.UpdatedAt = t.CreatedAt; }

        var plan = RoutineSeedPlanner.Plan(seed, existing);

        plan.Select(s => (s.Template.Id, s.Action)).Should().Equal(("a", RoutineSeedAction.Replace), ("b", RoutineSeedAction.Insert), ("c", RoutineSeedAction.Unchanged));
    }

    [Fact]
    public void the_stored_created_at_is_kept_so_a_second_run_changes_nothing()
    {
        var stored = Built("a");
        stored.CreatedAt = new DateTime(2026, 3, 18, 0, 0, 0, DateTimeKind.Utc);
        stored.UpdatedAt = new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc);
        var fresh = Built("a");
        fresh.CreatedAt = new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc);
        fresh.UpdatedAt = stored.UpdatedAt;

        var plan = RoutineSeedPlanner.Plan(new[] { fresh }, new[] { stored });

        plan.Single().Action.Should().Be(RoutineSeedAction.Unchanged);
        plan.Single().Template.CreatedAt.Should().Be(stored.CreatedAt);
    }

    [Fact]
    public void a_user_owned_template_with_the_same_id_is_never_replaced()
    {
        var mine = new RoutineTemplate("u-1", "Của tôi", "📋", "Trading", 10, new List<RoutineItemTemplate>()) { Id = "swing-trading" };

        var plan = RoutineSeedPlanner.Plan(new[] { Built("swing-trading") }, new[] { mine });

        plan.Single().Action.Should().Be(RoutineSeedAction.SkipUserOwned);
    }

    [Fact]
    public void a_seed_row_that_carries_a_user_id_is_never_written()
    {
        var bad = new RoutineTemplate("u-1", "Lạc", "📋", "Trading", 10, new List<RoutineItemTemplate>()) { Id = "x" };

        RoutineSeedPlanner.Plan(new[] { bad }, Array.Empty<RoutineTemplate>()).Should().BeEmpty();
    }

    [Fact]
    public void an_item_hint_change_counts_as_a_content_change()
    {
        var a = Built("a"); a.Items.Add(new RoutineItemTemplate { Index = 0, Label = "x", Hint = "cũ" });
        var b = Built("a"); b.Items.Add(new RoutineItemTemplate { Index = 0, Label = "x", Hint = "mới" });
        b.CreatedAt = a.CreatedAt; b.UpdatedAt = a.UpdatedAt;

        RoutineSeedPlanner.Plan(new[] { b }, new[] { a }).Single().Action.Should().Be(RoutineSeedAction.Replace);
    }
}
