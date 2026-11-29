using FluentAssertions;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Screener;
using InvestmentApp.Infrastructure.Repositories;
using InvestmentApp.Infrastructure.Services.Screener;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace InvestmentApp.Infrastructure.Tests.Services.Screener;

public class MarketScreenerServiceTests
{
    private sealed class FakeTime(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan by) => _now += by;
    }

    private sealed class FakeSource : IScreenerDataSource
    {
        public int UniverseCalls;
        public int HoseCalls;
        public Func<ScreenerUniverseFetch> Universe = () => Ok(100);
        public Func<HoseLists> Hose = () => new HoseLists(Array.Empty<HoseStatusEntry>(), Array.Empty<HoseDelisting>());
        public TimeSpan Delay = TimeSpan.Zero;

        public async Task<ScreenerUniverseFetch> FetchUniverseAsync(CancellationToken ct = default)
        {
            Interlocked.Increment(ref UniverseCalls);
            if (Delay > TimeSpan.Zero) await Task.Delay(Delay, ct);
            return Universe();
        }

        public Task<HoseLists> FetchHoseListsAsync(CancellationToken ct = default)
        {
            Interlocked.Increment(ref HoseCalls);
            return Task.FromResult(Hose());
        }
    }

    private sealed class FakeStore : IScreenerSnapshotStore
    {
        public PersistedUniverse? Universe;
        public PersistedHose? Hose;
        public int UniverseSaves, HoseSaves, UniverseReads;
        public bool ThrowOnRead, ThrowOnWrite;
        public Func<Exception> Failure = () => new InvalidOperationException("mongo lỗi");

        public Task<PersistedUniverse?> GetUniverseAsync(CancellationToken ct = default)
        {
            UniverseReads++;
            if (ThrowOnRead) throw Failure();
            return Task.FromResult(Universe);
        }

        public Task SaveUniverseAsync(PersistedUniverse universe, CancellationToken ct = default)
        {
            if (ThrowOnWrite) throw Failure();
            UniverseSaves++;
            Universe = universe;
            return Task.CompletedTask;
        }

        public Task<PersistedHose?> GetHoseAsync(CancellationToken ct = default)
        {
            if (ThrowOnRead) throw Failure();
            return Task.FromResult(Hose);
        }

        public Task SaveHoseAsync(PersistedHose hose, CancellationToken ct = default)
        {
            if (ThrowOnWrite) throw Failure();
            HoseSaves++;
            Hose = hose;
            return Task.CompletedTask;
        }
    }

    /// <summary>Giờ Việt Nam (UTC+7) thành thời điểm tuyệt đối.</summary>
    private static DateTimeOffset Vn(int y, int mo, int d, int h, int mi = 0, int sec = 0) => new(y, mo, d, h, mi, sec, TimeSpan.FromHours(7));

    // 2026-11-23 là thứ Hai.
    private static readonly DateTimeOffset Mon10 = Vn(2026, 11, 23, 10);
    private static readonly DateTimeOffset Fri1530 = Vn(2026, 11, 20, 15, 30);   // thứ Sáu trước thứ Hai 23/11

    private static (MarketScreenerService Sut, FakeSource Source, FakeTime Time, FakeStore Store, ScreenerStateStore State) BuildAt(
        DateTimeOffset start, Action<ScreenerOptions>? tweak = null)
    {
        var source = new FakeSource();
        var time = new FakeTime(start);
        var store = new FakeStore();
        var state = new ScreenerStateStore();
        var options = new ScreenerOptions { MinRows = 10 };
        tweak?.Invoke(options);
        var sut = new MarketScreenerService(source, state, store, time, Options.Create(options), NullLogger<MarketScreenerService>.Instance);
        return (sut, source, time, store, state);
    }

    private static ScreenerUniverseFetch Ok(int count, int invalid = 0, int rsOut = 0)
        => new(Enumerable.Range(0, count).Select(i => Row($"S{i:000}")).ToList(), count + invalid, invalid, rsOut);

    private static ScreenerRow Row(string symbol)
        => new(symbol, "HOSE", "8000", 2_000m, 20_000m, 1_000_000m, 20_000m, 10m, 1m, 15m, 5m, 100m, 60, 60, 60, 1m);

    /// <summary>Thứ Hai 10:00 giờ Việt Nam: đang trong phiên.</summary>
    private static readonly DateTimeOffset T0 = Vn(2026, 11, 23, 10);

    private static (MarketScreenerService Sut, FakeSource Source, FakeTime Time) Build(Action<ScreenerOptions>? tweak = null)
    {
        var r = BuildAt(T0, tweak);
        return (r.Sut, r.Source, r.Time);
    }

    // ---------------- Theo phiên (UTC+7): trong phiên TTL phút, sau đóng cửa một bản 15:30, đến 09:00 phiên sau

    [Fact]
    public async Task in_session_a_snapshot_is_fresh_at_59_minutes_and_refetched_at_61()
    {
        var (sut, source, time, _, _) = BuildAt(Mon10);

        await sut.GetSnapshotAsync();
        time.Advance(TimeSpan.FromMinutes(59));
        var inside = await sut.GetSnapshotAsync();
        source.UniverseCalls.Should().Be(1);
        inside.Stale.Should().BeFalse();

        time.Advance(TimeSpan.FromMinutes(2));
        var after = await sut.GetSnapshotAsync();
        source.UniverseCalls.Should().Be(2);
        after.AsOf.Should().Be(time.GetUtcNow());
    }

    [Fact]
    public async Task in_session_ttl_comes_from_config()
    {
        var (sut, source, time, _, _) = BuildAt(Mon10, o => o.InSessionTtlMinutes = 120);

        await sut.GetSnapshotAsync();
        time.Advance(TimeSpan.FromMinutes(119));
        await sut.GetSnapshotAsync();
        source.UniverseCalls.Should().Be(1);

        time.Advance(TimeSpan.FromMinutes(2));
        await sut.GetSnapshotAsync();
        source.UniverseCalls.Should().Be(2);
    }

    [Fact]
    public async Task a_snapshot_taken_before_the_close_is_refetched_once_after_15_30_then_kept_until_next_open()
    {
        var (sut, source, time, _, _) = BuildAt(Vn(2026, 11, 23, 14, 0));
        await sut.GetSnapshotAsync();                                  // 14:00
        source.UniverseCalls.Should().Be(1);

        time.Advance(TimeSpan.FromMinutes(100));                       // 15:40
        await sut.GetSnapshotAsync();
        source.UniverseCalls.Should().Be(2, "bản trong phiên không được coi là bản sau đóng cửa");

        time.Advance(TimeSpan.FromHours(5));                           // 20:40
        await sut.GetSnapshotAsync();
        time.Advance(TimeSpan.FromHours(11));                          // 07:40 hôm sau (thứ Ba, trước mở cửa)
        await sut.GetSnapshotAsync();
        source.UniverseCalls.Should().Be(2, "đến 09:00 phiên sau vẫn dùng bản sau đóng cửa");

        time.Advance(TimeSpan.FromMinutes(80));                        // 09:00 thứ Ba
        await sut.GetSnapshotAsync();
        source.UniverseCalls.Should().Be(3, "đúng 09:00 là phiên mới, bản hôm qua hết hạn");
    }

    [Fact]
    public async Task the_window_between_15_00_and_15_30_still_uses_the_in_session_ttl()
    {
        var (sut, source, time, _, _) = BuildAt(Vn(2026, 11, 23, 15, 10));
        await sut.GetSnapshotAsync();

        time.Advance(TimeSpan.FromMinutes(15));                        // 15:25, tuổi 15 phút
        await sut.GetSnapshotAsync();
        source.UniverseCalls.Should().Be(1);

        time.Advance(TimeSpan.FromMinutes(5));                         // 15:30: bản 15:10 chưa phải bản sau đóng cửa
        await sut.GetSnapshotAsync();
        source.UniverseCalls.Should().Be(2);

        time.Advance(TimeSpan.FromMinutes(10));                        // 15:40: bản 15:30 là bản sau đóng cửa
        await sut.GetSnapshotAsync();
        source.UniverseCalls.Should().Be(2);
    }

    [Fact]
    public async Task a_snapshot_at_exactly_15_30_counts_as_the_post_close_snapshot()
    {
        var (sut, source, time, _, _) = BuildAt(Vn(2026, 11, 23, 15, 30));
        await sut.GetSnapshotAsync();

        time.Advance(TimeSpan.FromHours(3));
        await sut.GetSnapshotAsync();

        source.UniverseCalls.Should().Be(1);
    }

    [Fact]
    public async Task a_snapshot_one_second_before_15_30_does_not_count_as_post_close()
    {
        var (sut, source, time, _, _) = BuildAt(Vn(2026, 11, 23, 15, 29, 59));
        await sut.GetSnapshotAsync();

        time.Advance(TimeSpan.FromMinutes(31));                        // 16:00:59
        await sut.GetSnapshotAsync();

        source.UniverseCalls.Should().Be(2);
    }

    [Fact]
    public async Task at_08_59_59_before_the_open_last_days_post_close_snapshot_is_still_fresh()
    {
        var (sut, source, time, store, _) = BuildAt(Vn(2026, 11, 24, 8, 59, 59));   // thứ Ba, trước mở cửa
        store.Universe = new PersistedUniverse(Ok(100).Rows, Vn(2026, 11, 23, 15, 31));

        await sut.GetSnapshotAsync();
        source.UniverseCalls.Should().Be(0);

        time.Advance(TimeSpan.FromSeconds(1));                         // 09:00:00
        await sut.GetSnapshotAsync();
        source.UniverseCalls.Should().Be(1, "từ 09:00 áp TTL trong phiên: bản hôm qua đã quá 60 phút");
    }

    [Fact]
    public async Task weekend_serves_fridays_post_close_snapshot_without_calling_the_source()
    {
        var friday = Vn(2026, 11, 27, 15, 30);
        var (sut, source, _, store, _) = BuildAt(Vn(2026, 11, 28, 11));              // thứ Bảy
        store.Universe = new PersistedUniverse(Ok(100).Rows, friday);

        var snapshot = await sut.GetSnapshotAsync();

        source.UniverseCalls.Should().Be(0);
        snapshot.Stale.Should().BeFalse();
        snapshot.AsOf.Should().Be(friday);
    }

    [Fact]
    public async Task pre_open_monday_serves_fridays_post_close_snapshot_without_calling_the_source()
    {
        var (sut, source, _, store, _) = BuildAt(Vn(2026, 11, 23, 7));               // thứ Hai 07:00
        store.Universe = new PersistedUniverse(Ok(100).Rows, Fri1530);

        await sut.GetSnapshotAsync();

        source.UniverseCalls.Should().Be(0);
    }

    [Fact]
    public async Task friday_15_20_snapshot_is_refetched_exactly_once_on_saturday_then_fresh()
    {
        var (sut, source, time, store, _) = BuildAt(Vn(2026, 11, 28, 9));
        store.Universe = new PersistedUniverse(Ok(100).Rows, Vn(2026, 11, 27, 15, 20));

        await sut.GetSnapshotAsync();
        source.UniverseCalls.Should().Be(1);

        time.Advance(TimeSpan.FromHours(30));                          // chủ nhật 15:00
        await sut.GetSnapshotAsync();
        source.UniverseCalls.Should().Be(1);
    }

    [Fact]
    public async Task cold_start_with_a_fresh_persisted_snapshot_makes_no_source_call()
    {
        var (sut, source, _, store, _) = BuildAt(Mon10.AddMinutes(20));
        store.Universe = new PersistedUniverse(Ok(100).Rows, Mon10);

        var snapshot = await sut.GetSnapshotAsync();

        source.UniverseCalls.Should().Be(0);
        snapshot.Rows.Should().HaveCount(100);
        snapshot.AsOf.Should().Be(Mon10);
    }

    [Fact]
    public async Task cold_start_hose_lists_come_from_the_persisted_copy_with_a_flat_ttl()
    {
        var (sut, source, time, store, _) = BuildAt(Mon10);
        store.Universe = new PersistedUniverse(Ok(100).Rows, Mon10);
        store.Hose = new PersistedHose(new HoseLists(Array.Empty<HoseStatusEntry>(), Array.Empty<HoseDelisting>()), Mon10.AddHours(-5));

        await sut.GetSnapshotAsync();
        source.HoseCalls.Should().Be(0, "5 giờ < 6 giờ TTL phẳng");

        time.Advance(TimeSpan.FromHours(2));
        await sut.GetSnapshotAsync();
        source.HoseCalls.Should().Be(1);
        store.HoseSaves.Should().Be(1);
    }

    [Fact]
    public async Task cold_start_with_an_old_persisted_snapshot_refetches_and_persists_the_new_one()
    {
        var (sut, source, _, store, _) = BuildAt(Mon10);
        store.Universe = new PersistedUniverse(Ok(100).Rows, Fri1530);

        var snapshot = await sut.GetSnapshotAsync();

        source.UniverseCalls.Should().Be(1);
        store.UniverseSaves.Should().Be(1);
        store.Universe!.AsOf.Should().Be(Mon10);
        snapshot.AsOf.Should().Be(Mon10);
    }

    [Fact]
    public async Task a_passing_fetch_is_persisted()
    {
        var (sut, _, _, store, _) = BuildAt(Mon10);

        await sut.GetSnapshotAsync();

        store.UniverseSaves.Should().Be(1);
        store.Universe!.Rows.Should().HaveCount(100);
        store.HoseSaves.Should().Be(1);
    }

    [Fact]
    public async Task a_fetch_that_fails_validation_is_not_persisted()
    {
        var (sut, source, time, store, _) = BuildAt(Mon10);
        await sut.GetSnapshotAsync();
        store.UniverseSaves.Should().Be(1);
        time.Advance(TimeSpan.FromMinutes(61));
        source.Universe = () => Ok(100, rsOut: 1);

        await sut.GetSnapshotAsync();

        store.UniverseSaves.Should().Be(1, "bản không đạt kiểm tra không được ghi xuống Mongo");
        store.Universe!.AsOf.Should().Be(Mon10);
    }

    [Fact]
    public async Task a_tiny_first_fetch_is_not_persisted()
    {
        var (sut, source, _, store, _) = BuildAt(Mon10, o => o.MinRows = 300);
        source.Universe = () => Ok(100);

        await sut.GetSnapshotAsync();

        store.UniverseSaves.Should().Be(0);
    }

    [Fact]
    public async Task cold_start_validates_against_the_persisted_last_good_not_against_nothing()
    {
        var (sut, source, _, store, _) = BuildAt(Mon10, o => o.MinRows = 300);
        store.Universe = new PersistedUniverse(Ok(1800).Rows, Fri1530);
        source.Universe = () => Ok(900);      // ≥ MinRows nhưng lệch −50% so với bản tốt đã lưu

        var snapshot = await sut.GetSnapshotAsync();

        store.UniverseSaves.Should().Be(0);
        snapshot.Rows.Should().HaveCount(1800, "bản 900 dòng bị từ chối, vẫn phục vụ bản đã lưu");
        snapshot.Stale.Should().BeTrue();
    }

    [Fact]
    public async Task mongo_failing_on_read_and_write_still_serves_from_the_source()
    {
        var (sut, source, _, store, _) = BuildAt(Mon10);
        store.ThrowOnRead = true;
        store.ThrowOnWrite = true;

        var snapshot = await sut.GetSnapshotAsync();

        snapshot.Rows.Should().HaveCount(100);
        snapshot.UnavailableReason.Should().BeNull();
        snapshot.Hose.Should().NotBeNull();
        source.UniverseCalls.Should().Be(1);
    }

    [Fact]
    public async Task mongo_is_read_once_per_instance_not_on_every_request()
    {
        var (sut, _, _, store, _) = BuildAt(Mon10);
        store.ThrowOnRead = true;

        await sut.GetSnapshotAsync();
        await sut.GetSnapshotAsync();

        store.UniverseReads.Should().Be(1);
    }

    [Fact]
    public async Task monday_refresh_failing_serves_fridays_snapshot_stale_with_a_note()
    {
        var (sut, source, _, store, _) = BuildAt(Mon10);
        store.Universe = new PersistedUniverse(Ok(100).Rows, Fri1530);
        source.Universe = () => throw new HttpRequestException("chặn");

        var snapshot = await sut.GetSnapshotAsync();

        snapshot.Stale.Should().BeTrue();
        snapshot.Rows.Should().HaveCount(100);
        snapshot.AsOf.Should().Be(Fri1530);
        snapshot.Notes.Should().NotBeEmpty();
        snapshot.UnavailableReason.Should().BeNull();
    }

    [Fact]
    public async Task tuesday_refresh_failing_with_only_fridays_snapshot_is_unavailable()
    {
        var (sut, source, _, store, _) = BuildAt(Vn(2026, 11, 24, 10));
        store.Universe = new PersistedUniverse(Ok(100).Rows, Fri1530);
        source.Universe = () => throw new HttpRequestException("chặn");

        var snapshot = await sut.GetSnapshotAsync();

        snapshot.Rows.Should().BeEmpty();
        snapshot.UnavailableReason.Should().Be("Dữ liệu sàng lọc quá cũ");
    }

    [Fact]
    public void stale_limit_is_the_wider_of_48h_and_the_previous_trading_days_open()
    {
        var o = new ScreenerOptions();
        // Thứ Hai 10:00: ngày giao dịch trước là thứ Sáu → 09:00 thứ Sáu (73 giờ) rộng hơn 48 giờ.
        ScreenerSession.StaleCutoff(Mon10, o).Should().Be(Vn(2026, 11, 20, 9));
        // Thứ Ba 10:00: 09:00 thứ Hai (25 giờ) hẹp hơn 48 giờ → 48 giờ.
        ScreenerSession.StaleCutoff(Vn(2026, 11, 24, 10), o).Should().Be(Vn(2026, 11, 22, 10));
        // Thứ Bảy 11:00: ngày giao dịch trước là thứ Sáu 09:00 (26 giờ) → 48 giờ.
        ScreenerSession.StaleCutoff(Vn(2026, 11, 28, 11), o).Should().Be(Vn(2026, 11, 26, 11));
    }

    [Fact]
    public void the_snapshot_document_fits_well_under_4mb_for_a_realistic_universe()
    {
        var rows = Enumerable.Range(0, 2000).Select(i => new ScreenerRow(
            $"SYM{i:0000}", "HOSE", "8000", 12_345.67m, 123_456m, 1_234_567.89m, 123_456.78m, 12.34m, 1.23m, 15.5m, 5.5m, 1_234.56m, 60, 60, 60, 1.1m)).ToList();

        var doc = ScreenerSnapshotStore.ToDocument(new PersistedUniverse(rows, Mon10));
        var size = MongoDB.Bson.BsonExtensionMethods.ToBson(doc).Length;

        size.Should().BeLessThan(4 * 1024 * 1024);
    }

    [Fact]
    public void the_document_round_trips_every_field_and_the_instant()
    {
        var row = new ScreenerRow("FPT", "HOSE", "8000", 1.5m, 2.5m, 3.5m, 4.5m, 5.5m, 6.5m, 7.5m, 8.5m, 9.5m, 1, 2, 3, 0.5m);
        var nulls = new ScreenerRow("XYZ", "UPCOM", null, 1m, 2m, null, null, null, null, null, null, null, null, null, null, null);

        var back = ScreenerSnapshotStore.ToUniverse(ScreenerSnapshotStore.ToDocument(new PersistedUniverse(new[] { row, nulls }, Mon10)));

        back.Rows.Should().Equal(row, nulls);
        back.AsOf.Should().Be(Mon10);
    }

    [Fact]
    public void the_hose_document_round_trips_lists()
    {
        var lists = new HoseLists(
            new[] { new HoseStatusEntry("AAA", "CK thuộc diện bị cảnh báo", "lý do", new DateTime(2026, 11, 1)), new HoseStatusEntry("BBB", "x", "y", null) },
            new[] { new HoseDelisting("CCC", new DateTime(2026, 12, 1)), new HoseDelisting("DDD", null) });

        var back = ScreenerSnapshotStore.ToHose(ScreenerSnapshotStore.ToDocument(new PersistedHose(lists, Mon10)));

        back.Lists.Statuses.Should().Equal(lists.Statuses);
        back.Lists.Delistings.Should().Equal(lists.Delistings);
        back.AsOf.Should().Be(Mon10);
    }

    public static IEnumerable<object[]> MongoFailures() => new[]
    {
        new object[] { (Func<Exception>)(() => new InvalidOperationException("x")) },
        new object[] { (Func<Exception>)(() => new MongoDB.Driver.MongoException("x")) },
        new object[] { (Func<Exception>)(() => new TimeoutException("x")) },
    };

    [Theory]
    [MemberData(nameof(MongoFailures))]
    public async Task any_mongo_failure_on_read_and_write_still_serves_from_the_source(Func<Exception> failure)
    {
        var (sut, source, _, store, _) = BuildAt(Mon10);
        store.ThrowOnRead = true;
        store.ThrowOnWrite = true;
        store.Failure = failure;

        var snapshot = await sut.GetSnapshotAsync();

        snapshot.Rows.Should().HaveCount(100);
        snapshot.UnavailableReason.Should().BeNull();
        snapshot.Hose.Should().NotBeNull();
        source.UniverseCalls.Should().Be(1);
    }

    [Fact]
    public async Task in_session_ttl_boundary_exactly_60_minutes_is_stale_59m59s_is_fresh()
    {
        var (sut, source, time, _, _) = BuildAt(Mon10);
        await sut.GetSnapshotAsync();

        time.Advance(TimeSpan.FromSeconds(3599));
        await sut.GetSnapshotAsync();
        source.UniverseCalls.Should().Be(1);

        time.Advance(TimeSpan.FromSeconds(1));      // đúng 60 phút
        await sut.GetSnapshotAsync();
        source.UniverseCalls.Should().Be(2);
    }

    [Fact]
    public void defaults_are_60_minutes_in_session_and_a_15_30_close_snapshot()
    {
        var o = new ScreenerOptions();
        o.InSessionTtlMinutes.Should().Be(60);
        o.CloseSnapshotTime.Should().Be(new TimeOnly(15, 30));
        o.MaxStaleHours.Should().Be(48);
    }

    [Theory]
    [InlineData(0, true)]     // đúng cận: còn phục vụ
    [InlineData(-1, false)]   // sớm hơn cận một giây: không
    public async Task stale_cutoff_boundary_after_a_weekend_is_fridays_open(int secondsFromCutoff, bool served)
    {
        var cutoff = Vn(2026, 11, 20, 9);     // thứ Hai 23/11 10:00: cận = 09:00 thứ Sáu
        var (sut, source, _, store, _) = BuildAt(Mon10);
        store.Universe = new PersistedUniverse(Ok(100).Rows, cutoff.AddSeconds(secondsFromCutoff));
        source.Universe = () => throw new HttpRequestException("chặn");

        var snapshot = await sut.GetSnapshotAsync();

        (snapshot.Rows.Count > 0).Should().Be(served);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(-1, false)]
    public async Task stale_cutoff_boundary_midweek_is_48_hours(int secondsFromCutoff, bool served)
    {
        var now = Vn(2026, 11, 24, 10);       // thứ Ba: cận ngày giao dịch trước (thứ Hai 09:00) hẹp hơn, nên 48 giờ
        var (sut, source, _, store, _) = BuildAt(now);
        store.Universe = new PersistedUniverse(Ok(100).Rows, now.AddHours(-48).AddSeconds(secondsFromCutoff));
        source.Universe = () => throw new HttpRequestException("chặn");

        var snapshot = await sut.GetSnapshotAsync();

        (snapshot.Rows.Count > 0).Should().Be(served);
    }

    [Fact]
    public void the_document_is_stored_with_decimals_as_decimal128_and_survives_a_bson_round_trip()
    {
        var row = new ScreenerRow("FPT", "HOSE", "8000", 12_345.67m, 123_456m, 1_234_567.89m, 123_456.78m, 12.34m, 1.23m, 15.5m, 5.5m, 1_234.56m, 60, 61, 62, 1.1m);
        var doc = ScreenerSnapshotStore.ToDocument(new PersistedUniverse(new[] { row }, Mon10));

        var bson = MongoDB.Bson.BsonExtensionMethods.ToBsonDocument(doc);
        var r = bson["Rows"].AsBsonArray[0].AsBsonDocument;
        foreach (var name in new[] { "MarketCapBn", "PriceVnd", "AvgVolume10", "Price10Vnd", "Pe4Q", "Pb4Q", "Roe", "Roa", "ProfitAfterTaxBn", "Beta" })
            r[name].BsonType.Should().Be(MongoDB.Bson.BsonType.Decimal128, name);
        bson["AsOf"].BsonType.Should().Be(MongoDB.Bson.BsonType.DateTime);

        var back = MongoDB.Bson.Serialization.BsonSerializer.Deserialize<ScreenerSnapshotDocument>(bson);
        ScreenerSnapshotStore.ToUniverse(back).Rows.Should().Equal(row);
    }

    [Fact]
    public void null_decimals_stay_null_through_bson()
    {
        var row = new ScreenerRow("XYZ", "UPCOM", null, 1m, 2m, null, null, null, null, null, null, null, null, null, null, null);
        var bson = MongoDB.Bson.BsonExtensionMethods.ToBsonDocument(ScreenerSnapshotStore.ToDocument(new PersistedUniverse(new[] { row }, Mon10)));

        var back = MongoDB.Bson.Serialization.BsonSerializer.Deserialize<ScreenerSnapshotDocument>(bson);

        ScreenerSnapshotStore.ToUniverse(back).Rows.Should().Equal(row);
    }

    [Fact]
    public async Task concurrent_requests_share_one_refresh_single_flight()
    {
        var (sut, source, _) = Build();
        source.Delay = TimeSpan.FromMilliseconds(150);

        var snapshots = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => sut.GetSnapshotAsync()));

        source.UniverseCalls.Should().Be(1);
        source.HoseCalls.Should().Be(1);
        snapshots.Should().OnlyContain(s => s.Rows.Count == 100);
    }

    [Fact]
    public async Task page_failure_fails_whole_refresh_serves_last_good_stale()
    {
        var (sut, source, time) = Build();
        var good = await sut.GetSnapshotAsync();
        time.Advance(TimeSpan.FromMinutes(61));
        source.Universe = () => throw new HttpRequestException("trang 3 lỗi");

        var snapshot = await sut.GetSnapshotAsync();

        snapshot.Stale.Should().BeTrue();
        snapshot.AsOf.Should().Be(good.AsOf, "AsOf là thời điểm của bản tốt, không phải bây giờ");
        snapshot.Rows.Should().HaveCount(100, "không bao giờ trả một phần của lần lấy dở");
        snapshot.UnavailableReason.Should().BeNull();
    }

    [Fact]
    public async Task no_partial_universe_silently()
    {
        var (sut, source, time) = Build();
        await sut.GetSnapshotAsync();
        time.Advance(TimeSpan.FromMinutes(61));
        var calls = 0;
        source.Universe = () => { calls++; throw new FormatException("trang 2 hỏng"); };

        var snapshot = await sut.GetSnapshotAsync();

        calls.Should().Be(1);
        snapshot.Rows.Select(r => r.Symbol).Should().BeEquivalentTo(Enumerable.Range(0, 100).Select(i => $"S{i:000}"));
    }

    [Fact]
    public async Task sanity_check_failure_marks_unverified()
    {
        var (sut, source, time) = Build();
        await sut.GetSnapshotAsync();
        time.Advance(TimeSpan.FromMinutes(61));
        source.Universe = () => Ok(60);   // −40% số dòng: ngoài ±20% so với lần tốt gần nhất

        var snapshot = await sut.GetSnapshotAsync();

        snapshot.Stale.Should().BeTrue();
        snapshot.Rows.Should().HaveCount(100, "bản không đạt kiểm tra không được nhận");
        snapshot.Notes.Should().Contain(n => n.Contains("không đạt kiểm tra"));
    }

    [Theory]
    [InlineData(81, true)]
    [InlineData(80, true)]    // đúng −20%: còn nằm trong ngưỡng
    [InlineData(79, false)]
    [InlineData(120, true)]   // đúng +20%
    [InlineData(121, false)]
    public async Task row_count_must_stay_within_20_percent_of_the_last_good_run(int next, bool accepted)
    {
        var (sut, source, time) = Build();
        await sut.GetSnapshotAsync();
        time.Advance(TimeSpan.FromMinutes(61));
        source.Universe = () => Ok(next);

        var snapshot = await sut.GetSnapshotAsync();

        snapshot.Rows.Count.Should().Be(accepted ? next : 100);
        snapshot.Stale.Should().Be(!accepted);
    }

    [Fact]
    public async Task an_rs_value_outside_1_to_99_rejects_the_whole_refresh()
    {
        var (sut, source, time) = Build();
        await sut.GetSnapshotAsync();
        time.Advance(TimeSpan.FromMinutes(61));
        source.Universe = () => Ok(100, rsOut: 1);

        var snapshot = await sut.GetSnapshotAsync();

        snapshot.Stale.Should().BeTrue();
        snapshot.Notes.Should().Contain(n => n.Contains("không đạt kiểm tra"));
    }

    [Fact]
    public async Task too_many_unusable_rows_rejects_the_refresh()
    {
        var (sut, source, time) = Build();
        await sut.GetSnapshotAsync();
        time.Advance(TimeSpan.FromMinutes(61));
        source.Universe = () => Ok(100, invalid: 30);   // 30/130 > 10%

        (await sut.GetSnapshotAsync()).Stale.Should().BeTrue();
    }

    [Fact]
    public async Task the_first_load_has_no_last_good_so_a_tiny_universe_is_rejected_and_reported_unavailable()
    {
        var (sut, source, _) = Build(o => o.MinRows = 300);
        source.Universe = () => Ok(100);

        var snapshot = await sut.GetSnapshotAsync();

        snapshot.Rows.Should().BeEmpty();
        snapshot.UnavailableReason.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task stale_older_than_48h_returns_no_result()
    {
        var (sut, source, time) = Build();
        await sut.GetSnapshotAsync();
        source.Universe = () => throw new HttpRequestException("chặn");

        time.Advance(TimeSpan.FromHours(47));
        (await sut.GetSnapshotAsync()).Rows.Should().HaveCount(100, "47 giờ vẫn trong giới hạn, đánh dấu cũ");

        time.Advance(TimeSpan.FromHours(2));   // 49 giờ
        var snapshot = await sut.GetSnapshotAsync();

        snapshot.Rows.Should().BeEmpty();
        snapshot.UnavailableReason.Should().Be("Dữ liệu sàng lọc quá cũ");
    }

    [Fact]
    public async Task the_first_load_failing_reports_unavailable_not_an_exception()
    {
        var (sut, source, _) = Build();
        source.Universe = () => throw new HttpRequestException("lỗi");

        var snapshot = await sut.GetSnapshotAsync();

        snapshot.Rows.Should().BeEmpty();
        snapshot.UnavailableReason.Should().Contain("Không lấy được");
    }

    [Fact]
    public async Task after_a_failure_the_source_is_not_hammered_for_the_backoff_window()
    {
        var (sut, source, time) = Build();
        source.Universe = () => throw new HttpRequestException("lỗi");

        await sut.GetSnapshotAsync();
        time.Advance(TimeSpan.FromMinutes(4));
        await sut.GetSnapshotAsync();
        source.UniverseCalls.Should().Be(1);

        time.Advance(TimeSpan.FromMinutes(2));
        await sut.GetSnapshotAsync();
        source.UniverseCalls.Should().Be(2);
    }

    // ---------------- Danh sách HOSE: bộ đệm riêng, lỗi thì đóng (không coi là sạch)

    [Fact]
    public async Task hose_lists_are_cached_separately_and_returned_with_the_snapshot()
    {
        var (sut, source, _) = Build();
        source.Hose = () => new HoseLists(new[] { new HoseStatusEntry("S001", "CK thuộc diện bị cảnh báo", "x", null) }, Array.Empty<HoseDelisting>());

        var snapshot = await sut.GetSnapshotAsync();

        snapshot.Hose.Should().NotBeNull();
        snapshot.Hose!.Statuses.Should().ContainSingle();
        snapshot.HoseAsOf.Should().Be(T0);
        snapshot.HoseStale.Should().BeFalse();
    }

    [Fact]
    public async Task hose_lists_failure_with_no_last_good_leaves_hose_null_without_failing_the_universe()
    {
        var (sut, source, _) = Build();
        source.Hose = () => throw new HttpRequestException("HOSE chặn");

        var snapshot = await sut.GetSnapshotAsync();

        snapshot.Hose.Should().BeNull("null nghĩa là chưa kiểm được, không phải rỗng");
        snapshot.Rows.Should().HaveCount(100);
        snapshot.UnavailableReason.Should().BeNull();
    }

    [Fact]
    public async Task after_a_hose_failure_the_hose_source_is_not_hammered_for_the_backoff_window()
    {
        var (sut, source, time) = Build();
        source.Hose = () => throw new HttpRequestException("HOSE chặn");

        await sut.GetSnapshotAsync();
        time.Advance(TimeSpan.FromMinutes(4));
        await sut.GetSnapshotAsync();
        source.HoseCalls.Should().Be(1, "trong 5 phút sau lỗi không gọi lại ~16 yêu cầu HOSE");

        time.Advance(TimeSpan.FromMinutes(2));
        await sut.GetSnapshotAsync();
        source.HoseCalls.Should().Be(2);
    }

    [Fact]
    public async Task hose_lists_failure_serves_the_last_good_marked_stale_until_48h()
    {
        var (sut, source, time) = Build();
        await sut.GetSnapshotAsync();
        source.Hose = () => throw new HttpRequestException("HOSE chặn");

        time.Advance(TimeSpan.FromHours(7));
        var stale = await sut.GetSnapshotAsync();
        stale.Hose.Should().NotBeNull();
        stale.HoseStale.Should().BeTrue();

        time.Advance(TimeSpan.FromHours(43));   // 50 giờ kể từ lần tốt
        (await sut.GetSnapshotAsync()).Hose.Should().BeNull("quá 48 giờ thì không còn tin danh sách cũ: đóng");
    }

    [Fact]
    public async Task universe_failure_does_not_touch_the_hose_cache()
    {
        var (sut, source, time) = Build();
        await sut.GetSnapshotAsync();
        time.Advance(TimeSpan.FromHours(7));
        source.Universe = () => throw new HttpRequestException("lỗi");

        await sut.GetSnapshotAsync();

        source.HoseCalls.Should().Be(2, "HOSE có TTL riêng và vẫn làm mới được khi universe lỗi");
    }

    // ---------------- Ngưỡng không phải một phần của khoá lấy

    [Fact]
    public async Task thresholds_do_not_change_fetch_key()
    {
        var (sut, source, _) = Build();
        var service = (IMarketScreenerService)sut;

        foreach (var minRoe in new[] { 5m, 10m, 12m, 20m })
        foreach (var upcom in new[] { false, true })
        {
            var snap = await service.GetSnapshotAsync();
            ScreenerRules.Evaluate(snap, new ScreenerCriteria { MinRoe = minRoe, IncludeUpcom = upcom }.Clamped());
        }

        source.UniverseCalls.Should().Be(1, "nguồn chỉ được gọi một lần cho mọi tổ hợp ngưỡng");
        source.HoseCalls.Should().Be(1);
    }
}
