using System.Text.Json;
using FluentAssertions;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Queries.GetCompanyFundamentals;
using Microsoft.Extensions.Caching.Memory;
using Moq;
using Xunit;

namespace InvestmentApp.Application.Tests.MarketData;

/// <summary>
/// Query hồ sơ doanh nghiệp là nơi DUY NHẤT nuôi sổ sức khoẻ provider (ADR-0027): nó thấy cả lỗi provider báo lẫn vỏ rỗng (HasAnyValue). Ghi nhận không đổi gì người dùng thấy
/// và không bao giờ làm hỏng request.
/// </summary>
public class GetCompanyFundamentalsHealthTests
{
    private readonly Mock<IComprehensiveStockDataProvider> _provider = new();
    private readonly Mock<IProviderHealthTracker> _health = new();
    private readonly MemoryCache _cache = new(new MemoryCacheOptions());

    private GetCompanyFundamentalsQueryHandler Sut() => new(_provider.Object, _cache, Mock.Of<IMarketDataProvider>(), _health.Object);

    private static ComprehensiveStockData Healthy(string symbol = "HPG") => new()
    {
        Symbol = symbol,
        Company = new CompanyOverview { CompanyName = "Hòa Phát" },
        Indicators = new FinanceIndicators { PE = 12m, PB = 1.4m },
        IncomeStatements = { new IncomeStatementItem { Period = "Q1/2026", Revenue = 100m } },
        Peers = { new PeerStock { Symbol = "HSG", PE = 10m } },
        DividendEvents = { new DividendEvent { EventType = "cash", Description = "Cổ tức 10%" } },
        BusinessPlan = new CompanyPlan { Year = 2026, Targets = { new CompanyPlanTarget { Label = "Doanh thu", Planned = 1m } } },
        AnalystReports = { new AnalystReport { Title = "Khuyến nghị" } },
        ForeignTrading = new ForeignTradingSummary { TodayBuyValue = 1m }
    };

    private Task<CompanyFundamentalsDto> Run(ComprehensiveStockData data, string symbol = "HPG")
    {
        _provider.Setup(p => p.GetComprehensiveFetchAsync(symbol, It.IsAny<CancellationToken>())).ReturnsAsync(ComprehensiveFetch.Of(data));
        return Sut().Handle(new GetCompanyFundamentalsQuery { Symbol = symbol }, default);
    }

    private void NothingRecorded() => _health.Verify(h => h.Record(It.IsAny<string>(), It.IsAny<SectionFailure>(), It.IsAny<string>(), It.IsAny<string?>()), Times.Never);

    [Fact]
    public async Task healthy_data_records_nothing()
    {
        await Run(Healthy());

        NothingRecorded();
    }

    [Fact]
    public async Task a_drift_the_provider_reported_is_recorded_under_the_dto_section_name_with_the_symbol_and_detail()
    {
        var data = Healthy();
        data.BusinessPlan = null;
        data.SectionFailures["businessPlan"] = new SectionFailureInfo(SectionFailure.ContractDrift, "$.data là mảng");

        var dto = await Run(data);

        _health.Verify(h => h.Record("businessPlan", SectionFailure.ContractDrift, "HPG", "$.data là mảng"), Times.Once);
        dto.UnavailableSections.Should().Contain("businessPlan", "người dùng vẫn chỉ thấy unavailableSections như cũ");
    }

    [Theory]
    [InlineData("companyDetail", "company")]
    [InlineData("stockIdentity", "company")]
    [InlineData("indicators", "indicators")]
    [InlineData("incomeStatements", "incomeStatements")]
    [InlineData("peers", "peers")]
    [InlineData("dividendEvents", "dividendEvents")]
    [InlineData("analystReports", "analystReports")]
    [InlineData("foreignTrading", "foreignTrading")]
    public async Task provider_block_names_map_onto_the_vocabulary_of_unavailable_sections(string providerKey, string section)
    {
        var data = Healthy();
        data.SectionFailures[providerKey] = new SectionFailureInfo(SectionFailure.ContractDrift, "x");

        await Run(data);

        _health.Verify(h => h.Record(section, SectionFailure.ContractDrift, "HPG", "x"), Times.Once);
    }

    [Fact]
    public async Task upstream_is_recorded_as_upstream_but_no_data_is_not_recorded_at_all()
    {
        var data = Healthy();
        data.SectionFailures["peers"] = new SectionFailureInfo(SectionFailure.Upstream, "timeout");
        data.SectionFailures["analystReports"] = new SectionFailureInfo(SectionFailure.NoData, null);

        await Run(data);

        _health.Verify(h => h.Record("peers", SectionFailure.Upstream, "HPG", "timeout"), Times.Once);
        _health.Verify(h => h.Record("analystReports", It.IsAny<SectionFailure>(), It.IsAny<string>(), It.IsAny<string?>()), Times.Never);
    }

