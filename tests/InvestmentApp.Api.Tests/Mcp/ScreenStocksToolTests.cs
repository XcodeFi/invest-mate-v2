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
            minRs3m: 60, skipQualityLayer: true, includeExcluded: true, excludedSkip: 5, excludedTake: 20, lookupSymbol: "fpt", preset: "downturn-value");

        var q = sent()!;
        (q.Floors, q.IncludeUpcom, q.MinAdtv, q.MinPrice, q.MinCap, q.MinRoe, q.MaxPe, q.MinRs3m, q.SkipQualityLayer,
            q.IncludeExcluded, q.ExcludedSkip, q.ExcludedTake, q.LookupSymbol, q.Preset)
            .Should().Be(("HOSE", true, 10m, 7000m, 2000m, 15m, 25m, 60, true, true, 5, 20, "fpt", "downturn-value"));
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
