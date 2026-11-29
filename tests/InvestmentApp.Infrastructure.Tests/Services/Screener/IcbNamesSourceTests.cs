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

    // Tệp mẫu đã cắt gọn từ phản hồi thật của /v2/ios/companies/index (chỉ group_industry, nguyên văn), mỗi mã một cổ phiếu, kèm ngày lấy.
    private sealed record Harvest(string Symbol, string IcbGroup, string FetchedOn, List<(string Code, string Name)> Hierarchy);

    private static List<Harvest> HarvestFixture()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Hmoney", "icb_group_industry.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        return doc.RootElement.EnumerateArray().Select(e => new Harvest(
            e.GetProperty("symbol").GetString()!,
            e.GetProperty("icb_group_in_technical_filter").GetString()!,
            e.GetProperty("fetched_on").GetString()!,
            e.GetProperty("group_industry").EnumerateArray().Select(g => (g.GetProperty("icb_code").GetString()!, g.GetProperty("icb_name").GetString()!)).ToList())).ToList();
    }

    [Fact]
    public void the_harvest_fixture_holds_the_eleven_codes_each_with_a_symbol_and_a_date()
    {
        var h = HarvestFixture();
        h.Select(x => x.IcbGroup).Should().BeEquivalentTo(new[] { "0001", "1000", "2000", "3000", "4000", "5000", "6000", "7000", "8000", "8301", "9000" });
        h.Should().OnlyContain(x => x.Symbol.Length >= 3 && x.FetchedOn == "2026-11-29" && x.Hierarchy.Count > 0);
    }

    [Fact]
    public void every_harvest_code_resolves_to_the_name_the_source_gave_for_that_exact_symbol()
    {
        foreach (var h in HarvestFixture())
        {
            var fromSource = h.Hierarchy.Where(p => IcbNames.SameCode(p.Code, h.IcbGroup)).Select(p => p.Name).Distinct().ToList();
            fromSource.Should().ContainSingle($"{h.Symbol}: nguồn phải có đúng một tên cho mã {h.IcbGroup}");
            IcbNames.NameOf(h.IcbGroup).Should().Be(fromSource[0], $"{h.Symbol} / {h.IcbGroup}");
        }
    }

    [Fact]
    public void every_map_entry_is_backed_by_the_harvest_or_the_finance_indicators_fixture_and_cites_its_symbol()
    {
        var harvest = HarvestFixture();
        var sample = SourcePairs();
        foreach (var v in IcbNames.Verification)
        {
            var viaHarvest = harvest.Where(h => IcbNames.SameCode(h.IcbGroup, v.Code)).ToList();
            var backed = viaHarvest.Any(h => h.Hierarchy.Any(p => IcbNames.SameCode(p.Code, v.Code) && p.Name == v.Name))
                         || sample.Any(p => IcbNames.SameCode(p.Code, v.Code) && p.Name == v.Name);
            backed.Should().BeTrue($"mã {v.Code} ({v.Name}) phải có trong một tệp mẫu thật, không chỉ trong bảng");
            foreach (var h in viaHarvest) v.VerifiedWith.Should().Contain(h.Symbol, $"mã {v.Code} phải ghi cổ phiếu đối chiếu");
        }
    }
}