    [Fact]
    public async Task two_provider_blocks_of_one_section_record_it_once()
    {
        var data = Healthy();
        data.SectionFailures["companyDetail"] = new SectionFailureInfo(SectionFailure.ContractDrift, "a");
        data.SectionFailures["stockIdentity"] = new SectionFailureInfo(SectionFailure.ContractDrift, "b");

        await Run(data);

        _health.Verify(h => h.Record("company", SectionFailure.ContractDrift, "HPG", It.IsAny<string?>()), Times.Once);
    }

    // ---------------- vỏ rỗng = drift (không ném ngoại lệ nào, nên chỉ vị từ HasAnyValue bắt được)

    [Fact]
    public async Task a_list_whose_every_item_is_an_empty_shell_is_drift_even_though_the_provider_reported_nothing()
    {
        var data = Healthy();
        data.DividendEvents = Enumerable.Range(0, 10).Select(_ => new DividendEvent()).ToList();   // HPG thật: 10 sự kiện mọi field đều null

        var dto = await Run(data);

        _health.Verify(h => h.Record("dividendEvents", SectionFailure.ContractDrift, "HPG", It.IsAny<string?>()), Times.Once);
        dto.DividendEvents.Should().BeEmpty("hành vi người dùng thấy không đổi");
    }

    [Fact]
    public async Task an_empty_shell_in_each_other_section_is_drift_too()
    {
        var data = Healthy();
        data.IncomeStatements = new() { new IncomeStatementItem() };
        data.Peers = new() { new PeerStock() };
        data.AnalystReports = new() { new AnalystReport() };
        data.BusinessPlan = new CompanyPlan();

        await Run(data);

        foreach (var s in new[] { "incomeStatements", "peers", "analystReports", "businessPlan" })
            _health.Verify(h => h.Record(s, SectionFailure.ContractDrift, "HPG", It.IsAny<string?>()), Times.Once, s);
    }

    [Fact]
    public async Task one_core_section_empty_while_the_other_has_data_is_drift()
    {
        var data = Healthy();
        data.Indicators = new FinanceIndicators();   // vỏ rỗng, trong khi Company có dữ liệu

        await Run(data);

        _health.Verify(h => h.Record("indicators", SectionFailure.ContractDrift, "HPG", It.IsAny<string?>()), Times.Once);
    }

    [Fact]
    public async Task an_empty_company_shell_while_indicators_have_data_is_drift_on_company()
    {
        var data = Healthy();
        data.Company = new CompanyOverview();   // vỏ rỗng, trong khi Indicators có dữ liệu

        await Run(data);

        _health.Verify(h => h.Record("company", SectionFailure.ContractDrift, "HPG", It.IsAny<string?>()), Times.Once);
    }

    [Fact]
    public async Task a_wrong_symbol_gives_two_empty_core_shells_and_that_is_not_drift()
    {
        var data = new ComprehensiveStockData { Symbol = "ZZZZ", Company = new CompanyOverview(), Indicators = new FinanceIndicators() };
        _provider.Setup(p => p.GetComprehensiveFetchAsync("ZZZZ", It.IsAny<CancellationToken>())).ReturnsAsync(ComprehensiveFetch.Of(data));

        var act = () => Sut().Handle(new GetCompanyFundamentalsQuery { Symbol = "ZZZZ" }, default);

        await act.Should().ThrowAsync<KeyNotFoundException>();
        NothingRecorded();
    }

    [Fact]
    public async Task failures_reach_the_tracker_even_when_the_provider_has_no_data_to_return()
    {
        var failures = new Dictionary<string, SectionFailureInfo>
        {
            ["indicators"] = new(SectionFailure.ContractDrift, "$.data là mảng"),
            ["companyDetail"] = new(SectionFailure.ContractDrift, "$.data là mảng"),
            ["peers"] = new(SectionFailure.Upstream, "timeout"),
            ["analystReports"] = new(SectionFailure.NoData, null)
        };
        _provider.Setup(p => p.GetComprehensiveFetchAsync("HPG", It.IsAny<CancellationToken>())).ReturnsAsync(new ComprehensiveFetch(null, failures));

        var act = () => Sut().Handle(new GetCompanyFundamentalsQuery { Symbol = "HPG" }, default);

        (await act.Should().ThrowAsync<KeyNotFoundException>()).WithMessage("Không tìm thấy mã HPG");
        _health.Verify(h => h.Record("indicators", SectionFailure.ContractDrift, "HPG", "$.data là mảng"), Times.Once);
        _health.Verify(h => h.Record("company", SectionFailure.ContractDrift, "HPG", "$.data là mảng"), Times.Once);
        _health.Verify(h => h.Record("peers", SectionFailure.Upstream, "HPG", "timeout"), Times.Once);
        _health.Verify(h => h.Record("analystReports", It.IsAny<SectionFailure>(), It.IsAny<string>(), It.IsAny<string?>()), Times.Never);
    }

