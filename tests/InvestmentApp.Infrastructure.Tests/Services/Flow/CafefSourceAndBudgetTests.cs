using System.Net;
using FluentAssertions;
using InvestmentApp.Infrastructure.Repositories;
using InvestmentApp.Infrastructure.Services.Flow;
using Moq;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

namespace InvestmentApp.Infrastructure.Tests.Services.Flow;

public class CafefSourceAndBudgetTests
{
    private static string Fx(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Cafef", name));

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests = new();
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add(request);
            return Task.FromResult(respond(request));
        }
    }

    private static (CafefDailyFlowSource Sut, StubHandler Handler) Build(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var handler = new StubHandler(respond);
        return (new CafefDailyFlowSource(new HttpClient(handler) { BaseAddress = new Uri("https://example.test/") }), handler);
    }

    private static HttpResponseMessage Json(string body, HttpStatusCode code = HttpStatusCode.OK)
        => new(code) { Content = new StringContent(body) };

    [Fact]
    public void IsConfigured_follows_the_base_address()
    {
        new CafefDailyFlowSource(new HttpClient()).IsConfigured.Should().BeFalse();
        new CafefDailyFlowSource(new HttpClient { BaseAddress = new Uri("https://example.test/") }).IsConfigured.Should().BeTrue();
    }

    [Fact]
    public async Task a_client_without_a_base_address_fails_with_the_not_configured_exception_and_makes_no_request()
    {
        var handler = new StubHandler(_ => Json("{}"));
        var sut = new CafefDailyFlowSource(new HttpClient(handler));

        var act = () => sut.GetForeignPageAsync("FPT", 1, 10);

        await act.Should().ThrowAsync<FlowSourceNotConfiguredException>();
        handler.Requests.Should().BeEmpty();
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task A_non_success_status_throws_HttpRequestException_on_every_endpoint(HttpStatusCode code)
    {
        var (sut, _) = Build(_ => Json("<html>chặn</html>", code));

        await FluentActions.Awaiting(() => sut.GetForeignPageAsync("FPT", 1, 3)).Should().ThrowAsync<HttpRequestException>();
        await FluentActions.Awaiting(() => sut.GetProprietaryPageAsync("FPT", 1, 3)).Should().ThrowAsync<HttpRequestException>();
        await FluentActions.Awaiting(() => sut.GetMarketDayPageAsync("FPT", 1, 3)).Should().ThrowAsync<HttpRequestException>();
    }

    [Fact]
    public async Task A_200_html_waf_page_is_a_parse_failure_not_a_partial_page()
    {
        var (sut, _) = Build(_ => Json("<html>captcha</html>"));

        await FluentActions.Awaiting(() => sut.GetForeignPageAsync("FPT", 1, 3)).Should().ThrowAsync<System.Text.Json.JsonException>();
    }

    [Fact]
    public async Task One_call_is_exactly_one_plain_get_with_the_measured_url_and_no_extra_headers()
    {
        var (sut, handler) = Build(_ => Json(Fx("GDKhoiNgoai-FPT-p1.json")));

        var page = await sut.GetForeignPageAsync("fpt", 1, 3);

        page.Rows.Should().HaveCount(3);
        handler.Requests.Should().ContainSingle();
        var req = handler.Requests[0];
        req.Method.Should().Be(HttpMethod.Get);
        req.RequestUri!.ToString().Should().Be("https://example.test/du-lieu/ajax/pagenew/datahistory/GDKhoiNgoai.ashx?Symbol=FPT&StartDate=&EndDate=&PageIndex=1&PageSize=3");
        req.Headers.Select(h => h.Key).Should().BeEmpty("không thêm header, User-Agent hay Referer");
    }

    [Theory]
    [InlineData("GDKhoiNgoai")]
    [InlineData("GDTuDoanh")]
    [InlineData("PriceHistory")]
    public void The_endpoint_names_are_the_measured_ones(string endpoint)
        => CafefDailyFlowSource.BuildPath(endpoint, "FPT", 2, 150).Should().Be($"du-lieu/ajax/pagenew/datahistory/{endpoint}.ashx?Symbol=FPT&StartDate=&EndDate=&PageIndex=2&PageSize=150");

    [Theory]
    [InlineData("FPT", true)]
    [InlineData("fpt", true)]
    [InlineData(" FPT ", true)]
    [InlineData("ABC", true)]           // đúng 3
    [InlineData("AB", false)]
    [InlineData("ABCDEFGHIJ", true)]    // đúng 10
    [InlineData("ABCDEFGHIJK", false)]
    [InlineData("F&PT", false)]
    [InlineData("F T", false)]
    [InlineData("FPT\n", true)]         // cắt khoảng trắng đầu cuối
    [InlineData("F/../T", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Symbol_validation_is_3_to_10_letters_or_digits(string? symbol, bool valid)
    {
        CafefDailyFlowSource.IsValidSymbol(symbol).Should().Be(valid);
        if (valid) CafefDailyFlowSource.BuildPath("GDKhoiNgoai", symbol!, 1, 1).Should().Contain("Symbol=");
        else FluentActions.Invoking(() => CafefDailyFlowSource.BuildPath("GDKhoiNgoai", symbol!, 1, 1)).Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Page_arguments_are_validated()
    {
        FluentActions.Invoking(() => CafefDailyFlowSource.BuildPath("GDKhoiNgoai", "FPT", 0, 3)).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => CafefDailyFlowSource.BuildPath("GDKhoiNgoai", "FPT", 1, 0)).Should().Throw<ArgumentOutOfRangeException>();
    }

    // ---- ngân sách GET (Mongo giả bằng Moq)

    private static (FlowCallBudgetStore Sut, Mock<IMongoCollection<JobStateDocument>> Collection) BuildBudget()
    {
        var collection = new Mock<IMongoCollection<JobStateDocument>>();
        var db = new Mock<IMongoDatabase>();
        db.Setup(d => d.GetCollection<JobStateDocument>("job_state", null)).Returns(collection.Object);
        return (new FlowCallBudgetStore(db.Object), collection);
    }

    private static string Render<T>(FilterDefinition<T> f)
        => f.Render(new RenderArgs<T>(BsonSerializer.SerializerRegistry.GetSerializer<T>(), BsonSerializer.SerializerRegistry)).ToJson();

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task A_non_positive_cap_is_exhausted_without_touching_mongo(int cap)
    {
        var (sut, collection) = BuildBudget();

        (await sut.TryConsumeAsync(new DateTime(2026, 11, 30), cap)).Should().BeFalse();

        collection.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task The_increment_filters_on_the_day_key_and_calls_strictly_below_the_cap()
    {
        var (sut, collection) = BuildBudget();
        FilterDefinition<JobStateDocument>? captured = null;
        UpdateDefinition<JobStateDocument>? capturedUpdate = null;
        collection.Setup(c => c.FindOneAndUpdateAsync(It.IsAny<FilterDefinition<JobStateDocument>>(), It.IsAny<UpdateDefinition<JobStateDocument>>(),
                It.IsAny<FindOneAndUpdateOptions<JobStateDocument, JobStateDocument>>(), It.IsAny<CancellationToken>()))
            .Callback((FilterDefinition<JobStateDocument> f, UpdateDefinition<JobStateDocument> u, FindOneAndUpdateOptions<JobStateDocument, JobStateDocument> _, CancellationToken _) => { captured = f; capturedUpdate = u; })
            .ReturnsAsync(new JobStateDocument { Id = "daily-flow:2026-11-30", Calls = 1 });

        (await sut.TryConsumeAsync(new DateTime(2026, 11, 30), 200)).Should().BeTrue();

        var filter = Render(captured!);
        filter.Should().Contain("daily-flow:2026-11-30");
        filter.Should().Contain("$lt").And.Contain("200", "chặn ở Calls < cap: Calls = cap thì hết ngân sách");
        filter.Should().NotContain("$lte");
        capturedUpdate!.Render(new RenderArgs<JobStateDocument>(BsonSerializer.SerializerRegistry.GetSerializer<JobStateDocument>(), BsonSerializer.SerializerRegistry))
            .ToJson().Should().Contain("$inc");
    }

    [Fact]
    public async Task A_null_result_means_the_budget_is_exhausted()
    {
        var (sut, collection) = BuildBudget();
        collection.Setup(c => c.FindOneAndUpdateAsync(It.IsAny<FilterDefinition<JobStateDocument>>(), It.IsAny<UpdateDefinition<JobStateDocument>>(),
                It.IsAny<FindOneAndUpdateOptions<JobStateDocument, JobStateDocument>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((JobStateDocument?)null);

        (await sut.TryConsumeAsync(new DateTime(2026, 11, 30), 200)).Should().BeFalse();
    }
}
