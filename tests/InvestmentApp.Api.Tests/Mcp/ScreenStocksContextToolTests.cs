using System.Text.Json;
using FluentAssertions;
using InvestmentApp.Api.Mcp;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Screener;
using ModelContextProtocol;
using Xunit;

namespace InvestmentApp.Api.Tests.Mcp;

/// <summary>Khoá JSON và mô tả của bối cảnh VN-Index và bảng ngành trên screen_stocks (PR-A của FIFO #26): danh sách trường cố định, không điểm số, vắng mặt khi không có.</summary>
public class ScreenStocksContextToolTests
{
    private static JsonElement Serialize(ScreenerResult r) => JsonSerializer.SerializeToElement(r, McpJsonUtilities.DefaultOptions);

    private static string[] Keys(JsonElement e) => e.EnumerateObject().Select(p => p.Name).ToArray();

    [Fact]
    public void an_available_market_context_has_an_exact_key_set()
    {
        var bars = Enumerable.Range(0, 60).Select(i => new StockPriceData
        {
            Symbol = "VNINDEX", Date = new DateTime(2026, 11, 27).AddDays(i - 59), Close = (1000m + i) * 1000m, IsAdjusted = true
        }).ToList();

        var json = Serialize(new ScreenerResult { MarketContext = MarketContextEvaluator.Evaluate(bars, new DateTime(2026, 11, 29, 12, 0, 0, DateTimeKind.Utc)) });

        Keys(json.GetProperty("marketContext")).Should().BeEquivalentTo(new[]
        {
            "available", "state", "stateLabel", "rule", "banner", "asOf", "close", "sma20", "sma50", "sma20Prev5",
            "vsSma50Pct", "return20Pct", "drawdownFrom50HighPct", "sessions"
        });
        json.GetProperty("marketContext").GetProperty("state").GetString().Should().Be("thuan");
        json.GetProperty("marketContext").GetProperty("close").GetDecimal().Should().Be(1059m);
    }

    [Fact]
    public void an_unavailable_market_context_carries_the_reason_and_code_and_no_numbers_or_state()
    {
        var json = Serialize(new ScreenerResult { MarketContext = MarketContext.Unavailable("scale-out-of-range") });

        Keys(json.GetProperty("marketContext")).Should().BeEquivalentTo(new[] { "available", "unavailableReason", "unavailableCode" });
        json.GetProperty("marketContext").GetProperty("available").GetBoolean().Should().BeFalse();
        json.GetProperty("marketContext").GetProperty("unavailableReason").GetString().Should().Be("Chưa có dữ liệu VN-Index");
    }

    [Fact]
    public void without_a_context_the_keys_are_absent_not_null()
    {
        var json = Serialize(new ScreenerResult());

        json.TryGetProperty("marketContext", out _).Should().BeFalse();
        json.TryGetProperty("sectors", out _).Should().BeFalse();
    }

    [Fact]
    public void the_sector_table_has_an_exact_key_set_and_an_inconclusive_sector_has_no_median_key()
    {
        var summary = new SectorStrengthSummary
        {
            PopulationN = 100, PopulationMedianRs3m = 50m,
            Sectors =
            {
                new SectorStrengthRow { Code = "8301", Name = "Ngân hàng", N = 20, MissingTrend = 1, MedianRs3m = 55m, Conclusive = true },
                new SectorStrengthRow { Code = "0001", N = 3, Conclusive = false }
            }
        };

        var json = Serialize(new ScreenerResult { Sectors = summary });

        var sectors = json.GetProperty("sectors");
        Keys(sectors).Should().BeEquivalentTo(new[] { "populationN", "populationMissingTrend", "populationMedianRs3m", "sectors", "minSectorN", "note" });
        var rows = sectors.GetProperty("sectors");
        Keys(rows[0]).Should().BeEquivalentTo(new[] { "code", "name", "n", "missingTrend", "medianRs3m", "conclusive" });
        Keys(rows[1]).Should().BeEquivalentTo(new[] { "code", "n", "missingTrend", "conclusive" }, "ngành ít mã: không có trung vị và không có tên đoán");
        sectors.GetProperty("minSectorN").GetInt32().Should().Be(15);
    }