    [Fact]
    public async Task reported_failures_are_recorded_when_both_core_sections_are_empty_shells_but_the_shells_are_not()
    {
        var data = new ComprehensiveStockData { Symbol = "HPG", Company = new CompanyOverview(), Indicators = new FinanceIndicators() };
        data.SectionFailures["peers"] = new SectionFailureInfo(SectionFailure.ContractDrift, "x");
        _provider.Setup(p => p.GetComprehensiveFetchAsync("HPG", It.IsAny<CancellationToken>())).ReturnsAsync(ComprehensiveFetch.Of(data));

        var act = () => Sut().Handle(new GetCompanyFundamentalsQuery { Symbol = "HPG" }, default);

        await act.Should().ThrowAsync<KeyNotFoundException>().WithMessage("*không lấy được dữ liệu doanh nghiệp*");
        _health.Verify(h => h.Record("peers", SectionFailure.ContractDrift, "HPG", "x"), Times.Once);
        _health.Verify(h => h.Record("company", It.IsAny<SectionFailure>(), It.IsAny<string>(), It.IsAny<string?>()), Times.Never);
        _health.Verify(h => h.Record("indicators", It.IsAny<SectionFailure>(), It.IsAny<string>(), It.IsAny<string?>()), Times.Never);
    }

    [Fact]
    public async Task all_zero_foreign_trading_is_a_legitimate_value_not_a_shell()
    {
        var data = Healthy();
        data.ForeignTrading = new ForeignTradingSummary { TodayBuyValue = 0m, TodaySellValue = 0m, WeekBuyValue = 0m, WeekSellValue = 0m, MonthBuyValue = 0m, MonthSellValue = 0m };

        await Run(data);

        NothingRecorded();
    }

    [Fact]
    public async Task a_section_the_provider_already_reported_is_not_recorded_twice_as_a_shell()
    {
        var data = Healthy();
        data.Peers = new() { new PeerStock() };
        data.SectionFailures["peers"] = new SectionFailureInfo(SectionFailure.ContractDrift, "x");

        await Run(data);

        _health.Verify(h => h.Record("peers", It.IsAny<SectionFailure>(), It.IsAny<string>(), It.IsAny<string?>()), Times.Once);
    }

    // ---------------- không đổi gì người dùng thấy, không làm hỏng request

    [Fact]
    public async Task a_cache_hit_does_not_record_again()
    {
        var data = Healthy();
        data.SectionFailures["businessPlan"] = new SectionFailureInfo(SectionFailure.ContractDrift, "x");
        data.BusinessPlan = null;
        await Run(data);

        await Sut().Handle(new GetCompanyFundamentalsQuery { Symbol = "HPG" }, default);

        _health.Verify(h => h.Record("businessPlan", It.IsAny<SectionFailure>(), It.IsAny<string>(), It.IsAny<string?>()), Times.Once);
    }

    [Fact]
    public async Task a_tracker_that_throws_never_breaks_the_request()
    {
        _health.Setup(h => h.Record(It.IsAny<string>(), It.IsAny<SectionFailure>(), It.IsAny<string>(), It.IsAny<string?>())).Throws(new InvalidOperationException("boom"));
        var data = Healthy();
        data.SectionFailures["peers"] = new SectionFailureInfo(SectionFailure.ContractDrift, "x");

        var dto = await Run(data);

        dto.Symbol.Should().Be("HPG");
    }

    [Fact]
    public async Task the_failure_carrier_never_reaches_the_dto_or_its_json()
    {
        var data = Healthy();
        data.SectionFailures["peers"] = new SectionFailureInfo(SectionFailure.ContractDrift, "SECRET-DETAIL");

        var dto = await Run(data);

        typeof(CompanyFundamentalsDto).GetProperties().Select(p => p.Name).Should().NotContain(n => n.Contains("SectionFailure") || n.Contains("Failure"));
        var json = JsonSerializer.Serialize(dto, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        json.Should().NotContain("ectionFailure").And.NotContain("SECRET-DETAIL").And.NotContain("ContractDrift");
    }
}
