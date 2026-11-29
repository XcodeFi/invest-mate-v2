using FluentAssertions;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Flow;
using InvestmentApp.Domain.Constants;
using InvestmentApp.Infrastructure.Repositories;
using InvestmentApp.Infrastructure.Services.Flow;
using MongoDB.Bson;

namespace InvestmentApp.Infrastructure.Tests.Services.Flow;

public class DailyFlowMergeAndStoreTests
{
    private static readonly DateTime D1 = new(2026, 11, 25);
    private static readonly DateTime D2 = new(2026, 11, 26);

    [Fact]
    public void Join_skips_never_zero_fills_a_day_missing_on_one_side()
    {
        var foreign = new[] { new ForeignFlowRow(D1, 10, 1000, 5, 400, 5, 600, null, 24.5m), new ForeignFlowRow(D2, 1, 100, 1, 100, 0, 0, null, 24.5m) };
        var prop = new[] { new ProprietaryFlowRow(D2, 3, 2, 300, 200) };       // thiếu D1
        var market = new[] { new MarketDayRow(D1, 100, 5000, 7, 700) };         // thiếu D2

        var bars = DailyFlowMerger.Join(foreign, prop, market);

        bars.Should().HaveCount(2);
        var d1 = bars.Single(b => b.Date == D1);
        d1.PropBuyVal.Should().BeNull();
        d1.PropNetVal.Should().BeNull();
        d1.ForeignNetVal.Should().Be(600m);
        d1.PutThroughVal.Should().Be(700m);
        var d2 = bars.Single(b => b.Date == D2);
        d2.PutThroughVal.Should().BeNull("thiếu ở nguồn thì null, không phải 0");
        d2.MatchedVal.Should().BeNull();
        d2.PropNetVal.Should().Be(100m, "tự doanh ròng = mua − bán");
        d2.ForeignNetVal.Should().Be(0m, "0 thật của nguồn vẫn là 0");
    }

    [Fact]
    public void Join_orders_by_date_ascending()
    {
        var bars = DailyFlowMerger.Join(new[] { new ForeignFlowRow(D2, 1, 1, 1, 1, 0, 0, null, null), new ForeignFlowRow(D1, 1, 1, 1, 1, 0, 0, null, null) },
            Array.Empty<ProprietaryFlowRow>(), Array.Empty<MarketDayRow>());

        bars.Select(b => b.Date).Should().Equal(D1, D2);
    }

    [Fact]
    public void MergeInto_appends_new_days_and_keeps_old_ones()
    {
        var existing = new[] { new DailyFlowBar { Date = D1, ForeignNetVal = 1m } };
        var incoming = new[] { new DailyFlowBar { Date = D2, ForeignNetVal = 2m } };

        var merged = DailyFlowMerger.MergeInto(existing, incoming, 100);

        merged.Select(b => b.ForeignNetVal).Should().Equal(1m, 2m);
    }

    [Fact]
    public void MergeInto_same_day_new_fields_win_and_missing_fields_keep_the_stored_value()
    {
        var existing = new[] { new DailyFlowBar { Date = D1, ForeignNetVal = 1m, PropNetVal = 5m } };
        var incoming = new[] { new DailyFlowBar { Date = D1, ForeignNetVal = 9m } };       // nguồn tự doanh tạm thiếu ngày này

        var merged = DailyFlowMerger.MergeInto(existing, incoming, 100);

        merged.Should().ContainSingle().Which.Should().BeEquivalentTo(new DailyFlowBar { Date = D1, ForeignNetVal = 9m, PropNetVal = 5m });
    }

    [Fact]
    public void MergeInto_is_idempotent()
    {
        var incoming = new[] { new DailyFlowBar { Date = D1, ForeignNetVal = 1m }, new DailyFlowBar { Date = D2, ForeignNetVal = 2m } };

        var once = DailyFlowMerger.MergeInto(Array.Empty<DailyFlowBar>(), incoming, 100);
        var twice = DailyFlowMerger.MergeInto(once, incoming, 100);

        twice.Should().BeEquivalentTo(once, o => o.WithStrictOrdering());
    }

    [Fact]
    public void MergeInto_keeps_only_the_newest_max_bars()
    {
        var incoming = Enumerable.Range(0, 10).Select(i => new DailyFlowBar { Date = D1.AddDays(i) }).ToList();

        DailyFlowMerger.MergeInto(Array.Empty<DailyFlowBar>(), incoming, 4).Select(b => b.Date).Should().Equal(incoming.TakeLast(4).Select(b => b.Date));
    }

    private static DailyFlowBar FullBar(DateTime d) => new()
    {
        Date = d, ForeignBuyVal = 268_395_940_000m, ForeignSellVal = 86_495_355_000m, ForeignNetVal = 181_900_585_000m, ForeignNetQty = 4_047_400m,
        ForeignOwnPct = 24.51m, PropBuyVal = 24_324_855_000m, PropSellVal = 51_774_335_000m, PropNetVal = -27_449_480_000m,
        PutThroughQty = 2_560_000m, PutThroughVal = 112_760_000_000m, MatchedQty = 12_431_700m, MatchedVal = 557_950_000_000m
    };

