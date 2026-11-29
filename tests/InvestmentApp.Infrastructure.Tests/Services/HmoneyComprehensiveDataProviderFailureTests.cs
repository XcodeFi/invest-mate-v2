using System.Net;
using System.Text;
using FluentAssertions;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Infrastructure.Services.Hmoney;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace InvestmentApp.Infrastructure.Tests.Services;

/// <summary>
/// Phân loại vì sao một khối không lấy được (ADR-0027): JSON lệch hợp đồng là ContractDrift, HTTP lỗi và hết hạn là Upstream, 200 mà rỗng là NoData,
/// còn người dùng đóng tab (ct huỷ) thì KHÔNG phải lỗi nguồn: ném lại và không ghi nhận. Hết hạn của HttpClient là TaskCanceledException khi ct CHƯA huỷ: Upstream.
/// </summary>
public class HmoneyComprehensiveDataProviderFailureTests
{
    private readonly Mock<ILogger<HmoneyComprehensiveDataProvider>> _logger = new();
    private readonly IOptions<MarketDataProviderOptions> _options = Options.Create(new MarketDataProviderOptions { BaseUrl = "https://api-test.example.com" });

    private static string Fixture(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Hmoney", name + ".json"));

    private static Dictionary<string, string> Real() => new()
    {
        ["companies/index"] = Fixture("finance_indicators"),
        ["company/detail"] = Fixture("company_detail"),
        ["company/plan"] = Fixture("company_plan"),
        ["financial-report"] = Fixture("financial_report"),
        ["get_stock_related_bussiness"] = Fixture("peers"),
        ["dividend-events"] = Fixture("dividend_events"),
        ["report-analytics"] = Fixture("analyst_reports"),
        ["foreign-trading-series"] = Fixture("foreign_trading"),
        ["stock/detail"] = Fixture("stock_detail"),
        ["indices/detail"] = Fixture("index_detail")
    };

    private HmoneyComprehensiveDataProvider Provider(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send)
        => new(new HttpClient(new FuncHandler(send)), _logger.Object, _options);

    private static Task<HttpResponseMessage> Json(string body, HttpStatusCode code = HttpStatusCode.OK)
        => Task.FromResult(new HttpResponseMessage(code) { Content = new StringContent(body, Encoding.UTF8, "application/json") });

    /// <summary>Trả response thật cho mọi endpoint, trừ các endpoint có đoạn URL nằm trong <paramref name="overrides"/>.</summary>
    private HmoneyComprehensiveDataProvider With(Dictionary<string, Func<Task<HttpResponseMessage>>> overrides)
    {
        var real = Real();
        return Provider((req, _) =>
        {
            var url = req.RequestUri!.ToString();
            foreach (var o in overrides) if (url.Contains(o.Key)) return o.Value();
            foreach (var r in real) if (url.Contains(r.Key)) return Json(r.Value);
            return Json("{\"status\":404}", HttpStatusCode.NotFound);
        });
    }

    [Fact]
    public async Task all_sections_available_means_no_failures_are_recorded()
    {
        var result = await With(new()).GetComprehensiveDataAsync("HAH");

        result!.SectionFailures.Should().BeEmpty();
    }

    [Fact]
    public async Task a_json_shape_that_does_not_match_the_contract_is_contract_drift_with_a_short_human_detail()
    {
        // nguồn đổi "data" thành mảng trong khi code khai object
        var result = await With(new() { ["financial-report"] = () => Json("{\"status\":200,\"data\":[1,2,3]}") }).GetComprehensiveDataAsync("HAH");

        var f = result!.SectionFailures["incomeStatements"];
        f.Failure.Should().Be(SectionFailure.ContractDrift);
        f.Detail.Should().NotBeNullOrWhiteSpace().And.NotContain("   at ", "chi tiết là một câu ngắn, không phải stack trace");
        f.Detail!.Length.Should().BeLessThanOrEqualTo(200);
        result.IncomeStatements.Should().BeEmpty("hành vi người dùng thấy không đổi");
    }

    [Fact]
    public async Task an_http_error_status_is_upstream_not_drift()
    {
        var result = await With(new() { ["company/plan"] = () => Json("{\"message\":\"boom\"}", HttpStatusCode.InternalServerError) }).GetComprehensiveDataAsync("HAH");

        result!.SectionFailures["businessPlan"].Failure.Should().Be(SectionFailure.Upstream);
    }

    [Fact]
    public async Task an_httpclient_timeout_while_the_caller_has_not_cancelled_is_upstream()
    {
        var result = await With(new() { ["foreign-trading-series"] = () => throw new TaskCanceledException("The request was canceled due to the configured HttpClient.Timeout") })
            .GetComprehensiveDataAsync("HAH", CancellationToken.None);

        result!.SectionFailures["foreignTrading"].Failure.Should().Be(SectionFailure.Upstream);
        result.ForeignTrading.Should().BeNull();
    }

    [Fact]
    public async Task a_very_long_error_message_is_cut_to_a_short_single_line_detail()
    {
        var result = await With(new() { ["dividend-events"] = () => throw new TaskCanceledException(new string('x', 500) + "\nsecond line") }).GetComprehensiveDataAsync("HAH");

        var d = result!.SectionFailures["dividendEvents"].Detail!;
        d.Length.Should().BeLessThanOrEqualTo(200);
        d.Should().NotContain("\n");
    }

    [Fact]
    public async Task a_200_with_no_payload_is_no_data_and_is_not_a_failure_worth_counting()
    {
        var result = await With(new() { ["report-analytics"] = () => Json("{\"status\":200,\"data\":null}") }).GetComprehensiveDataAsync("HAH");

        result!.SectionFailures["analystReports"].Failure.Should().Be(SectionFailure.NoData);
    }

    [Fact]
    public async Task when_both_core_sections_fail_the_data_is_still_null_but_the_fetch_carries_every_failure()
    {
        var provider = With(new()
        {
            ["companies/index"] = () => Json("{\"status\":200,\"data\":[1]}"),
            ["company/detail"] = () => Json("{\"message\":\"boom\"}", HttpStatusCode.InternalServerError)
        });

        var fetch = await provider.GetComprehensiveFetchAsync("HAH");

        fetch.Data.Should().BeNull("hành vi cũ của GetComprehensiveDataAsync không đổi");
        (await provider.GetComprehensiveDataAsync("HAH")).Should().BeNull();
        fetch.Failures["indicators"].Failure.Should().Be(SectionFailure.ContractDrift);
        fetch.Failures["companyDetail"].Failure.Should().Be(SectionFailure.Upstream);
    }

    [Fact]
    public async Task a_cancelled_caller_is_rethrown_and_is_not_logged_as_a_source_failure()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = () => With(new()).GetComprehensiveDataAsync("HAH", cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        _logger.Invocations.Where(i => i.Method.Name == "Log" && (LogLevel)i.Arguments[0] >= LogLevel.Warning).Should().BeEmpty("người dùng đóng tab không phải lỗi nguồn");
    }

    private sealed class FuncHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => send(request, cancellationToken);
    }
}
