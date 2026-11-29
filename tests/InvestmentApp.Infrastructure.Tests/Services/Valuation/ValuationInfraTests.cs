using FluentAssertions;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Screener;
using InvestmentApp.Application.MarketData.Valuation;
using InvestmentApp.Infrastructure.Repositories;
using InvestmentApp.Infrastructure.Services.Screener;
using InvestmentApp.Infrastructure.Services.Valuation;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;

namespace InvestmentApp.Infrastructure.Tests.Services.Valuation;

public class ValuationInfraTests
{
    private static string Fx(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Hmoney", name));

    // ---- parser, bản chụp thật FPT view=2

    [Fact]
    public void The_fixture_reads_eight_quarters_newest_first_in_billions_by_key()
    {
        var q = IncomeReportParser.Parse(Fx("financial-report-view2-FPT.json"));

        q.Should().HaveCount(8);
        q[0].Label.Should().Be("Q2/2026");
        q[7].Label.Should().Be("Q3/2024");
        q[0].Revenue.Should().Be(13788.5035m, "isa3 Doanh thu thuần, tỷ đồng");
        q[0].NetProfit.Should().Be(2570.3391m, "isa20 LỢI NHUẬN SAU THUẾ TNDN, tỷ đồng");
        q.Should().OnlyContain(x => x.Revenue > 0 && x.NetProfit > 0);
    }

    // ---- ngân hàng và chứng khoán dùng khoá hàng khác: bản chụp thật VCB và SSI (29/11/2026)

    [Fact]
    public void A_bank_VCB_uses_total_revenue_and_isa22_and_the_revenue_is_labelled_as_the_source_names_it()
    {
        var r = IncomeReportParser.ParseReport(Fx("financial-report-view2-VCB.json"));

        r.RevenueLabel.Should().Be("Tổng doanh thu");
        r.Quarters[0].Label.Should().Be("Q3/2026");
        r.Quarters[0].Revenue.Should().Be(47852.284m, "total_revenue, tỷ đồng");
        r.Quarters[0].NetProfit.Should().Be(9033.302m, "isa22 Lợi nhuận sau thuế");
        r.Quarters[1].NetProfit.Should().Be(14542.276m);
        r.Quarters.Should().OnlyContain(q => q.Revenue != null && q.NetProfit != null);
    }

    [Fact]
    public void A_securities_firm_SSI_uses_isa3_operating_revenue_and_isa22()
    {
        var r = IncomeReportParser.ParseReport(Fx("financial-report-view2-SSI.json"));

        r.RevenueLabel.Should().Be("Doanh thu thuần về hoạt động kinh doanh");
        r.Quarters[0].Revenue.Should().Be(3167.958m);
        r.Quarters[0].NetProfit.Should().Be(1124.9235m, "isa22 Lợi nhuận sau thuế thu nhập doanh nghiệp");
    }

    [Fact]
    public void A_non_financial_company_FPT_keeps_isa3_and_isa20_with_its_own_revenue_label()
    {
        var r = IncomeReportParser.ParseReport(Fx("financial-report-view2-FPT.json"));

        r.RevenueLabel.Should().Be("Doanh thu thuần");
        r.Quarters[0].NetProfit.Should().Be(2570.3391m);
    }

    [Fact]
    public void Net_profit_is_chosen_by_key_AND_a_name_that_says_profit_after_tax_so_a_stray_isa20_or_isa22_row_is_not_taken()
    {
        var json = """{"status":200,"data":{"headers":[{"year":2026,"quarter":1}],"rows":[{"key":"isa20","name":"Chi phí khác","values":[99]},{"key":"isa22","name":"Lợi nhuận sau thuế","values":[7]},{"key":"isa3","name":"Doanh thu thuần","values":[50]}]}}""";

        IncomeReportParser.ParseReport(json).Quarters[0].NetProfit.Should().Be(7m);
    }

    [Fact]
    public void When_both_isa20_and_isa22_are_profit_after_tax_isa20_wins_as_before()
    {
        var json = """{"status":200,"data":{"headers":[{"year":2026,"quarter":1}],"rows":[{"key":"isa22","name":"Lợi nhuận sau thuế","values":[7]},{"key":"isa20","name":"LỢI NHUẬN SAU THUẾ TNDN","values":[5]}]}}""";

        IncomeReportParser.ParseReport(json).Quarters[0].NetProfit.Should().Be(5m);
    }

    [Fact]
    public void An_unknown_statement_with_neither_revenue_nor_profit_rows_gives_nulls_and_no_label()
    {
        var json = """{"status":200,"data":{"headers":[{"year":2026,"quarter":1}],"rows":[{"key":"zzz","name":"Khác","values":[1]}]}}""";

        var r = IncomeReportParser.ParseReport(json);

        r.RevenueLabel.Should().BeNull();
        r.Quarters.Should().ContainSingle().Which.Should().Be(new QuarterlyIncome(2026, 1, null, null));
    }

    [Fact]
    public void Keys_pick_the_rows_and_the_inconsistent_capitalisation_of_the_name_does_not_matter()
    {
        var json = Fx("financial-report-view2-FPT.json").Replace("LỢI NHUẬN SAU THUẾ TNDN", "lợi nhuận Sau thuế");

        IncomeReportParser.Parse(json)[0].NetProfit.Should().Be(2570.3391m);
    }

    [Fact]
    public void A_missing_row_gives_null_never_zero()
    {
        var json = Fx("financial-report-view2-FPT.json").Replace("\"key\":\"isa20\"", "\"key\":\"khac\"");

        var q = IncomeReportParser.Parse(json);

        q.Should().OnlyContain(x => x.NetProfit == null);
        q[0].Revenue.Should().Be(13788.5035m);
    }

    [Fact]
    public void Annual_columns_quarter_zero_are_skipped()
    {
        var json = """{"status":200,"data":{"headers":[{"year":2025,"quarter":0},{"year":2025,"quarter":4}],"rows":[{"key":"isa3","name":"Doanh thu thuần","values":[1,2]},{"key":"isa20","name":"Lợi nhuận sau thuế","values":[3,4]}]}}""";

        var q = IncomeReportParser.Parse(json);

        q.Should().ContainSingle().Which.Should().Be(new QuarterlyIncome(2025, 4, 2m, 4m));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("""{"status":500,"data":{}}""")]
    [InlineData("""{"status":200,"data":{"headers":[{"year":2025}],"rows":[]}}""")]
    public void A_malformed_body_throws(string body)
        => FluentActions.Invoking(() => IncomeReportParser.Parse(body)).Should().Throw<Exception>();

    [Fact]
    public void The_request_path_is_view_2_by_quarter_with_no_start_date_and_the_symbol_is_validated()
    {
        HmoneyIncomeHistorySource.BuildPath("fpt").Should().StartWith("/v1/ios/company/financial-report?symbol=FPT&view=2&period=2&expanded=false&");
        FluentActions.Invoking(() => HmoneyIncomeHistorySource.BuildPath("F&PT")).Should().Throw<ArgumentException>();
    }

    // ---- bản chụp technical-filter: 0 là "chưa có số"

    [Fact]
    public void Screener_fixture_keeps_a_source_zero_pe4q_as_zero_so_the_comparer_can_treat_it_as_missing()
    {
        var page = TechnicalFilterParser.Parse(Fx("technical-filter-3rows.json"));

        var cee = page.Rows.Single(r => r.Symbol == "CEE");
        cee.Pe4Q.Should().Be(0m);
        cee.IcbGroup.Should().Be("2000");
        page.Rows.Single(r => r.Symbol == "VCB").IcbGroup.Should().Be("8301");
        page.Rows.Single(r => r.Symbol == "FPT").IcbGroup.Should().Be("9000");
    }

    // ---- Mongo ánh xạ

    [Fact]
    public void The_income_document_round_trips_with_decimal128_and_keeps_null()
    {
        var c = new CachedIncome("fpt", new DateTime(2026, 11, 29, 1, 0, 0, DateTimeKind.Utc), new DateTime(2026, 11, 29, 2, 0, 0, DateTimeKind.Utc),
            new[] { new QuarterlyIncome(2026, 2, 13788.5035m, 2570.3391m), new QuarterlyIncome(2026, 1, null, 2476.7898m) });

        var bson = SymbolIncomeStore.ToDocument(c).ToBsonDocument();
        var q0 = bson["Quarters"].AsBsonArray[0].AsBsonDocument;
        q0["Revenue"].BsonType.Should().Be(BsonType.Decimal128);
        q0["NetProfit"].BsonType.Should().Be(BsonType.Decimal128);
        bson["_id"].AsString.Should().Be("FPT");

        var back = SymbolIncomeStore.ToCached(MongoDB.Bson.Serialization.BsonSerializer.Deserialize<SymbolIncomeDocument>(bson));
        back.Quarters.Should().Equal(c.Quarters);
        back.FetchedAtUtc.Should().Be(c.FetchedAtUtc);
        back.CheckedAtUtc.Should().Be(c.CheckedAtUtc);
        SymbolIncomeStore.CollectionName.Should().Be("symbol_income_quarters");
    }

    [Fact]
    public void The_document_keeps_at_most_eight_newest_quarters()
    {
        var qs = Enumerable.Range(0, 20).Select(i => new QuarterlyIncome(2020 + i / 4, i % 4 + 1, 1m, 1m)).ToList();

        SymbolIncomeStore.ToDocument(new CachedIncome("X", DateTime.UtcNow, DateTime.UtcNow, qs)).Quarters.Should().HaveCount(8);
    }

    // ---- dịch vụ

    private sealed class FakeTime(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan by) => _now += by;
    }