    [Fact]
    public void Document_round_trips_every_field_with_decimal128_and_a_utc_date()
    {
        var refreshed = new DateTime(2026, 11, 27, 9, 0, 0, DateTimeKind.Utc);
        var series = new DailyFlowSeries("fpt", refreshed, new[] { FullBar(new DateTime(2026, 11, 27)), new DailyFlowBar { Date = D1 } });

        var bson = DailyFlowStore.ToDocument(series).ToBsonDocument();
        var bar = bson["Bars"].AsBsonArray.Select(x => x.AsBsonDocument).Single(b => b.Contains("ForeignNetVal") && !b["ForeignNetVal"].IsBsonNull);
        foreach (var name in new[] { "ForeignBuyVal", "ForeignSellVal", "ForeignNetVal", "ForeignNetQty", "ForeignOwnPct", "PropBuyVal", "PropSellVal", "PropNetVal", "PutThroughQty", "PutThroughVal", "MatchedQty", "MatchedVal" })
            bar[name].BsonType.Should().Be(BsonType.Decimal128, name);
        bson["_id"].AsString.Should().Be("FPT");

        var back = DailyFlowStore.ToSeries(MongoDB.Bson.Serialization.BsonSerializer.Deserialize<DailyFlowSeriesDocument>(bson));
        back.Symbol.Should().Be("FPT");
        back.RefreshedAtUtc.Should().Be(refreshed);
        back.Bars.Should().BeEquivalentTo(series.Bars.OrderBy(b => b.Date).ToList(), o => o.WithStrictOrdering().Excluding(b => b.Date));
        back.Bars.Select(b => b.Date).Should().Equal(D1, new DateTime(2026, 11, 27));
    }

    [Fact]
    public void Null_fields_stay_null_never_zero_through_bson()
    {
        var series = new DailyFlowSeries("FPT", DateTime.UtcNow, new[] { new DailyFlowBar { Date = D1, ForeignNetVal = 5m } });

        var back = DailyFlowStore.ToSeries(MongoDB.Bson.Serialization.BsonSerializer.Deserialize<DailyFlowSeriesDocument>(DailyFlowStore.ToDocument(series).ToBsonDocument()));

        back.Bars[0].PropNetVal.Should().BeNull();
        back.Bars[0].PutThroughVal.Should().BeNull();
        back.Bars[0].ForeignNetVal.Should().Be(5m);
    }

    [Fact]
    public void Document_is_capped_at_max_bars_keeping_the_newest()
    {
        var bars = Enumerable.Range(0, DailyFlowStore.MaxBars + 20).Select(i => new DailyFlowBar { Date = D1.AddDays(i) }).ToList();

        var doc = DailyFlowStore.ToDocument(new DailyFlowSeries("FPT", DateTime.UtcNow, bars));

        doc.Bars.Should().HaveCount(DailyFlowStore.MaxBars);
        doc.Bars.Last().Date.Should().Be(bars.Last().Date);
    }

    private static readonly string[] AllFields =
    {
        "ForeignBuyVal", "ForeignSellVal", "ForeignNetVal", "ForeignNetQty", "ForeignOwnPct", "PropBuyVal", "PropSellVal", "PropNetVal",
        "PutThroughQty", "PutThroughVal", "MatchedQty", "MatchedVal"
    };

    private static DailyFlowBar With(string field, decimal? value)
    {
        object boxed = new DailyFlowBar { Date = D1 };
        typeof(DailyFlowBar).GetProperty(field)!.SetValue(boxed, value);
        return (DailyFlowBar)boxed;
    }

    private static decimal? Get(DailyFlowBar b, string field) => (decimal?)typeof(DailyFlowBar).GetProperty(field)!.GetValue(b);

    [Fact]
    public void The_field_list_covers_every_decimal_property_of_the_bar()
        => typeof(DailyFlowBar).GetProperties().Where(p => p.PropertyType == typeof(decimal?)).Select(p => p.Name).Should().BeEquivalentTo(AllFields);

    [Theory]
    [MemberData(nameof(FieldNames))]
    public void MergeInto_per_field_a_new_null_never_overwrites_a_stored_value(string field)
    {
        var merged = DailyFlowMerger.MergeInto(new[] { With(field, 7m) }, new[] { With(field, null) }, 100);

        Get(merged.Single(), field).Should().Be(7m);
    }

    [Theory]
    [MemberData(nameof(FieldNames))]
    public void MergeInto_per_field_a_new_value_wins_over_a_stored_one(string field)
    {
        var merged = DailyFlowMerger.MergeInto(new[] { With(field, 7m) }, new[] { With(field, 9m) }, 100);

        Get(merged.Single(), field).Should().Be(9m);
    }

