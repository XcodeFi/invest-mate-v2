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
                routes.Should().Contain(s.Route!.TrimStart('/'), $"bài {l.Id}: route phải có trong app.routes.ts");
            }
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
