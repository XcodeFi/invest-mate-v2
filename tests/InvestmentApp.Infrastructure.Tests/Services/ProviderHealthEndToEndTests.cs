using System.Net;
using System.Text;
using FluentAssertions;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Queries.GetCompanyFundamentals;
using InvestmentApp.Infrastructure.Services.Hmoney;
using InvestmentApp.Infrastructure.Services.ProviderHealth;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace InvestmentApp.Infrastructure.Tests.Services;

/// <summary>
/// Provider thật + sổ sức khoẻ thật + query thật, chỉ HTTP và kênh cảnh báo là giả. Ca quan trọng nhất của ADR-0027: khi CẢ HAI phần lõi (chỉ báo, chi tiết công ty) cùng hỏng thì provider không có dữ liệu để trả,
/// nhưng lỗi vẫn phải tới sổ; nếu không thì lệch hợp đồng toàn phần lại là ca im lặng duy nhất.
/// </summary>
public class ProviderHealthEndToEndTests
{
    private sealed class RecordingChannel : IOpsAlertChannel
    {
        public List<OpsAlert> Sent { get; } = new();
        public Task SendAsync(OpsAlert alert, CancellationToken ct = default) { lock (Sent) Sent.Add(alert); return Task.CompletedTask; }
    }

    private sealed class FuncHandler(Func<string, HttpResponseMessage> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(send(request.RequestUri!.ToString()));
    }

    private static string Fixture(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Hmoney", name + ".json"));

    private static HttpResponseMessage Json(string body, HttpStatusCode code = HttpStatusCode.OK)
        => new(code) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private readonly RecordingChannel _channel = new();

    private GetCompanyFundamentalsQueryHandler Handler(Func<string, HttpResponseMessage> http)
    {
        var provider = new HmoneyComprehensiveDataProvider(new HttpClient(new FuncHandler(http)), NullLogger<HmoneyComprehensiveDataProvider>.Instance,
            Options.Create(new MarketDataProviderOptions { BaseUrl = "https://api-test.example.com" }));
        var tracker = new ProviderHealthTracker(new MemoryCache(new MemoryCacheOptions()), Options.Create(new ProviderHealthOptions()), _channel, TimeProvider.System,
            NullLogger<ProviderHealthTracker>.Instance);
        return new GetCompanyFundamentalsQueryHandler(provider, new MemoryCache(new MemoryCacheOptions()), Mock.Of<IMarketDataProvider>(), tracker);
    }

    /// <summary>Hai endpoint lõi hỏng theo cách <paramref name="core"/> cho biết; mọi endpoint khác trả response thật.</summary>
    private static Func<string, HttpResponseMessage> CoreBroken(Func<HttpResponseMessage> core) => url =>
    {
        if (url.Contains("companies/index") || url.Contains("company/detail")) return core();
        foreach (var (key, name) in new[] { ("company/plan", "company_plan"), ("financial-report", "financial_report"), ("get_stock_related_bussiness", "peers"), ("dividend-events", "dividend_events"),
                     ("report-analytics", "analyst_reports"), ("foreign-trading-series", "foreign_trading"), ("stock/detail", "stock_detail"), ("indices/detail", "index_detail") })
            if (url.Contains(key)) return Json(Fixture(name));
        return Json("{\"status\":404}", HttpStatusCode.NotFound);
    };

    private static async Task<Exception?> Fetch(GetCompanyFundamentalsQueryHandler h, string symbol)
    {
        try { await h.Handle(new GetCompanyFundamentalsQuery { Symbol = symbol }, default); return null; }
        catch (Exception ex) { return ex; }
    }

    [Fact]
    public async Task both_core_sections_drifting_for_three_distinct_symbols_alerts_per_section_even_though_the_provider_has_no_data_to_return()
    {
        var h = Handler(CoreBroken(() => Json("{\"status\":200,\"data\":[1,2,3]}")));   // "data" đổi từ object sang mảng

        foreach (var s in new[] { "HPG", "VNM", "FPT" })
        {
            var ex = await Fetch(h, s);
            ex.Should().BeOfType<KeyNotFoundException>("người dùng vẫn nhận đúng kết quả 'không có dữ liệu' như trước");
            ex!.Message.Should().Be($"Không tìm thấy mã {s}");
        }

        _channel.Sent.Select(a => a.Section).Should().BeEquivalentTo("indicators", "company");
        _channel.Sent.Should().OnlyContain(a => a.Symbols.Count == 3);
    }

    [Fact]
    public async Task two_symbols_are_not_enough()
    {
        var h = Handler(CoreBroken(() => Json("{\"status\":200,\"data\":[1,2,3]}")));

        await Fetch(h, "HPG");
        await Fetch(h, "VNM");

        _channel.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task both_core_sections_failing_upstream_never_alerts_and_the_user_result_is_unchanged()
    {
        var h = Handler(CoreBroken(() => Json("{\"message\":\"boom\"}", HttpStatusCode.InternalServerError)));

        foreach (var s in new[] { "HPG", "VNM", "FPT", "VIC", "MWG" })
        {
            var ex = await Fetch(h, s);
            ex.Should().BeOfType<KeyNotFoundException>();
            ex!.Message.Should().Be($"Không tìm thấy mã {s}");
        }

        _channel.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task a_wrong_symbol_whose_endpoints_return_no_data_is_not_drift()
    {
        var h = Handler(CoreBroken(() => Json("{\"status\":200,\"data\":null}")));

        foreach (var s in new[] { "AAAA", "BBBB", "CCCC" }) await Fetch(h, s);

        _channel.Sent.Should().BeEmpty();
    }
}
