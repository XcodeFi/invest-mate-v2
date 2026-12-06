using FluentAssertions;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.JournalEntries.Commands;
using InvestmentApp.Application.JournalEntries.Commands.CreateJournalEntry;
using InvestmentApp.Application.JournalEntries.Commands.UpdateJournalEntry;
using InvestmentApp.Domain.Entities;
using Moq;

namespace InvestmentApp.Application.Tests.JournalEntries.Commands;

/// <summary>
/// Một danh sách cảm xúc cho cả ứng dụng: 7 giá trị tiếng Việt chuẩn, đúng bộ mà
/// <c>BehavioralAnalysisService</c> so khớp (FOMO/Hào hứng/Tham lam → vào lệnh vì hưng phấn,
/// Sợ hãi/Lo lắng → bán vội). Nhật ký cũ (TradeJournal) lưu tiếng Anh nên nếu không chuẩn hoá ở lúc ghi,
/// "Fearful" không bao giờ khớp "Sợ hãi" và mẫu hành vi bị hụt âm thầm.
/// </summary>
public class JournalEmotionTests
{
    private static readonly string[] Canonical =
        { "Tự tin", "Bình tĩnh", "Hào hứng", "Lo lắng", "Sợ hãi", "Tham lam", "FOMO" };

    [Fact]
    public void Canonical_IsExactlySevenVietnameseValues()
    {
        JournalEmotion.Canonical.Should().Equal(Canonical);
    }

    [Theory]
    [InlineData("Confident", "Tự tin")]
    [InlineData("Calm", "Bình tĩnh")]
    [InlineData("Excited", "Hào hứng")]
    [InlineData("Hưng phấn", "Hào hứng")]
    [InlineData("Anxious", "Lo lắng")]
    [InlineData("Fearful", "Sợ hãi")]
    [InlineData("Greedy", "Tham lam")]
    [InlineData("FOMO", "FOMO")]
    [InlineData("fomo", "FOMO")]
    [InlineData("  fearful  ", "Sợ hãi")]
    [InlineData("TỰ TIN", "Tự tin")]
    public void TryNormalize_MapsAliasesAndCaseToCanonical(string input, string expected)
    {
        JournalEmotion.TryNormalize(input, out var normalized).Should().BeTrue();
        normalized.Should().Be(expected);
    }

