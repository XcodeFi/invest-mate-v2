using FluentAssertions;
using InvestmentApp.Application.Common.Interfaces;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Domain.Entities;
using InvestmentApp.Infrastructure.Services;
using MediatR;
using Moq;

namespace InvestmentApp.Infrastructure.Tests.Services;

/// <summary>
/// Use case "journal-review" đọc JournalEntry (nguồn nhật ký duy nhất) và chỉ đưa nhật ký thuộc tài khoản
/// đang gọi vào context gửi mô hình, kể cả khi portfolioId trỏ tới danh mục khác.
/// </summary>
public class AiAssistantServiceJournalReviewOwnershipTests
{
    private const string Caller = "user-1";

    private static AiAssistantService BuildService(Mock<IJournalEntryRepository> journalRepo) =>
        new(
            new Mock<IAiSettingsRepository>().Object,
            new Mock<IAiKeyEncryptionService>().Object,
            new Mock<IAiChatServiceFactory>().Object,
            journalRepo.Object,
            new Mock<ITradeRepository>().Object,
            new Mock<IPortfolioRepository>().Object,
            new Mock<IPnLService>().Object,
            new Mock<ITradePlanRepository>().Object,
            new Mock<IFundamentalDataProvider>().Object,
            new Mock<IStockInfoProvider>().Object,
            new Mock<ITechnicalIndicatorService>().Object,
            new Mock<IRiskCalculationService>().Object,
            new Mock<IRiskProfileRepository>().Object,
            new Mock<IWatchlistRepository>().Object,
            new Mock<IComprehensiveStockDataProvider>().Object,
            new Mock<IFinancialProfileRepository>().Object,
            new PositionSizingService(),
            new Mock<IMarketDataProvider>().Object,
            new Mock<ICapitalFlowRepository>().Object,
            new Mock<IMarketClosureRepository>().Object,
            Microsoft.Extensions.Options.Options.Create(
                new InvestmentApp.Application.Common.SettlementOptions()),
            new Mock<IMediator>().Object);

    private static JournalEntry Journal(string userId, string portfolioId, string content,
        string? emotion = "Bình tĩnh", int? confidence = 5, JournalEntryType type = JournalEntryType.PreTrade, int? rating = null, DateTime? at = null)
    {
        var e = new JournalEntry(userId, "FPT", type, $"Nhật ký {content}", content,
            portfolioId: portfolioId, emotionalState: emotion, confidenceLevel: confidence, timestamp: at);
        if (rating.HasValue) e.SetRating(rating.Value);
        return e;
    }

    private static Task<AiContextResult> JournalReview(AiAssistantService svc, string portfolioId) =>
        svc.BuildContextAsync(
            useCase: "journal-review", userId: Caller, portfolioId: portfolioId,
            tradePlanId: null, symbol: null, question: null, year: null, month: null,
            message: null, history: null);

