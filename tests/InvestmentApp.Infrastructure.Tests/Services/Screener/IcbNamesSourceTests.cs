using System.Text.Json;
using FluentAssertions;
using InvestmentApp.Application.MarketData.Screener;
using Xunit;

namespace InvestmentApp.Infrastructure.Tests.Services.Screener;

/// <summary>
/// Bảng tên ngành phải KHỚP nguồn thật: mọi cặp (icb_code, icb_name) trong phản hồi finance-indicators của 24hmoney (tệp mẫu lấy từ API thật)
/// đều phải ra đúng tên trong <see cref="IcbNames"/>, và mọi mã của bảng xuất hiện trong tệp mẫu phải khớp tên. Mã không có trong tệp mẫu
/// thì được xác minh bằng cách khác (xem docs/project-context.md), không được thêm theo suy đoán.
/// </summary>
public class IcbNamesSourceTests
{
    private static List<(string Code, string Name)> SourcePairs()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Hmoney", "finance_indicators.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var pairs = new List<(string, string)>();
        void Walk(JsonElement e)
        {
            if (e.ValueKind == JsonValueKind.Object)
            {
                if (e.TryGetProperty("icb_code", out var c) && e.TryGetProperty("icb_name", out var n)) pairs.Add((c.GetString()!, n.GetString()!));
                foreach (var p in e.EnumerateObject()) Walk(p.Value);
            }
            else if (e.ValueKind == JsonValueKind.Array)
                foreach (var i in e.EnumerateArray()) Walk(i);
        }
        Walk(doc.RootElement);
        return pairs.Distinct().ToList();
    }

    [Fact]
    public void the_source_fixture_has_the_pairs_we_rely_on()
    {
        SourcePairs().Should().NotBeEmpty();
    }

    [Fact]
    public void every_source_pair_resolves_to_exactly_the_source_name()
    {
        foreach (var (code, name) in SourcePairs())
        {
            var entry = IcbNames.Verification.Single(v => IcbNames.SameCode(v.Code, code));
            entry.Name.Should().Be(name, $"mã {code} phải khớp nguồn");
        }
    }

    [Fact]
    public void every_map_entry_that_the_source_covers_matches_the_source()
    {
        var source = SourcePairs();
        foreach (var v in IcbNames.Verification)
            foreach (var pair in source.Where(p => IcbNames.SameCode(p.Code, v.Code)))
                v.Name.Should().Be(pair.Name);
    }
}