    [Theory]
    [InlineData("Sợ hãi")]
    [InlineData("Tự tin")]
    public void TryNormalize_CanonicalValuesPassThrough(string input)
    {
        JournalEmotion.TryNormalize(input, out var normalized).Should().BeTrue();
        normalized.Should().Be(input);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void TryNormalize_EmptyMeansNoEmotion(string? input)
    {
        JournalEmotion.TryNormalize(input, out var normalized).Should().BeTrue();
        normalized.Should().BeNull();
    }

    [Theory]
    [InlineData("Vui vẻ")]
    [InlineData("Happy")]
    [InlineData("5")]
    public void TryNormalize_UnknownValueIsRejected(string input)
    {
        JournalEmotion.TryNormalize(input, out _).Should().BeFalse();
    }

    [Fact]
    public void Create_UnknownEmotion_FailsValidationNamingTheAllowedValues()
    {
        var cmd = new CreateJournalEntryCommand
        {
            UserId = "u", Symbol = "FPT", EntryType = "Observation", Title = "t", Content = "c",
            EmotionalState = "Vui vẻ"
        };

        var result = new CreateJournalEntryCommandValidator().Validate(cmd);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateJournalEntryCommand.EmotionalState)
                                            && e.ErrorMessage.Contains("Tự tin") && e.ErrorMessage.Contains("FOMO"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Fearful")]
    [InlineData("Sợ hãi")]
    public void Create_KnownOrEmptyEmotion_PassesValidation(string? emotion)
    {
        var cmd = new CreateJournalEntryCommand
        {
            UserId = "u", Symbol = "FPT", EntryType = "Observation", Title = "t", Content = "c",
            EmotionalState = emotion
        };

        new CreateJournalEntryCommandValidator().Validate(cmd).IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task Create_Handler_StoresCanonicalEmotion()
    {
        var repo = new Mock<IJournalEntryRepository>();
        var handler = new CreateJournalEntryCommandHandler(
            repo.Object, Mock.Of<IPortfolioRepository>(), Mock.Of<ITradeRepository>(),
            Mock.Of<ITradePlanRepository>(), Mock.Of<IMarketDataProvider>(), Mock.Of<IAuditService>());

        await handler.Handle(new CreateJournalEntryCommand
        {
            UserId = "u", Symbol = "FPT", EntryType = "Observation", Title = "t", Content = "c",
            EmotionalState = "Fearful", PriceAtTime = 1m
        }, CancellationToken.None);

        repo.Verify(r => r.AddAsync(It.Is<JournalEntry>(e => e.EmotionalState == "Sợ hãi"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Create_Handler_BlankEmotionIsStoredAsNull()
    {
        var repo = new Mock<IJournalEntryRepository>();
        var handler = new CreateJournalEntryCommandHandler(
            repo.Object, Mock.Of<IPortfolioRepository>(), Mock.Of<ITradeRepository>(),
            Mock.Of<ITradePlanRepository>(), Mock.Of<IMarketDataProvider>(), Mock.Of<IAuditService>());

        await handler.Handle(new CreateJournalEntryCommand
        {
            UserId = "u", Symbol = "FPT", EntryType = "Observation", Title = "t", Content = "c",
            EmotionalState = "  ", PriceAtTime = 1m
        }, CancellationToken.None);

        repo.Verify(r => r.AddAsync(It.Is<JournalEntry>(e => e.EmotionalState == null), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Update_Handler_StoresCanonicalEmotion()
    {
        var entry = new JournalEntry("u", "FPT", JournalEntryType.Observation, "t", "c", emotionalState: "Bình tĩnh");
        var repo = new Mock<IJournalEntryRepository>();
        repo.Setup(r => r.GetByIdAsync(entry.Id, It.IsAny<CancellationToken>())).ReturnsAsync(entry);
        var handler = new UpdateJournalEntryCommandHandler(repo.Object);

        await handler.Handle(new UpdateJournalEntryCommand { Id = entry.Id, UserId = "u", EmotionalState = "Greedy" }, CancellationToken.None);

        entry.EmotionalState.Should().Be("Tham lam");
    }

    [Fact]
    public async Task Update_UnchangedLegacyEmotion_PassesThroughUntouched()
    {
        // Dòng cũ lưu cảm xúc tự do ("Neutral"); client gửi lại đúng giá trị đó khi sửa tiêu đề → không được 400.
        var entry = new JournalEntry("u", "FPT", JournalEntryType.Observation, "t", "c", emotionalState: "Neutral");
        var repo = new Mock<IJournalEntryRepository>();
        repo.Setup(r => r.GetByIdAsync(entry.Id, It.IsAny<CancellationToken>())).ReturnsAsync(entry);
        var handler = new UpdateJournalEntryCommandHandler(repo.Object);

        var ok = await handler.Handle(new UpdateJournalEntryCommand { Id = entry.Id, UserId = "u", Title = "mới", EmotionalState = "Neutral" }, CancellationToken.None);

        ok.Should().BeTrue();
        entry.EmotionalState.Should().Be("Neutral");
        entry.Title.Should().Be("mới");
    }

    [Fact]
    public async Task Update_ChangedToInvalidEmotion_ThrowsValidation_AndStoresNothing()
    {
        var entry = new JournalEntry("u", "FPT", JournalEntryType.Observation, "t", "c", emotionalState: "Neutral");
        var repo = new Mock<IJournalEntryRepository>();
        repo.Setup(r => r.GetByIdAsync(entry.Id, It.IsAny<CancellationToken>())).ReturnsAsync(entry);
        var handler = new UpdateJournalEntryCommandHandler(repo.Object);

        var act = () => handler.Handle(new UpdateJournalEntryCommand { Id = entry.Id, UserId = "u", EmotionalState = "Happy" }, CancellationToken.None);

        await act.Should().ThrowAsync<FluentValidation.ValidationException>();
        entry.EmotionalState.Should().Be("Neutral");
        repo.Verify(r => r.UpdateAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