    private sealed class FakeScreener(params ScreenerRow[] rows) : IMarketScreenerService
    {
        public string? Unavailable;
        public Task<ScreenerSnapshot> GetSnapshotAsync(CancellationToken ct = default)
            => Task.FromResult(new ScreenerSnapshot { Rows = rows, UnavailableReason = Unavailable });
    }

    private sealed class FakeSource : IIncomeHistorySource
    {
        public int Calls;
        public List<string> Symbols = new();
        public Func<IReadOnlyList<QuarterlyIncome>> Result = () => Quarters(2026, 2);
        public string? Label = "Doanh thu thuần";
        public Func<Exception?>? Fail;

        public Task<IncomeHistory> FetchAsync(string symbol, CancellationToken ct = default)
        {
            Calls++;
            Symbols.Add(symbol);
            var ex = Fail?.Invoke();
            if (ex != null) throw ex;
            return Task.FromResult(new IncomeHistory(Result(), Label));
        }
    }

    private sealed class FakeStore : ISymbolIncomeStore
    {
        public Dictionary<string, CachedIncome> Data = new();
        public int Saves;
        public bool ThrowOnRead;
        public Task<CachedIncome?> GetAsync(string symbol, CancellationToken ct = default)
        {
            if (ThrowOnRead) throw new InvalidOperationException("mongo");
            return Task.FromResult(Data.GetValueOrDefault(symbol));
        }
        public Task SaveAsync(CachedIncome income, CancellationToken ct = default) { Saves++; Data[income.Symbol] = income; return Task.CompletedTask; }
    }

