using System.Text.RegularExpressions;
using FluentAssertions;
using InvestmentApp.Application.Lessons;
using InvestmentApp.Infrastructure.Lessons;
using Xunit;

namespace InvestmentApp.Infrastructure.Tests.Lessons;

/// <summary>Khoá danh mục bài học nhúng (ADR-0030): cấu trúc, mã chủ đề trợ giúp thật, route thật, tiếng Việt có dấu.</summary>
public class LessonCatalogTests
{
    private static readonly LessonCatalog Catalog = new();

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "frontend", "src", "assets", "docs")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("Không tìm thấy thư mục gốc repo (frontend/src/assets/docs).");
    }

    private static HashSet<string> HelpTopicIds() =>
        Directory.GetFiles(Path.Combine(RepoRoot(), "frontend", "src", "assets", "docs"), "*.md")
            .Select(f => Path.GetFileNameWithoutExtension(f)!).ToHashSet();

    private static HashSet<string> AppRoutePaths() =>
        Regex.Matches(File.ReadAllText(Path.Combine(RepoRoot(), "frontend", "src", "app", "app.routes.ts")), @"path:\s*'([^']*)'")
            .Select(m => m.Groups[1].Value).ToHashSet();

    [Fact]
    public void Has_at_least_the_ten_starter_lessons_with_unique_ids_titles_and_orders()
    {
        Catalog.Lessons.Count.Should().BeGreaterThanOrEqualTo(10);
        Catalog.Lessons.Select(l => l.Id).Should().OnlyHaveUniqueItems();
        Catalog.Lessons.Select(l => l.Title).Should().OnlyHaveUniqueItems();
        Catalog.Lessons.Select(l => l.Order).Should().OnlyHaveUniqueItems().And.OnlyContain(o => o > 0);
        Catalog.Lessons.Select(l => l.Id).Should().OnlyContain(id => Regex.IsMatch(id, "^[a-z0-9-]+$"), "mã bài là slug ASCII, dùng trong URL");
    }

    [Fact]
    public void Lists_are_ordered_by_order_in_the_catalog_itself()
    {
        Catalog.Lessons.Select(l => l.Order).Should().BeInAscendingOrder();
    }

    [Fact]
    public void Every_topic_id_is_a_real_help_topic_file_name()
    {
        var topics = HelpTopicIds();
        topics.Count.Should().BeGreaterThanOrEqualTo(13, "đọc đúng thư mục docs");
        foreach (var l in Catalog.Lessons) topics.Should().Contain(l.TopicId, $"bài {l.Id} trỏ vào chủ đề trợ giúp có thật");
    }

    [Fact]
    public void Kind_is_app_or_concept_and_both_kinds_exist()
    {
        Catalog.Lessons.Select(l => l.Kind).Should().OnlyContain(k => k == "app" || k == "concept");
        Catalog.Lessons.Select(l => l.Kind).Distinct().Should().BeEquivalentTo(new[] { "app", "concept" });
    }

    [Fact]
    public void Every_lesson_has_a_read_step_and_at_least_one_quiz_and_a_sane_duration()
    {
        foreach (var l in Catalog.Lessons)
        {
            l.Steps.Should().Contain(s => s.Type == LessonStep.Read, l.Id);
            l.QuizCount.Should().BeGreaterThanOrEqualTo(1, l.Id);
            l.Minutes.Should().BeInRange(1, 10, l.Id);
            l.Steps.Select(s => s.Type).Should().OnlyContain(t => t == "read" || t == "quiz" || t == "try", l.Id);
        }
    }

    [Fact]
    public void Quiz_steps_have_two_to_four_distinct_options_an_in_range_answer_and_an_explanation()
    {
        foreach (var q in Catalog.Lessons.SelectMany(l => l.Steps.Where(s => s.Type == LessonStep.Quiz).Select(s => (l.Id, s))))
        {
            var (id, s) = q;
            s.Question.Should().NotBeNullOrWhiteSpace(id);
            s.Options.Should().NotBeNull(id);
            s.Options!.Count.Should().BeInRange(2, 4, id);
            s.Options.Should().OnlyHaveUniqueItems(id);
            s.Options.Should().OnlyContain(o => !string.IsNullOrWhiteSpace(o), id);
            s.AnswerIndex.Should().NotBeNull(id);
            s.AnswerIndex!.Value.Should().BeInRange(0, s.Options.Count - 1, id);
            s.Explain.Should().NotBeNullOrWhiteSpace(id);
        }
    }

    [Fact]
    public void Answers_are_not_always_the_first_option()
    {
        var idx = Catalog.Lessons.SelectMany(l => l.Steps).Where(s => s.Type == LessonStep.Quiz).Select(s => s.AnswerIndex!.Value).ToList();
        idx.Distinct().Count().Should().BeGreaterThan(1, "đáp án đúng không được luôn ở một vị trí");
    }

    [Fact]
    public void Read_steps_have_markdown_and_try_steps_have_a_tour_id_and_a_real_app_route()
    {
        var routes = AppRoutePaths();
        routes.Should().Contain("trade-plan", "đọc đúng app.routes.ts");
        foreach (var l in Catalog.Lessons)
            foreach (var s in l.Steps)
            {
                if (s.Type == LessonStep.Read) s.Markdown.Should().NotBeNullOrWhiteSpace(l.Id);
                if (s.Type != LessonStep.Try) continue;
                s.TourId.Should().NotBeNullOrWhiteSpace(l.Id);
                s.Route.Should().StartWith("/", l.Id);
                RouteExists(routes, s.Route!).Should().BeTrue($"bài {l.Id}: route {s.Route} phải khớp một route trong app.routes.ts");
            }
    }

    /// <summary>Route có tham số (`symbol-timeline/:symbol`) khớp URL cụ thể (`/symbol-timeline/FPT`): mỗi đoạn `:x` khớp đúng một đoạn không rỗng.</summary>
    private static bool RouteExists(HashSet<string> routes, string url)
    {
        var path = url.TrimStart('/').Split('?', '#')[0];
        return routes.Any(r => Regex.IsMatch(path, "^" + Regex.Replace(Regex.Escape(r), @":[A-Za-z]+", "[^/]+") + "$"));
    }

    [Fact]
    public void Param_routes_match_a_concrete_url_but_a_missing_page_does_not()
    {
        var routes = AppRoutePaths();
        RouteExists(routes, "/symbol-timeline/FPT").Should().BeTrue();
        RouteExists(routes, "/trade-plan").Should().BeTrue();
        RouteExists(routes, "/trang-khong-co").Should().BeFalse();
        RouteExists(routes, "/symbol-timeline/FPT/them").Should().BeFalse();
    }

    [Fact]
    public void Market_relation_lesson_numbers_match_the_calculator_and_it_is_not_advice()
    {
        // SymbolVsMarketCalculator.cs:13-23: 20/60 phiên, tương quan cửa sổ ≤60 và hiện từ 40, dải ±2%, phiên giảm là VN-Index giảm hơn 1%, ≥5 phiên mới có trung bình.
        InvestmentApp.Application.MarketData.Index.SymbolVsMarketCalculator.ShortReturnSessions.Should().Be(20);
        InvestmentApp.Application.MarketData.Index.SymbolVsMarketCalculator.LongReturnSessions.Should().Be(60);
        InvestmentApp.Application.MarketData.Index.SymbolVsMarketCalculator.CorrelationMaxWindow.Should().Be(60);
        InvestmentApp.Application.MarketData.Index.SymbolVsMarketCalculator.CorrelationMinReturns.Should().Be(40);
        InvestmentApp.Application.MarketData.Index.SymbolVsMarketCalculator.RelativeStrengthBandPct.Should().Be(2m);
        InvestmentApp.Application.MarketData.Index.SymbolVsMarketCalculator.DownDayThreshold.Should().Be(-0.01m);
        InvestmentApp.Application.MarketData.Index.SymbolVsMarketCalculator.DownDayMinSessions.Should().Be(5);

        var lesson = Catalog.Find("ma-va-thi-truong")!;
        lesson.TopicId.Should().Be("phan-tich-thi-truong");
        lesson.Kind.Should().Be("concept");
        lesson.QuizCount.Should().BeGreaterThanOrEqualTo(2);
        var @try = lesson.Steps.Single(st => st.Type == LessonStep.Try);
        @try.TourId.Should().Be("symbol-timeline");
        @try.Route.Should().Be("/symbol-timeline/FPT");

        var text = AllText("ma-va-thi-truong");
        text.Should().Contain("beta").And.Contain("tương quan").And.Contain("sức mạnh tương đối");
        text.Should().Contain("không phải tương quan", "beta không phải tương quan");
        text.Should().Contain("100").And.Contain("phiên đầu");
        text.Should().Contain("**±2%**").And.Contain("**40**").And.Contain("**60**").And.Contain("hơn 1%").And.Contain("**5**");
        text.Should().Contain("không phải khuyến nghị");
        text.Should().NotMatchRegex(@"(?i)\b(nên|hãy) (mua|bán)\b|chờ mua");
    }

    [Fact]
    public void Find_returns_the_lesson_by_exact_id_and_null_otherwise()
    {
        var first = Catalog.Lessons[0];
        Catalog.Find(first.Id).Should().BeSameAs(first);
        Catalog.Find("khong-co-bai-nay").Should().BeNull();
        Catalog.Find(first.Id.ToUpperInvariant()).Should().BeNull("mã bài so khớp chính xác");
    }

    [Fact]
    public void Risk_lesson_states_no_default_for_values_whose_backend_and_form_defaults_disagree()
    {
        // maxDrawdownAlertPercent: backend 10 vs form điền sẵn 15; maxPortfolioRiskPercent: backend 5 vs form 2. Chủ sở hữu chưa chốt, nên bài không nêu số mặc định.
        var text = string.Join(" ", Catalog.Find("doc-trang-rui-ro")!.Steps.Select(s => s.Markdown ?? ""));
        text.Should().Contain("do chính bạn đặt");
        text.Should().NotMatchRegex(@"sụt giảm\s*\*{0,2}\d");
        text.Should().NotMatchRegex(@"rủi ro danh mục tối đa\s*\*{0,2}\d");
    }

    private static string AllText(string lessonId)
        => string.Join(" ", VisibleText(Catalog.Find(lessonId)!).Select(t => t.Item2));

    [Fact]
    public void Missing_stop_loss_is_not_called_the_first_card_to_handle()
    {
        // GetDecisionQueueQuery: MissingStopLoss là Warning (dưới Critical) và thấp nhất ở DedupeRank. Nguồn của câu sai là quan-ly-rui-ro.md.
        foreach (var l in Catalog.Lessons) AllText(l.Id).Should().NotContain("xử lý trước tiên", l.Id);
        AllText("cat-lo-dat-o-dau").Should().Contain("Lưu ý").And.Contain("Khẩn cấp");
        var doc = File.ReadAllText(Path.Combine(RepoRoot(), "frontend", "src", "assets", "docs", "quan-ly-rui-ro.md"));
        doc.Should().NotContain("đáng xử lý trước tiên");
    }

    [Fact]
    public void Position_sizing_lesson_gives_no_number_for_risk_per_order_because_it_comes_from_the_risk_profile()
    {
        // trade-plan.component.ts (trang position-sizing cũ đã gỡ): riskPercent = profile.maxPortfolioRiskPercent khi hồ sơ tải được; backend 5 vs form 2 chưa chốt.
        var text = AllText("co-vi-the-theo-rui-ro");
        text.Should().Contain("Hồ sơ rủi ro");
        text.Should().NotMatchRegex(@"rủi ro (mỗi lệnh|/lệnh)\s*(là|mặc định|:)?\s*\*{0,2}\d");
        text.Should().NotMatchRegex(@"mặc định[^.]{0,20}rủi ro[^.]{0,20}\d");
        foreach (var l in Catalog.Lessons)
            string.Join(" ", l.Steps.Select(s => s.Markdown ?? "")).Should().NotMatchRegex(@"rủi ro (mỗi lệnh|/lệnh)\s*(là|mặc định|:)?\s*\*{0,2}\d", l.Id);
    }

    [Fact]
    public void Na_for_sector_lives_in_the_trade_plan_lesson_not_the_risk_dashboard_lesson()
    {
        // "n/a" là của ô thông báo ngành ở trang Kế hoạch (trade-plan.component.ts sectorPercentText), không phải một cột của Risk Dashboard.
        AllText("doc-trang-rui-ro").Should().NotContain("n/a");
        var plan = AllText("tao-ke-hoach-giao-dich");
        plan.Should().Contain("n/a").And.Contain("ngành");
        // RiskCalculationService.cs:434-443: mã chưa biết ngành thì ô thông báo KHÔNG hiện (trade-plan.component.ts:1748); "n/a" chỉ khi đã biết ngành nhưng tổng giá trị danh mục ≤ 0.
        plan.Should().Contain("tổng giá trị danh mục chưa dương");
        plan.Should().NotContain("thiếu thông tin ngành");
        plan.Should().NotContain("chưa có thông tin ngành");
        AllText("doc-trang-rui-ro").Should().Contain("trên 15% là **Drawdown cao**");
    }

    [Fact]
    public void Daily_routine_lesson_names_the_template_whose_in_session_steps_are_optional_and_states_the_overrides()
    {
        // routine_templates.json: swing-trading: mọi bước Trong phiên tuỳ chọn; dca/onboarding/crisis có bước Trong phiên bắt buộc.
        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(
            Path.Combine(RepoRoot(), "src", "InvestmentApp.Infrastructure", "Seed", "Data", "routine_templates.json")));
        bool InSessionAllOptional(string id) => doc.RootElement.EnumerateArray().Single(t => t.GetProperty("Id").GetString() == id)
            .GetProperty("Items").EnumerateArray().Where(i => i.GetProperty("Group").GetString() == "Trong phiên")
            .All(i => !i.GetProperty("IsRequired").GetBoolean());
        InSessionAllOptional("swing-trading").Should().BeTrue("bài nói Giao dịch viên — ngày có bước Trong phiên tuỳ chọn");
        InSessionAllOptional("dca").Should().BeFalse("bài nói DCA có bước Trong phiên bắt buộc");

        var text = AllText("thoi-quen-hang-ngay");
        text.Should().Contain("Giao dịch viên — ngày");
        text.Should().NotMatchRegex("các bước \"Trong phiên\" là tuỳ chọn");
        text.Should().Contain("DCA");
        text.Should().Contain("lần đầu").And.Contain("Onboarding");
        text.Should().Contain("VN-Index giảm từ 3%").And.Contain("Crisis");
    }

    [Fact]
    public void Routine_steps_do_not_send_the_user_to_the_wizard_without_a_plan_except_the_dca_step()
    {
        // E2: /trade-wizard cần planId, không có thì chuyển sang /trade-plan. Bước cắt lỗ phải mở vị thế, không mở wizard.
        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(
            Path.Combine(RepoRoot(), "src", "InvestmentApp.Infrastructure", "Seed", "Data", "routine_templates.json")));
        var wizardSteps = doc.RootElement.EnumerateArray()
            .SelectMany(t => t.GetProperty("Items").EnumerateArray().Select(i => (Template: t.GetProperty("Id").GetString(), Label: i.GetProperty("Label").GetString(), Link: i.GetProperty("Link").GetString())))
            .ToList();

        wizardSteps.Single(i => i.Label == "Quyết định cắt lỗ nếu cần").Link.Should().Be("/positions");
        wizardSteps.Where(i => i.Link == "/trade-wizard").Select(i => i.Label)
            .Should().OnlyContain(l => l == "Đặt lệnh DCA theo kế hoạch" || l == "Thực hiện một kế hoạch qua Wizard");
    }

    [Fact]
    public void Suggested_template_overrides_stated_in_the_lesson_match_the_code()
    {
        InvestmentApp.Application.DailyRoutines.Queries.GetSuggestedTemplate.GetSuggestedTemplateQueryHandler.PickTemplateId(true, true, DayOfWeek.Saturday).Should().Be("onboarding");
        InvestmentApp.Application.DailyRoutines.Queries.GetSuggestedTemplate.GetSuggestedTemplateQueryHandler.PickTemplateId(false, true, DayOfWeek.Saturday).Should().Be("crisis");
    }

    [Fact]
    public void One_r_lesson_says_it_is_for_buy_orders_and_that_a_sell_has_none()
    {
        // TradePlan.InitialRisk: null với lệnh bán và SL không thấp hơn giá vào.
        AllText("r-va-1r").Should().Contain("lệnh mua").And.Contain("lệnh bán");
    }

    [Fact]
    public void Trade_plan_lesson_says_purpose_locks_at_the_first_fill()
    {
        // TradePlan.LockEstimateAndRecordGate: Purpose khoá cùng 1R ở lần khớp đầu tiên, không phải "trước khi khớp".
        var text = AllText("tao-ke-hoach-giao-dich");
        text.Should().Contain("lần khớp đầu tiên");
        text.Should().NotContain("đã khoá trước khi khớp");
    }

    [Fact]
    public void All_learner_visible_text_is_vietnamese_with_diacritics()
    {
        foreach (var (where, text) in Catalog.Lessons.SelectMany(VisibleText))
            UnaccentedVietnamese.Find(text).Should().BeEmpty($"{where}: \"{text}\" có từ tiếng Việt không dấu");
    }

    private static IEnumerable<(string, string)> VisibleText(Lesson l)
    {
        yield return (l.Id + ".title", l.Title);
        foreach (var s in l.Steps)
        {
            if (s.Markdown is not null) yield return (l.Id + ".markdown", s.Markdown);
            if (s.Question is not null) yield return (l.Id + ".question", s.Question);
            if (s.Explain is not null) yield return (l.Id + ".explain", s.Explain);
            foreach (var o in s.Options ?? Array.Empty<string>()) yield return (l.Id + ".option", o);
        }
    }
}

public class UnaccentedVietnameseLintTests
{
    [Theory]
    [InlineData("Ban co the khong dau")]
    [InlineData("so tien duoc phep mat")]
    [InlineData("Gia tri giao dich")]
    [InlineData("Trang nay lam gi")]
    [InlineData("cua nguoi dung")]
    public void Flags_common_unaccented_words(string text) =>
        UnaccentedVietnamese.Find(text).Should().NotBeEmpty();

    [Theory]
    [InlineData("Bạn có thể")]
    [InlineData("Số tiền được phép mất")]
    [InlineData("R:R = 1:3, ROE từ 12%")]
    [InlineData("Half-Kelly và EV")]
    public void Accepts_proper_text_and_neutral_tokens(string text) =>
        UnaccentedVietnamese.Find(text).Should().BeEmpty();
}