    [Theory]
    [MemberData(nameof(FieldNames))]
    public void MergeInto_per_field_a_new_value_fills_a_stored_null_and_a_zero_is_a_real_value(string field)
    {
        Get(DailyFlowMerger.MergeInto(new[] { With(field, null) }, new[] { With(field, 9m) }, 100).Single(), field).Should().Be(9m);
        Get(DailyFlowMerger.MergeInto(new[] { With(field, 7m) }, new[] { With(field, 0m) }, 100).Single(), field).Should().Be(0m, "0 thật của nguồn ghi đè");
    }

    public static IEnumerable<object[]> FieldNames() => AllFields.Select(f => new object[] { f });

    [Fact]
    public void Document_is_capped_at_exactly_max_bars_one_more_is_trimmed_and_the_exact_count_is_kept()
    {
        DailyFlowStore.MaxBars.Should().Be(600);
        var over = Enumerable.Range(0, 601).Select(i => new DailyFlowBar { Date = D1.AddDays(i) }).ToList();
        var exact = over.Take(600).ToList();

        var a = DailyFlowStore.ToDocument(new DailyFlowSeries("FPT", DateTime.UtcNow, over));
        var b = DailyFlowStore.ToDocument(new DailyFlowSeries("FPT", DateTime.UtcNow, exact));

        a.Bars.Should().HaveCount(600);
        a.Bars.First().Date.Should().Be(over[1].Date, "ngày cũ nhất bị cắt");
        b.Bars.Should().HaveCount(600);
        DailyFlowMerger.MergeInto(Array.Empty<DailyFlowBar>(), over, 600).Should().HaveCount(600);
    }

    [Fact]
    public void A_year_of_full_bars_is_far_below_4mb()
    {
        var bars = Enumerable.Range(0, 300).Select(i => FullBar(D1.AddDays(i))).ToList();

        var size = DailyFlowStore.ToDocument(new DailyFlowSeries("FPT", DateTime.UtcNow, bars)).ToBson().Length;

        size.Should().BeLessThan(4 * 1024 * 1024);
    }

    [Fact]
    public void The_collection_and_budget_key_names_are_pinned()
    {
        DailyFlowStore.CollectionName.Should().Be("daily_flow_series");
        FlowCallBudgetStore.KeyFor(new DateTime(2026, 11, 30)).Should().Be("daily-flow:2026-11-30");
    }

    [Fact]
    public void The_bar_exposes_exactly_the_agreed_fields()
    {
        typeof(DailyFlowBar).GetProperties().Select(p => p.Name).Should().BeEquivalentTo(new[]
        {
            "Date", "ForeignBuyVal", "ForeignSellVal", "ForeignNetVal", "ForeignNetQty", "ForeignOwnPct",
            "PropBuyVal", "PropSellVal", "PropNetVal", "PutThroughQty", "PutThroughVal", "MatchedQty", "MatchedVal"
        });
    }

    [Fact]
    public void Vn30_is_the_first_tracked_block()
    {
        Vn30Basket.Symbols.Should().HaveCount(30);
    }

    [Fact]
    public void the_backfill_version_survives_the_document_round_trip()
    {
        var series = new DailyFlowSeries("FPT", DateTime.UtcNow, new[] { new DailyFlowBar { Date = new DateTime(2026, 11, 27) } }) { BackfillVersion = 2 };

        var doc = DailyFlowStore.ToDocument(series);

        doc.BackfillVersion.Should().Be(2);
        DailyFlowStore.ToSeries(doc).BackfillVersion.Should().Be(2);
    }

    [Fact]
    public void a_stored_document_without_the_field_reads_as_version_zero()
    {
        var legacy = new DailyFlowSeriesDocument { Id = "FPT", Symbol = "FPT", RefreshedAt = DateTime.UtcNow };

        DailyFlowStore.ToSeries(legacy).BackfillVersion.Should().Be(0);
    }
    [Fact]
    public void The_failure_mark_key_is_the_exact_day_and_symbol_string_and_never_collides_with_the_budget_key()
    {
        var day = new DateTime(2026, 11, 30, 17, 45, 0);

        FlowFailureMarkStore.KeyFor(day, "FPT").Should().Be("daily-flow-fail:2026-11-30:FPT");
        FlowFailureMarkStore.KeyFor(day, "VCB").Should().NotBe(FlowFailureMarkStore.KeyFor(day, "FPT"));
        FlowFailureMarkStore.KeyFor(day.AddDays(1), "FPT").Should().NotBe(FlowFailureMarkStore.KeyFor(day, "FPT"));
        FlowCallBudgetStore.KeyFor(day).Should().Be("daily-flow:2026-11-30");
        FlowFailureMarkStore.KeyFor(day, "FPT").Should().NotBe(FlowCallBudgetStore.KeyFor(day));
        FlowFailureMarkStore.KeyFor(day, "FPT").Should().NotStartWith(FlowCallBudgetStore.KeyFor(day) + ":", "khoá ngân sách và khoá dấu lỗi không được lồng nhau");
    }
}