    /// <summary>8 quý kết thúc ở (y, q), mới nhất trước.</summary>
    private static IReadOnlyList<QuarterlyIncome> Quarters(int y, int q)
        => Enumerable.Range(0, 8).Select(i => { var idx = y * 4 + q - 1 - i; return new QuarterlyIncome(idx / 4, idx % 4 + 1, 100m + i, 10m + i); }).ToList();

    private static ScreenerRow R(string sym, string group, decimal pe) => new(sym, "HOSE", group, 1000m, 20_000m, 1e6m, 20_000m, pe, 1m, 15m, 5m, 100m, 50, 50, 50, 1m);

    private static readonly DateTimeOffset Now = new(2026, 11, 29, 10, 0, 0, TimeSpan.FromHours(7));

    private static (ValuationPictureService Sut, FakeSource Source, FakeStore Store, FakeTime Time, FakeScreener Screener) Build(params ScreenerRow[] rows)
    {
        var screener = new FakeScreener(rows);
        var source = new FakeSource();
        var store = new FakeStore();
        var time = new FakeTime(Now);
        return (new ValuationPictureService(screener, source, store, time, NullLogger<ValuationPictureService>.Instance), source, store, time, screener);
    }

    private static ScreenerRow[] Peers() => Enumerable.Range(0, 6).Select(i => R($"P{i}", "2000", 5m + i)).ToArray();

    [Fact]
    public async Task A_symbol_with_no_cache_fetches_exactly_its_own_one_get_and_stores_it()
    {
        var (sut, source, store, _, _) = Build(Peers());

        var p = await sut.GetAsync("p1");

        source.Symbols.Should().Equal("P1");
        store.Saves.Should().Be(1);
        p!.Industry.HasGroup.Should().BeTrue();
        p.IncomeDataThrough.Should().Be("Q2/2026");
        p.Growth.NetProfitQuarterYoY.Status.Should().Be("ok");
    }

    [Fact]
    public async Task The_revenue_label_from_the_source_is_cached_and_carried_to_the_picture()
    {
        var (sut, source, store, _, _) = Build(Peers());
        source.Label = "Tổng doanh thu";

        var p = await sut.GetAsync("P1");

        p!.RevenueLabel.Should().Be("Tổng doanh thu");
        store.Data["P1"].RevenueLabel.Should().Be("Tổng doanh thu");
        p.Facts.Should().Contain(f => f.StartsWith("Tổng doanh thu 4 quý"));
        p.Facts.Should().NotContain(f => f.StartsWith("Doanh thu 4 quý"));
    }

