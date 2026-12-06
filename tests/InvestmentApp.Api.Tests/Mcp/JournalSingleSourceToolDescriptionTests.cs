using System.ComponentModel;
using System.Reflection;
using FluentAssertions;
using InvestmentApp.Api.Mcp;
using InvestmentApp.Application.JournalEntries.Commands;

namespace InvestmentApp.Api.Tests.Mcp;

/// <summary>
/// Nhật ký chỉ còn một nguồn (JournalEntry). Agent đọc [Description] để biết giá trị hợp lệ và biết
/// tool cũ đã bị bỏ: nếu mô tả lệch với <see cref="JournalEmotion"/>, agent gửi giá trị mà server từ chối (400).
/// </summary>
public class JournalSingleSourceToolDescriptionTests
{
    private static string ParamDescription(string method, string param)
    {
        var m = typeof(JournalEntryTools).GetMethod(method)!;
        return m.GetParameters().Single(p => p.Name == param).GetCustomAttribute<DescriptionAttribute>()!.Description;
    }

    [Theory]
    [InlineData(nameof(JournalEntryTools.CreateJournalEntry))]
    [InlineData(nameof(JournalEntryTools.UpdateJournalEntry))]
    public void EmotionalState_Param_Lists_Every_Canonical_Value(string method)
    {
        var d = ParamDescription(method, "emotionalState");

        foreach (var v in JournalEmotion.Canonical)
            d.Should().Contain(v, $"{method} phải liệt kê cảm xúc hợp lệ {v}");
    }

    [Fact]
    public void Legacy_CreateJournal_Is_Marked_Deprecated_And_Points_To_The_Replacement()
    {
        var d = typeof(JournalTools).GetMethod(nameof(JournalTools.CreateJournal))!
            .GetCustomAttribute<DescriptionAttribute>()!.Description;

        d.Should().Contain("DEPRECATED").And.Contain("create_journal_entry");
    }

    [Fact]
    public void Legacy_UpdateJournal_Is_Marked_Deprecated()
    {
        var d = typeof(JournalTools).GetMethod(nameof(JournalTools.UpdateJournal))!
            .GetCustomAttribute<DescriptionAttribute>()!.Description;

        d.Should().Contain("DEPRECATED").And.Contain("update_journal_entry");
    }
}
