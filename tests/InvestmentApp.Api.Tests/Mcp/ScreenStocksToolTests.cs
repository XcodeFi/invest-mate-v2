using System.Text.Json;
using FluentAssertions;
using InvestmentApp.Api.Mcp;
using InvestmentApp.Application.MarketData.Queries.ScreenStocks;
using InvestmentApp.Application.MarketData.Screener;
using MediatR;
using ModelContextProtocol;
using Moq;

namespace InvestmentApp.Api.Tests.Mcp;

public class ScreenStocksToolTests
{
    private readonly Mock<IMediator> _mediator = new();
    private readonly Microsoft.AspNetCore.Http.IHttpContextAccessor _http = McpTestContext.WithUser("u-1");

    [Fact]
    public async Task screen_stocks_with_no_arguments_sends_an_all_null_query()
    {
        McpTestContext.Capture<ScreenerResult, ScreenStocksQuery>(_mediator, out var sent, new ScreenerResult());

        await MarketDataTools.ScreenStocks(_mediator.Object, _http, CancellationToken.None);

        var q = sent()!;
        q.Floors.Should().BeNull();
        q.MinAdtv.Should().BeNull();
        q.MaxPe.Should().BeNull("trần P/E mặc định TẮT");
        q.IncludeExcluded.Should().BeNull();
        q.Preset.Should().BeNull("không đặt preset thì tiêu chí mặc định");
    }

    [Theory]
    [InlineData("downturn-value")]
    [InlineData("default")]
    public async Task screen_stocks_forwards_the_preset_unchanged_and_the_handler_validates_it(string preset)
    {
        McpTestContext.Capture<ScreenerResult, ScreenStocksQuery>(_mediator, out var sent, new ScreenerResult());

        await MarketDataTools.ScreenStocks(_mediator.Object, _http, CancellationToken.None, preset: preset);

        sent()!.Preset.Should().Be(preset);
    }

    [Fact]
    public void a_preset_result_serialises_the_preset_name_the_note_the_sector_pe_and_a_null_tradeoff_is_omitted()
    {
        var result = new ScreenerResult
        {
            Preset = "downturn-value", PresetNote = ScreenerResult.DownturnValueNote, TradeoffCount = null,
            Passed = { new ScreenerPassedRow { Symbol = "AAA", Floor = "HOSE", Pe = 8m, SectorMedianPe = 12m, SectorPeN = 40 } }
        };

        var json = JsonSerializer.SerializeToElement(result, McpJsonUtilities.DefaultOptions);

        json.GetProperty("preset").GetString().Should().Be("downturn-value");
        json.GetProperty("presetNote").GetString().Should().Be("Rẻ có thể rẻ hơn nữa. Đây là danh sách theo dõi, không phải tín hiệu mua.");
        json.TryGetProperty("tradeoffCount", out _).Should().BeFalse("chế độ bỏ tầng xu hướng không tính tradeoff: vắng mặt, không phải 0");
        json.GetProperty("passed")[0].GetProperty("sectorMedianPe").GetDecimal().Should().Be(12m);
        json.GetProperty("passed")[0].GetProperty("sectorPeN").GetInt32().Should().Be(40);
    }

    [Fact]
    public void the_default_result_has_no_preset_keys_and_still_has_a_numeric_tradeoff()
    {
        var json = JsonSerializer.SerializeToElement(new ScreenerResult { TradeoffCount = 3 }, McpJsonUtilities.DefaultOptions);

        json.TryGetProperty("preset", out _).Should().BeFalse();
        json.TryGetProperty("presetNote", out _).Should().BeFalse();
        json.GetProperty("tradeoffCount").GetInt32().Should().Be(3);
    }

    [Fact]
    public async Task screen_stocks_sets_the_user_from_the_api_key_so_rows_can_carry_the_inWatchlist_flag()
    {
        McpTestContext.Capture<ScreenerResult, ScreenStocksQuery>(_mediator, out var sent, new ScreenerResult());

        await MarketDataTools.ScreenStocks(_mediator.Object, _http, CancellationToken.None);

        sent()!.UserId.Should().Be("u-1");
    }

    [Fact]
    public async Task screen_stocks_forwards_every_argument()
    {
        McpTestContext.Capture<ScreenerResult, ScreenStocksQuery>(_mediator, out var sent, new ScreenerResult());

        await MarketDataTools.ScreenStocks(_mediator.Object, _http, CancellationToken.None,
            floors: "HOSE", includeUpcom: true, minAdtv: 10m, minPrice: 7000m, minCap: 2000m, minRoe: 15m, maxPe: 25m,
            minRs3m: 60, skipQualityLayer: true, includeExcluded: true, excludedSkip: 5, excludedTake: 20, lookupSymbol: "fpt", characterTags: "defensive", preset: "downturn-value");

        var q = sent()!;
        (q.Floors, q.IncludeUpcom, q.MinAdtv, q.MinPrice, q.MinCap, q.MinRoe, q.MaxPe, q.MinRs3m, q.SkipQualityLayer,
            q.IncludeExcluded, q.ExcludedSkip, q.ExcludedTake, q.LookupSymbol, q.CharacterTags, q.Preset)
            .Should().Be(("HOSE", true, 10m, 7000m, 2000m, 15m, 25m, 60, true, true, 5, 20, "fpt", "defensive", "downturn-value"));
    }

