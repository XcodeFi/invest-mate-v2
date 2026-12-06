using FluentAssertions;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.JournalEntries.Queries.GetAllJournalEntries;
using InvestmentApp.Domain.Entities;
using Moq;

namespace InvestmentApp.Application.Tests.JournalEntries.Queries;

/// <summary>
/// Trang Nhật ký là danh sách XUYÊN MÃ trên JournalEntry (nguồn nhật ký duy nhất). Query cũ bắt buộc
/// có symbol nên không dựng được danh sách này.
/// </summary>
public class GetAllJournalEntriesQueryHandlerTests
{
    private static JournalEntry Entry(string user, string symbol, DateTime at, JournalEntryType type = JournalEntryType.Observation)
        => new(user, symbol, type, $"Nhật ký {symbol}", "nội dung", timestamp: at);

    private static (GetAllJournalEntriesQueryHandler handler, Mock<IJournalEntryRepository> repo) Build(params JournalEntry[] entries)
    {
        var repo = new Mock<IJournalEntryRepository>();
        repo.Setup(r => r.GetByUserIdAsync("u-1", It.IsAny<CancellationToken>())).ReturnsAsync(entries);
        return (new GetAllJournalEntriesQueryHandler(repo.Object), repo);
    }

    [Fact]
    public async Task ReturnsEntriesOfEverySymbol_NewestFirst()
    {
        var (h, _) = Build(
            Entry("u-1", "FPT", new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc)),
            Entry("u-1", "HAH", new DateTime(2026, 12, 5, 0, 0, 0, DateTimeKind.Utc)),
            Entry("u-1", "VNM", new DateTime(2026, 12, 3, 0, 0, 0, DateTimeKind.Utc)));

        var result = await h.Handle(new GetAllJournalEntriesQuery { UserId = "u-1" }, CancellationToken.None);

        result.Select(r => r.Symbol).Should().Equal("HAH", "VNM", "FPT");
    }

    [Fact]
    public async Task DropsEntriesOfAnotherUser_EvenIfRepoReturnsThem()
    {
        var (h, _) = Build(Entry("u-1", "FPT", DateTime.UtcNow), Entry("other", "VNM", DateTime.UtcNow));

        var result = await h.Handle(new GetAllJournalEntriesQuery { UserId = "u-1" }, CancellationToken.None);

        result.Should().ContainSingle().Which.Symbol.Should().Be("FPT");
    }

    [Fact]
    public async Task FromTo_FilterByTimestamp_Inclusive()
    {
        var (h, _) = Build(
            Entry("u-1", "A", new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc)),
            Entry("u-1", "B", new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc)),
            Entry("u-1", "C", new DateTime(2026, 12, 2, 0, 0, 0, DateTimeKind.Utc)),
            Entry("u-1", "D", new DateTime(2026, 12, 3, 0, 0, 0, DateTimeKind.Utc)));

        var result = await h.Handle(new GetAllJournalEntriesQuery
        {
            UserId = "u-1",
            From = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc),
            To = new DateTime(2026, 12, 2, 0, 0, 0, DateTimeKind.Utc)
        }, CancellationToken.None);

        result.Select(r => r.Symbol).Should().BeEquivalentTo(new[] { "B", "C" });
    }

    [Fact]
    public async Task MapsTheDtoFields()
    {
        var e = new JournalEntry("u-1", "FPT", JournalEntryType.PostTrade, "Tiêu đề", "Nội dung",
            emotionalState: "Sợ hãi", confidenceLevel: 7, tags: new List<string> { "a" });
        var (h, _) = Build(e);

        var dto = (await h.Handle(new GetAllJournalEntriesQuery { UserId = "u-1" }, CancellationToken.None)).Single();

        dto.Id.Should().Be(e.Id);
        dto.EntryType.Should().Be("PostTrade");
        dto.EmotionalState.Should().Be("Sợ hãi");
        dto.ConfidenceLevel.Should().Be(7);
        dto.Tags.Should().Equal("a");
    }
}