    [Fact]
    public async Task JournalReview_PortfolioOfAnotherUser_ExcludesTheirJournals()
    {
        // Repo lọc theo userId (không trả mục của người khác); giả lập đúng điều đó: người gọi không có mục nào.
        var repo = new Mock<IJournalEntryRepository>();
        repo.Setup(r => r.GetByUserIdAsync(Caller, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<JournalEntry>());

        var result = await JournalReview(BuildService(repo), "pf-other");

        (result.UserMessage ?? string.Empty).Should().NotContain("NHAT-KY-CUA-NGUOI-KHAC");
        result.ErrorMessage.Should().NotBeNull("không còn nhật ký nào của người gọi để phân tích");
    }

    [Fact]
    public async Task JournalReview_OwnPortfolioWithJournalOfAnotherUser_OnlyOwnJournalsReachTheContext()
    {
        // Phòng thủ chiều sâu: dù repo lỡ trả mục của người khác, handler vẫn phải loại.
        var repo = new Mock<IJournalEntryRepository>();
        repo.Setup(r => r.GetByUserIdAsync(Caller, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[]
            {
                Journal(Caller, "pf-1", "NHAT-KY-HOP-LE"),
                Journal("other-user", "pf-1", "NHAT-KY-KHONG-THUOC"),
            });

        var result = await JournalReview(BuildService(repo), "pf-1");

        result.ErrorMessage.Should().BeNull();
        result.UserMessage.Should().Contain("NHAT-KY-HOP-LE").And.NotContain("NHAT-KY-KHONG-THUOC");
    }

    [Fact]
    public async Task JournalReview_PortfolioFilter_KeepsOnlyEntriesOfThatPortfolio()
    {
        var repo = new Mock<IJournalEntryRepository>();
        repo.Setup(r => r.GetByUserIdAsync(Caller, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { Journal(Caller, "pf-1", "TRONG-DANH-MUC"), Journal(Caller, "pf-2", "DANH-MUC-KHAC") });

        var result = await JournalReview(BuildService(repo), "pf-1");

        result.UserMessage.Should().Contain("TRONG-DANH-MUC").And.NotContain("DANH-MUC-KHAC");
    }

    [Fact]
    public async Task JournalReview_Statistics_AreComputedFromJournalEntries()
    {
        var repo = new Mock<IJournalEntryRepository>();
        repo.Setup(r => r.GetByUserIdAsync(Caller, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[]
            {
                Journal(Caller, "pf-1", "A", emotion: "Sợ hãi", confidence: 8, rating: 4),
                Journal(Caller, "pf-1", "B", emotion: "Sợ hãi", confidence: 4, rating: 2),
                Journal(Caller, "pf-1", "C", emotion: "FOMO", confidence: 6),
            });

        var text = (await JournalReview(BuildService(repo), "pf-1")).UserMessage!;

        text.Should().Contain("<count>3</count>");
        text.Should().Contain("<avg_confidence>6.0/10</avg_confidence>");
        // Chỉ tính các mục có chấm điểm (Rating mặc định null): (4 + 2) / 2 = 3.0, không kéo xuống bởi mục chưa chấm.
        text.Should().Contain("<avg_rating>3.0/5</avg_rating>");
        text.Should().Contain("Sợ hãi: 2 lần (66%)").And.Contain("FOMO: 1 lần (33%)");
    }

    [Fact]
    public async Task JournalReview_QuotesTheEntryContentAndType()
    {
        var repo = new Mock<IJournalEntryRepository>();
        repo.Setup(r => r.GetByUserIdAsync(Caller, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { Journal(Caller, "pf-1", "Mua vì thấy breakout", type: JournalEntryType.PostTrade) });

        var text = (await JournalReview(BuildService(repo), "pf-1")).UserMessage!;

        text.Should().Contain("Mua vì thấy breakout").And.Contain("PostTrade").And.Contain("FPT");
    }

    [Fact]
    public async Task JournalReview_TakesTheTwentyMostRecentEntries()
    {
        var entries = Enumerable.Range(0, 25).Select(i => Journal(Caller, "pf-1", $"MUC-{i:00}-X", at: DateTime.UtcNow.AddDays(-i))).ToArray();
        var repo = new Mock<IJournalEntryRepository>();
        // MUC-00 mới nhất ... MUC-24 cũ nhất; 5 mục cũ nhất phải bị cắt.
        repo.Setup(r => r.GetByUserIdAsync(Caller, It.IsAny<CancellationToken>())).ReturnsAsync(entries);

        var text = (await JournalReview(BuildService(repo), "pf-1")).UserMessage!;

        text.Should().Contain("<count>20</count>").And.Contain("MUC-00-X").And.NotContain("MUC-24-X");
    }

    [Fact]
    public async Task JournalReview_EntryWithNoEmotionConfidenceOrRating_ReportsUnrecordedWithoutThrowing()
    {
        var repo = new Mock<IJournalEntryRepository>();
        repo.Setup(r => r.GetByUserIdAsync(Caller, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { Journal(Caller, "pf-1", "TRONG", emotion: null, confidence: null) });

        var text = (await JournalReview(BuildService(repo), "pf-1")).UserMessage!;

        text.Should().Contain("<count>1</count>");
        text.Should().Contain("Không ghi: 1 lần");
        text.Should().Contain("<avg_confidence>chưa ghi</avg_confidence>");
        text.Should().Contain("<avg_rating>chưa chấm</avg_rating>");
    }

    [Fact]
    public async Task JournalReview_AverageConfidence_IgnoresEntriesWithoutConfidence()
    {
        var repo = new Mock<IJournalEntryRepository>();
        repo.Setup(r => r.GetByUserIdAsync(Caller, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[]
            {
                Journal(Caller, "pf-1", "A", confidence: 8),
                Journal(Caller, "pf-1", "B", confidence: null),
            });

        var text = (await JournalReview(BuildService(repo), "pf-1")).UserMessage!;

        text.Should().Contain("<avg_confidence>8.0/10</avg_confidence>");
    }
}