    [Fact]
    public void The_revenue_label_round_trips_through_the_document()
    {
        var c = new CachedIncome("VCB", DateTime.UtcNow, DateTime.UtcNow, new[] { new QuarterlyIncome(2026, 3, 1m, 2m) }, "Tổng doanh thu");

        SymbolIncomeStore.ToCached(SymbolIncomeStore.ToDocument(c)).RevenueLabel.Should().Be("Tổng doanh thu");
    }

    [Fact]
    public async Task A_cache_that_already_holds_the_expected_quarter_makes_no_call()
    {
        var (sut, source, store, time, _) = Build(Peers());
        store.Data["P1"] = new CachedIncome("P1", Now.UtcDateTime.AddDays(-60), Now.UtcDateTime.AddDays(-60), Quarters(2026, 3));

        await sut.GetAsync("P1");
        time.Advance(TimeSpan.FromDays(30));
        await sut.GetAsync("P1");

        source.Calls.Should().Be(0);
    }

    [Fact]
    public async Task A_lagging_source_is_not_refetched_on_every_view_only_once_a_week()
    {
        var (sut, source, store, time, _) = Build(Peers());
        await sut.GetAsync("P1");               // lấy Q2/2026 dù mong đợi Q3 (nguồn chậm)
        source.Calls.Should().Be(1);

        for (var i = 0; i < 5; i++) { time.Advance(TimeSpan.FromHours(20)); await sut.GetAsync("P1"); }   // ~4 ngày
        source.Calls.Should().Be(1, "chưa đủ 7 ngày kể từ lần kiểm");

        time.Advance(TimeSpan.FromDays(4));
        await sut.GetAsync("P1");
        source.Calls.Should().Be(2);
    }

    [Fact]
    public async Task A_failing_source_serves_the_cached_numbers_and_retries_in_about_a_day_not_every_view()
    {
        var (sut, source, store, time, _) = Build(Peers());
        store.Data["P1"] = new CachedIncome("P1", Now.UtcDateTime.AddDays(-100), Now.UtcDateTime.AddDays(-100), Quarters(2026, 2));
        source.Fail = () => new HttpRequestException("chặn");

        var p = await sut.GetAsync("P1");
        p!.IncomeDataThrough.Should().Be("Q2/2026");
        source.Calls.Should().Be(1);

        await sut.GetAsync("P1");
        source.Calls.Should().Be(1, "không gọi lại ngay");

        time.Advance(TimeSpan.FromDays(1.1));
        await sut.GetAsync("P1");
        source.Calls.Should().Be(2);
    }

    [Fact]
    public async Task A_failing_source_with_no_cache_still_returns_the_industry_part_with_a_note()
    {
        var (sut, source, _, _, _) = Build(Peers());
        source.Fail = () => new HttpRequestException("chặn");

        var p = await sut.GetAsync("P1");

        p!.Industry.HasGroup.Should().BeTrue();
        p.IncomeDataThrough.Should().BeNull();
        p.Notes.Should().Contain(n => n.Contains("Chưa lấy được số liệu"));
    }

    [Fact]
    public async Task An_unknown_symbol_with_no_income_returns_null_not_an_error()
    {
        var (sut, source, _, _, _) = Build(Peers());
        source.Fail = () => new HttpRequestException("404");

        (await sut.GetAsync("ZZZ")).Should().BeNull();
    }

    [Fact]
    public async Task A_broken_store_never_breaks_the_picture()
    {
        var (sut, _, store, _, _) = Build(Peers());
        store.ThrowOnRead = true;

        (await sut.GetAsync("P1"))!.IncomeDataThrough.Should().Be("Q2/2026");
    }

    [Fact]
    public async Task When_the_screener_snapshot_is_unavailable_the_growth_part_still_works()
    {
        var (sut, _, _, _, screener) = Build(Peers());
        screener.Unavailable = "Dữ liệu sàng lọc quá cũ";

        var p = await sut.GetAsync("P1");

        p!.Industry.HasGroup.Should().BeFalse();
        p.Notes.Should().Contain(n => n.Contains("Kho dữ liệu sàng lọc chưa có"));
    }

    [Fact]
    public async Task The_service_never_fans_out_a_single_call_touches_one_symbol()
    {
        var (sut, source, _, _, _) = Build(Peers());

        await sut.GetAsync("P0");

        source.Symbols.Distinct().Should().HaveCount(1);
    }
}