    [Fact]
    public void the_row_carries_the_character_under_camelCase_keys_with_rule_numbers_notes_and_basis()
    {
        var profile = new InvestmentApp.Application.MarketData.Character.CharacterProfile(
            new[] { new InvestmentApp.Application.MarketData.Character.CharacterTag("cyclical", "Chu kỳ", "quy tắc", new[] { "số 1" }) }, new[] { "ghi chú" });
        var result = new ScreenerResult { Passed = { new ScreenerPassedRow { Symbol = "HPG", Character = profile } } };

        var json = JsonSerializer.SerializeToElement(result, McpJsonUtilities.DefaultOptions).GetProperty("passed")[0].GetProperty("character");

        json.GetProperty("tags")[0].GetProperty("key").GetString().Should().Be("cyclical");
        json.GetProperty("tags")[0].GetProperty("label").GetString().Should().Be("Chu kỳ");
        json.GetProperty("tags")[0].GetProperty("rule").GetString().Should().Be("quy tắc");
        json.GetProperty("tags")[0].GetProperty("numbers")[0].GetString().Should().Be("số 1");
        json.GetProperty("notes")[0].GetString().Should().Be("ghi chú");
        json.GetProperty("basis").GetString().Should().Be("Phân loại theo quy tắc từ số liệu đã công bố, không phải khuyến nghị.");
        json.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo("tags", "notes", "basis");
        json.GetProperty("tags")[0].EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo("key", "label", "rule", "numbers");
    }

    [Fact]
    public void the_description_pins_the_character_rules_sector_level_and_the_filter_param()
    {
        var d = ((System.ComponentModel.DescriptionAttribute)typeof(MarketDataTools).GetMethod(nameof(MarketDataTools.ScreenStocks))!
            .GetCustomAttributes(typeof(System.ComponentModel.DescriptionAttribute), false).Single()).Description;

        d.Should().Contain("character").And.Contain("QUY TẮC").And.Contain("NHÓM NGÀNH CẤP 1").And.Contain("Morningstar")
            .And.Contain("KHÔNG phải khuyến nghị").And.Contain("characterTags")
            .And.Contain("beta cao từ 1,8 và beta thấp trên 0 dưới 0,5 (không dùng khi thanh khoản dưới 1 tỷ hoặc beta không dương)");
        var p = typeof(MarketDataTools).GetMethod(nameof(MarketDataTools.ScreenStocks))!.GetParameters().Single(x => x.Name == "characterTags");
        ((System.ComponentModel.DescriptionAttribute)p.GetCustomAttributes(typeof(System.ComponentModel.DescriptionAttribute), false).Single()).Description
            .Should().Contain("MỌI nhãn").And.Contain("value-vs-industry")
            .And.NotContain("tăng trưởng", "C1a không phát nhãn tăng trưởng").And.NotContain("cổ tức", "C1a không phát nhãn cổ tức").And.NotContain("không dùng để lọc");
    }

    [Fact]
    public void the_filter_param_text_is_exactly_the_tags_this_slice_emits()
    {
        var p = typeof(MarketDataTools).GetMethod(nameof(MarketDataTools.ScreenStocks))!.GetParameters().Single(x => x.Name == "characterTags");
        var text = ((System.ComponentModel.DescriptionAttribute)p.GetCustomAttributes(typeof(System.ComponentModel.DescriptionAttribute), false).Single()).Description;

        text.Should().Be("Lọc theo tính chất, nhãn cách nhau bởi dấu phẩy, mã phải có MỌI nhãn đã chọn (tuỳ chọn): cyclical, defensive, bank, beta-high, beta-low, size-small, size-mid, size-large, value-vs-industry. Chỉ nhãn tính từ chính kho sàng lọc.");
        foreach (var tag in InvestmentApp.Application.MarketData.Screener.ScreenerCriteria.AllowedCharacterTags) text.Should().Contain(tag);
        var main = ((System.ComponentModel.DescriptionAttribute)typeof(MarketDataTools).GetMethod(nameof(MarketDataTools.ScreenStocks))!
            .GetCustomAttributes(typeof(System.ComponentModel.DescriptionAttribute), false).Single()).Description;
        main.Should().NotContain("tăng trưởng").And.NotContain("cổ tức");
    }