    [Fact]
    public void a_passed_row_gains_the_sector_median_and_sample_size_only_when_known()
    {
        var json = Serialize(new ScreenerResult
        {
            Passed = { new ScreenerPassedRow { Symbol = "VCB", Floor = "HOSE", SectorMedianRs3m = 55m, SectorN = 20 }, new ScreenerPassedRow { Symbol = "FPT", Floor = "HOSE" } }
        });

        json.GetProperty("passed")[0].GetProperty("sectorMedianRs3m").GetDecimal().Should().Be(55m);
        json.GetProperty("passed")[0].GetProperty("sectorN").GetInt32().Should().Be(20);
        json.GetProperty("passed")[1].TryGetProperty("sectorMedianRs3m", out _).Should().BeFalse();
        json.GetProperty("passed")[1].TryGetProperty("sectorN", out _).Should().BeFalse();
    }

    [Fact]
    public void no_context_json_contains_a_score_or_forecast_word()
    {
        var raw = Serialize(new ScreenerResult
        {
            MarketContext = MarketContext.Unavailable("no-data"),
            Sectors = new SectorStrengthSummary { Sectors = { new SectorStrengthRow { Code = "8301", N = 20, MedianRs3m = 55m, Conclusive = true } } }
        }).GetRawText().ToLowerInvariant();

        raw.Should().NotContain("score").And.NotContain("forecast").And.NotContain("predict").And.NotContain("probab");
    }

    [Fact]
    public void the_description_pins_the_rule_the_closed_default_and_the_no_exclusion_promise()
    {
        var desc = ((System.ComponentModel.DescriptionAttribute)typeof(MarketDataTools).GetMethod(nameof(MarketDataTools.ScreenStocks))!
            .GetCustomAttributes(typeof(System.ComponentModel.DescriptionAttribute), false).Single()).Description;

        desc.Should().Contain("marketContext").And.Contain("KHÔNG loại mã").And.Contain("không phải dự báo");
        desc.Should().Contain("thuận = đóng cửa trên MA50 hơn 1% và MA20 dốc lên").And.Contain("nghịch = dưới MA50 hơn 1% và MA20 dốc xuống");
        desc.Should().Contain("available = false").And.Contain("đừng suy ra thị trường thuận");
        desc.Should().Contain("ít mã, không kết luận").And.Contain("KHÔNG xếp hạng ngành");
        desc.Should().Contain("Ngược ngành").And.Contain("Mạnh khi thị trường nghịch");
        desc.Should().Contain("tập mã cố định").And.Contain("không đổi theo tiêu chí bạn đặt");
        desc.Should().Contain("RS3T của mã từ 70").And.Contain("thấp hơn trung vị toàn thị trường từ 10 điểm").And.Contain("ngành đủ 15 mã");
        desc.Should().Contain("RS3T từ 70 khi state = nghich");
        desc.Should().Contain("cờ chỉ gắn nhãn kèm số, không loại mã");
        // chế độ preset (FIFO #26 PR-B)
        desc.Should().Contain("preset").And.Contain("downturn-value").And.Contain("default");
        desc.Should().Contain("bỏ tầng xu hướng").And.Contain("giữ tầng thanh khoản").And.Contain("tầng chất lượng");
        desc.Should().Contain("P/E thấp hơn trung vị ngành").And.Contain("từ 15 mã").And.Contain("P/E dương");
        desc.Should().Contain("chưa đủ mã để so P/E").And.Contain("không coi là rẻ");
        desc.Should().Contain("KHÔNG phải tín hiệu mua").And.Contain("tradeoffCount vắng mặt");
    }
}