    [Fact]
    public void serialization_carries_machine_readable_freshness_and_no_score_field()
    {
        var result = new ScreenerResult
        {
            Status = "stale", Stale = true, AsOf = new DateTimeOffset(2026, 11, 28, 3, 0, 0, TimeSpan.Zero),
            ExcludedCounts = { ["ROE thấp"] = 3 },
            Passed = { new ScreenerPassedRow { Symbol = "FPT", Floor = "HOSE", Flags = { "beta cao (2.1)" } } },
            UnverifiedHose = { new ScreenerPassedRow { Symbol = "VNM", Floor = "HOSE" } }
        };

        var json = JsonSerializer.SerializeToElement(result, McpJsonUtilities.DefaultOptions);

        json.GetProperty("status").GetString().Should().Be("stale");
        json.GetProperty("stale").GetBoolean().Should().BeTrue();
        json.GetProperty("asOf").GetString().Should().StartWith("2026-11-28");
        json.GetProperty("passed")[0].GetProperty("symbol").GetString().Should().Be("FPT");
        json.GetProperty("passed")[0].GetProperty("flags")[0].GetString().Should().Be("beta cao (2.1)");
        json.GetProperty("unverifiedHose")[0].GetProperty("symbol").GetString().Should().Be("VNM");
        json.GetProperty("excludedCounts").GetProperty("ROE thấp").GetInt32().Should().Be(3);
        json.GetProperty("disclaimer").GetString().Should().Contain("không phải khuyến nghị mua").And.Contain("không phải đánh giá rủi ro");
        json.GetRawText().ToLowerInvariant().Should().NotContain("score");
        json.TryGetProperty("reason", out var reason).Should().BeFalse("không có lý do thì vắng mặt");
        _ = reason;
    }

    [Fact]
    public void serialization_of_an_unavailable_result_carries_the_reason()
    {
        var json = JsonSerializer.SerializeToElement(
            new ScreenerResult { Status = "unavailable", Reason = "Dữ liệu sàng lọc quá cũ" }, McpJsonUtilities.DefaultOptions);

        json.GetProperty("status").GetString().Should().Be("unavailable");
        json.GetProperty("reason").GetString().Should().Be("Dữ liệu sàng lọc quá cũ");
        json.GetProperty("passed").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public void a_passed_row_carries_the_sector_name_next_to_the_code_with_an_exact_key_set()
    {
        var result = new ScreenerResult
        {
            Passed = { new ScreenerPassedRow { Symbol = "VCB", Floor = "HOSE", Sector = "8301", SectorName = "Ngân hàng", AdtvBn = 5m, MarketCapBn = 9m, PriceVnd = 1m, Roe = 1m, Pe = 1m, Rs3m = 50 } },
            SectorCounts = { ["8301"] = new ScreenerSectorCount { Name = "Ngân hàng", Passed = 1, Excluded = 0 } }
        };

        var json = JsonSerializer.SerializeToElement(result, McpJsonUtilities.DefaultOptions);

        var row = json.GetProperty("passed")[0];
        row.GetProperty("sector").GetString().Should().Be("8301");
        row.GetProperty("sectorName").GetString().Should().Be("Ngân hàng");
        row.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo(new[]
        {
            "symbol", "floor", "sector", "sectorName", "adtvBn", "marketCapBn", "priceVnd", "roe", "pe", "rs3m", "reasons", "flags", "notes", "inWatchlist"
        });
        json.GetProperty("sectorCounts").GetProperty("8301").GetProperty("name").GetString().Should().Be("Ngân hàng");
    }

    [Fact]
    public void an_unnamed_code_has_no_sectorName_key_at_all_rather_than_an_empty_or_guessed_one()
    {
        var result = new ScreenerResult { Passed = { new ScreenerPassedRow { Symbol = "BSR", Floor = "HOSE", Sector = "0001" } } };

        var json = JsonSerializer.SerializeToElement(result, McpJsonUtilities.DefaultOptions);

        json.GetProperty("passed")[0].GetProperty("sector").GetString().Should().Be("0001");
        json.GetProperty("passed")[0].TryGetProperty("sectorName", out _).Should().BeFalse();
    }

    [Fact]
    public void the_screen_stocks_description_explains_sectorName_and_that_it_must_not_be_guessed()
    {
        var desc = ((System.ComponentModel.DescriptionAttribute)typeof(MarketDataTools).GetMethod(nameof(MarketDataTools.ScreenStocks))!
            .GetCustomAttributes(typeof(System.ComponentModel.DescriptionAttribute), false).Single()).Description;

        desc.Should().Contain("sectorName").And.Contain("sector (mã ICB của 24hmoney, mã 4 chữ số, KHÔNG trùng chuẩn ICB 2019)");
        desc.Should().Contain("vắng mặt").And.Contain("đừng tự đoán");
        desc.Should().Contain("sectorCounts (mỗi mã ngành kèm name");
    }
}
