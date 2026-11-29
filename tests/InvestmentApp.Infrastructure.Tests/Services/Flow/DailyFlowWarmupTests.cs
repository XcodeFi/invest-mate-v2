using FluentAssertions;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Domain.Constants;
using InvestmentApp.Infrastructure.Services.Flow;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace InvestmentApp.Infrastructure.Tests.Services.Flow;

public class DailyFlowWarmupTests
{
    private sealed class FakeTime(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan by) => _now += by;
    }

    private static DateTimeOffset Vn(int y, int mo, int d, int h, int mi = 0) => new(y, mo, d, h, mi, 0, TimeSpan.FromHours(7));

    /// <summary>Nguồn giả: mỗi nguồn có `Total` ngày kết thúc ở LastDay, trang theo chỉ số; đếm từng GET.</summary>
    private sealed class FakeSource : IDailyFlowSource
    {
        public int Total = 246;
        public DateTime LastDay = new(2026, 11, 27);
        public List<(string Endpoint, string Symbol, int Page, int Size)> Gets = new();
        public Func<Exception?>? Fail;
        public bool IsConfigured { get; set; } = true;
        public string? FailEndpoint;

        private IEnumerable<DateTime> Page(int page, int size)
            => Enumerable.Range((page - 1) * size, size).Where(i => i < Total).Select(i => LastDay.AddDays(-i));

        public Task<FlowPage<ForeignFlowRow>> GetForeignPageAsync(string symbol, int pageIndex, int pageSize, CancellationToken ct = default)
        {
            Record("foreign", symbol, pageIndex, pageSize);
            return Task.FromResult(new FlowPage<ForeignFlowRow>(
                Page(pageIndex, pageSize).Select(d => new ForeignFlowRow(d, 10, 1000, 5, 400, 5, 600, null, 24.5m)).ToList(), Total));
        }

        public Task<FlowPage<ProprietaryFlowRow>> GetProprietaryPageAsync(string symbol, int pageIndex, int pageSize, CancellationToken ct = default)
        {
            Record("prop", symbol, pageIndex, pageSize);
            return Task.FromResult(new FlowPage<ProprietaryFlowRow>(
                Page(pageIndex, pageSize).Select(d => new ProprietaryFlowRow(d, 3, 2, 300, 200)).ToList(), Total));
        }

        public Task<FlowPage<MarketDayRow>> GetMarketDayPageAsync(string symbol, int pageIndex, int pageSize, CancellationToken ct = default)
        {
            Record("market", symbol, pageIndex, pageSize);
            return Task.FromResult(new FlowPage<MarketDayRow>(
                Page(pageIndex, pageSize).Select(d => new MarketDayRow(d, 100, 5000, 7, 700)).ToList(), Total));
        }

        private void Record(string ep, string symbol, int page, int size)
        {
            Gets.Add((ep, symbol, page, size));
            var ex = FailEndpoint == null || FailEndpoint == ep ? Fail?.Invoke() : null;
            if (ex != null) throw ex;
        }
    }

    private sealed class FakeStore : IDailyFlowStore
    {
        public Dictionary<string, DailyFlowSeries> Data = new();
        public int Reads;
        public Task<DailyFlowSeries?> GetAsync(string symbol, CancellationToken ct = default) { Reads++; return Task.FromResult(Data.GetValueOrDefault(symbol)); }
        public Task SaveAsync(DailyFlowSeries series, CancellationToken ct = default) { Data[series.Symbol] = series; return Task.CompletedTask; }
        public Task<IReadOnlyDictionary<string, DateTime>> GetRefreshedAtAsync(IReadOnlyCollection<string> symbols, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyDictionary<string, DateTime>>(Data.Where(kv => symbols.Contains(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value.RefreshedAtUtc));
    }

    private sealed class FakeBudget(int cap) : IFlowCallBudget
    {
        public int Used;
        public Task<bool> TryConsumeAsync(DateTime vnDay, int dailyCap, CancellationToken ct = default)
        {
            if (Used >= Math.Min(cap, dailyCap)) return Task.FromResult(false);
            Used++;
            return Task.FromResult(true);
        }
    }

    private sealed class FakeTracked(params string[] symbols) : IFlowTrackedSymbols
    {
        public int? RequestedMax;
        public Task<IReadOnlyList<string>> GetAsync(int max, CancellationToken ct = default) { RequestedMax = max; return Task.FromResult<IReadOnlyList<string>>(symbols); }
    }

    private static (DailyFlowWarmup Sut, FakeSource Source, FakeStore Store, FakeBudget Budget, FakeTime Time, FakeTracked Tracked) Build(
        DateTimeOffset now, string[] symbols, int budgetCap = 1000, Action<DailyFlowOptions>? tweak = null)
    {
        var source = new FakeSource();
        var store = new FakeStore();
        var budget = new FakeBudget(budgetCap);
        var time = new FakeTime(now);
        var tracked = new FakeTracked(symbols);
        var options = new DailyFlowOptions();
        tweak?.Invoke(options);
        var sut = new DailyFlowWarmup(source, store, budget, tracked, time, Options.Create(options), NullLogger<DailyFlowWarmup>.Instance);
        return (sut, source, store, budget, time, tracked);
    }

    private static readonly DateTimeOffset Mon1600 = Vn(2026, 11, 30, 16);   // thứ Hai 16:00, sau 15:30

    [Fact]
    public async Task before_15_30_on_a_trading_day_nothing_is_called()
    {
        var (sut, source, _, budget, _, _) = Build(Vn(2026, 11, 30, 15, 29), new[] { "FPT" });

        var outcome = await sut.RunAsync();

        outcome.Note.Should().Be("before-close");
        source.Gets.Should().BeEmpty();
        budget.Used.Should().Be(0);
    }

    [Fact]
    public async Task exactly_at_15_30_the_run_starts()
    {
        var (sut, source, _, _, _, _) = Build(Vn(2026, 11, 30, 15, 30), new[] { "FPT" });

        await sut.RunAsync();

        source.Gets.Should().NotBeEmpty();
    }

    [Fact]
    public async Task a_weekend_is_allowed_to_backfill_a_missing_symbol()
    {
        var (sut, source, _, _, _, _) = Build(Vn(2026, 11, 28, 10), new[] { "FPT" });

        await sut.RunAsync();

        source.Gets.Should().NotBeEmpty();
    }

    [Fact]
    public async Task backfill_takes_at_most_two_pages_per_endpoint_and_no_more_than_six_gets_per_symbol()
    {
        var (sut, source, store, _, _, _) = Build(Mon1600, new[] { "FPT" });

        var outcome = await sut.RunAsync();

        source.Gets.Should().HaveCount(6);
        source.Gets.Select(g => g.Page).Should().OnlyContain(p => p <= 2);
        source.Gets.Should().OnlyContain(g => g.Size == 150);
        outcome.Calls.Should().Be(6);
        store.Data["FPT"].Bars.Should().HaveCount(246);
        store.Data["FPT"].DataAsOf.Should().Be(new DateTime(2026, 11, 27));
    }

    [Fact]
    public async Task backfill_with_a_short_history_needs_only_one_page_per_endpoint()
    {
        var (sut, source, _, _, _, _) = Build(Mon1600, new[] { "NEW" });
        source.Total = 40;

        await sut.RunAsync();

        source.Gets.Should().HaveCount(3);
    }

    [Fact]
    public async Task start_date_is_never_a_parameter_so_no_digging_deeper_is_possible()
    {
        // Giao diện nguồn không có StartDate: khoá bằng phản chiếu để thêm tham số này là phải sửa test (và nghĩ lại).
        foreach (var m in typeof(IDailyFlowSource).GetMethods().Where(x => !x.IsSpecialName))
            m.GetParameters().Select(p => p.Name).Should().BeEquivalentTo(new[] { "symbol", "pageIndex", "pageSize", "ct" });
        CafefDailyFlowSource.BuildPath("GDKhoiNgoai", "FPT", 1, 3).Should().Be(
            "du-lieu/ajax/pagenew/datahistory/GDKhoiNgoai.ashx?Symbol=FPT&StartDate=&EndDate=&PageIndex=1&PageSize=3");
        await Task.CompletedTask;
    }

    [Fact]
    public async Task a_stored_symbol_refreshes_with_one_small_page_per_endpoint_three_gets()
    {
        var (sut, source, store, _, _, _) = Build(Mon1600, new[] { "FPT" });
        var existing = Enumerable.Range(0, 246).Select(i => new DailyFlowBar { Date = new DateTime(2026, 11, 26).AddDays(-i), ForeignNetVal = 1m }).ToList();
        store.Data["FPT"] = new DailyFlowSeries("FPT", Vn(2026, 11, 27, 16).UtcDateTime, existing);

        await sut.RunAsync();

        source.Gets.Should().HaveCount(3, "30 ngày gần nhất chạm tới ngày đã lưu nên không cần trang hai");
        source.Gets.Should().OnlyContain(g => g.Size == 30 && g.Page == 1);
        store.Data["FPT"].DataAsOf.Should().Be(new DateTime(2026, 11, 27));
    }

    [Fact]
    public async Task a_gap_longer_than_one_page_fetches_a_second_page_but_never_more()
    {
        var (sut, source, store, _, _, _) = Build(Mon1600, new[] { "FPT" });
        store.Data["FPT"] = new DailyFlowSeries("FPT", Vn(2026, 11, 20, 16).UtcDateTime,
            new[] { new DailyFlowBar { Date = new DateTime(2026, 6, 1), ForeignNetVal = 1m } });

        await sut.RunAsync();

        source.Gets.Should().HaveCount(6);
        source.Gets.Max(g => g.Page).Should().Be(2);
    }

    [Fact]
    public async Task a_symbol_refreshed_since_the_last_close_is_not_called_again()
    {
        var (sut, source, _, _, time, _) = Build(Mon1600, new[] { "FPT" });
        await sut.RunAsync();
        source.Gets.Clear();

        time.Advance(TimeSpan.FromHours(1));
        var outcome = await sut.RunAsync();

        source.Gets.Should().BeEmpty();
        outcome.Note.Should().Be("all-fresh");
    }

    [Theory]
    [InlineData(0, 0)]      // làm mới đúng 15:30:00: còn mới, không gọi
    [InlineData(-1, 3)]     // sớm hơn một giây: chưa tính là sau đóng cửa, làm mới lại
    public async Task refresh_threshold_is_exactly_the_last_15_30(int secondsFromClose, int expectedGets)
    {
        var (sut, source, store, _, _, _) = Build(Mon1600, new[] { "FPT" });
        store.Data["FPT"] = new DailyFlowSeries("FPT", Vn(2026, 11, 30, 15, 30).UtcDateTime.AddSeconds(secondsFromClose),
            new[] { new DailyFlowBar { Date = new DateTime(2026, 11, 27) } });

        await sut.RunAsync();

        source.Gets.Should().HaveCount(expectedGets);
    }

    [Fact]
    public async Task the_next_trading_day_after_close_refreshes_once_again()
    {
        var (sut, source, _, _, time, _) = Build(Mon1600, new[] { "FPT" });
        await sut.RunAsync();
        source.Gets.Clear();

        time.Advance(TimeSpan.FromHours(24));        // thứ Ba 16:00
        await sut.RunAsync();
        source.Gets.Should().HaveCount(3);

        source.Gets.Clear();
        await sut.RunAsync();
        source.Gets.Should().BeEmpty();
    }

    [Fact]
    public async Task over_the_weekend_a_friday_evening_refresh_is_still_fresh()
    {
        var (sut, source, _, _, time, _) = Build(Vn(2026, 11, 27, 16), new[] { "FPT" });
        await sut.RunAsync();
        source.Gets.Clear();

        time.Advance(TimeSpan.FromHours(40));        // thứ Bảy → Chủ nhật tối
        await sut.RunAsync();

        source.Gets.Should().BeEmpty();
    }

    [Fact]
    public async Task the_global_daily_cap_stops_the_run_and_saves_no_half_finished_symbol()
    {
        var (sut, source, store, budget, _, _) = Build(Mon1600, new[] { "AAA", "BBB", "CCC" }, budgetCap: 8);

        var outcome = await sut.RunAsync();

        budget.Used.Should().Be(8);
        source.Gets.Should().HaveCount(8);
        outcome.Note.Should().Be("budget-exhausted");
        store.Data.Keys.Should().BeEquivalentTo(new[] { "AAA" }, "A dùng 6, B dừng giữa chừng ở lượt thứ 9 nên không ghi B");
    }

    [Fact]
    public async Task the_options_cap_is_passed_to_the_budget()
    {
        var (sut, source, _, _, _, _) = Build(Mon1600, new[] { "AAA", "BBB" }, tweak: o => o.DailyCallCap = 6);

        await sut.RunAsync();

        source.Gets.Should().HaveCount(6, "đúng 6 GET theo trần cấu hình rồi dừng");
    }

    [Fact]
    public async Task symbols_per_run_limits_a_single_run()
    {
        var (sut, _, store, _, _, _) = Build(Mon1600, Enumerable.Range(0, 20).Select(i => $"S{i:00}").ToArray(), tweak: o => o.SymbolsPerRun = 3);

        await sut.RunAsync();

        store.Data.Should().HaveCount(3);
    }

    [Fact]
    public async Task symbols_without_a_stored_series_go_first_then_the_oldest()
    {
        var (sut, _, store, _, _, _) = Build(Mon1600, new[] { "OLD", "NEW", "OLDER" }, tweak: o => o.SymbolsPerRun = 2);
        store.Data["OLD"] = new DailyFlowSeries("OLD", Vn(2026, 11, 26, 16).UtcDateTime, Array.Empty<DailyFlowBar>());
        store.Data["OLDER"] = new DailyFlowSeries("OLDER", Vn(2026, 11, 25, 16).UtcDateTime, Array.Empty<DailyFlowBar>());

        await sut.RunAsync();

        store.Data["NEW"].RefreshedAtUtc.Should().Be(Mon1600.UtcDateTime);
        store.Data["OLDER"].RefreshedAtUtc.Should().Be(Mon1600.UtcDateTime);
        store.Data["OLD"].RefreshedAtUtc.Should().Be(Vn(2026, 11, 26, 16).UtcDateTime, "chỉ hai mã mỗi lượt: mã mới rồi mã cũ nhất");
    }

    [Theory]
    [InlineData(typeof(HttpRequestException))]
    [InlineData(typeof(FormatException))]
    [InlineData(typeof(InvalidOperationException))]
    public async Task a_dead_or_changed_source_stops_the_run_without_throwing_and_saves_nothing(Type exceptionType)
    {
        var (sut, source, store, _, _, _) = Build(Mon1600, new[] { "AAA", "BBB" });
        source.Fail = () => (Exception)Activator.CreateInstance(exceptionType, "chết")!;

        var outcome = await sut.RunAsync();

        outcome.Note.Should().Be("source-failed");
        source.Gets.Should().HaveCount(1, "dừng ngay ở GET lỗi đầu tiên, không thử lại, không sang mã kế");
        store.Data.Should().BeEmpty();
    }

    [Fact]
    public async Task a_cancelled_request_is_not_swallowed()
    {
        var (sut, source, _, _, _, _) = Build(Mon1600, new[] { "AAA" });
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        source.Fail = () => new OperationCanceledException(cts.Token);

        await FluentActions.Awaiting(() => sut.RunAsync(cts.Token)).Should().ThrowAsync<OperationCanceledException>();
    }

    [Theory]
    [InlineData("prop", 2)]
    [InlineData("market", 3)]
    public async Task all_or_nothing_if_the_second_or_third_endpoint_fails_nothing_is_saved_for_that_symbol(string failing, int getsMade)
    {
        var (sut, source, store, budget, _, _) = Build(Mon1600, new[] { "FPT", "VCB" });
        source.Total = 40;                  // một trang mỗi nguồn: GET thứ n là nguồn thứ n
        source.FailEndpoint = failing;
        source.Fail = () => new HttpRequestException("chết giữa chừng");

        var outcome = await sut.RunAsync();

        outcome.Note.Should().Be("source-failed");
        source.Gets.Should().HaveCount(getsMade, "dừng ở GET lỗi, không sang nguồn kế, không sang mã kế");
        store.Data.Should().BeEmpty("không ghi một phần dù hai nguồn đầu đã xong");
        budget.Used.Should().Be(getsMade);
    }

    [Fact]
    public async Task an_unexpected_exception_type_surfaces_instead_of_being_swallowed()
    {
        var (sut, source, store, _, _, _) = Build(Mon1600, new[] { "FPT" });
        source.Fail = () => new NullReferenceException("lỗi lập trình");

        await FluentActions.Awaiting(() => sut.RunAsync()).Should().ThrowAsync<NullReferenceException>();
        store.Data.Should().BeEmpty();
    }

    [Fact]
    public async Task an_unconfigured_source_stops_before_reading_symbols_or_the_store_and_never_touches_the_budget()
    {
        var (sut, source, store, budget, _, tracked) = Build(Mon1600, new[] { "AAA", "BBB" });
        source.IsConfigured = false;

        var outcome = await sut.RunAsync();

        outcome.Note.Should().Be("not-configured");
        outcome.Symbols.Should().Be(0);
        outcome.Calls.Should().Be(0);
        tracked.RequestedMax.Should().BeNull();
        store.Reads.Should().Be(0);
        budget.Used.Should().Be(0);
        source.Gets.Should().BeEmpty();
    }

    [Fact]
    public async Task before_close_and_disabled_still_win_over_not_configured()
    {
        var (early, src1, _, _, _, _) = Build(Vn(2026, 11, 30, 15, 29), new[] { "AAA" });
        src1.IsConfigured = false;
        (await early.RunAsync()).Note.Should().Be("before-close");

        var (off, src2, _, _, _, _) = Build(Mon1600, new[] { "AAA" }, tweak: o => o.Enabled = false);
        src2.IsConfigured = false;
        (await off.RunAsync()).Note.Should().Be("disabled");
    }

    [Fact]
    public async Task a_source_without_a_base_address_stops_the_run_with_the_not_configured_note()
    {
        var (sut, source, store, _, _, _) = Build(Mon1600, new[] { "AAA", "BBB" });
        source.Fail = () => new FlowSourceNotConfiguredException();

        var outcome = await sut.RunAsync();

        outcome.Note.Should().Be("not-configured");
        outcome.Symbols.Should().Be(0);
        source.Gets.Should().HaveCount(1, "dừng ngay ở lần gọi đầu, không thử các mã còn lại");
        store.Data.Should().BeEmpty();
    }

    [Fact]
    public async Task an_http_client_timeout_is_a_source_failure_not_a_cancellation()
    {
        var (sut, source, _, _, _, _) = Build(Mon1600, new[] { "FPT" });
        source.Fail = () => new TaskCanceledException("hết giờ", new TimeoutException());

        var outcome = await sut.RunAsync();       // token của người gọi KHÔNG bị huỷ

        outcome.Note.Should().Be("source-failed");
    }

    [Fact]
    public async Task symbols_the_source_cannot_take_are_skipped_not_fatal()
    {
        var (sut, source, store, _, _, _) = Build(Mon1600, new[] { "AB", "TOOLONGSYMBOL1", "F-T", "FPT" });

        var outcome = await sut.RunAsync();

        outcome.Note.Should().Be("ok");
        store.Data.Keys.Should().BeEquivalentTo(new[] { "FPT" });
        source.Gets.Select(g => g.Symbol).Distinct().Should().BeEquivalentTo(new[] { "FPT" });
    }

    [Fact]
    public async Task the_disabled_switch_calls_nothing()
    {
        var (sut, source, _, _, _, tracked) = Build(Mon1600, new[] { "AAA" }, tweak: o => o.Enabled = false);

        var outcome = await sut.RunAsync();

        outcome.Note.Should().Be("disabled");
        source.Gets.Should().BeEmpty();
        tracked.RequestedMax.Should().BeNull();
    }

    [Fact]
    public async Task the_tracked_cap_of_60_is_requested()
    {
        var (sut, _, _, _, _, tracked) = Build(Mon1600, new[] { "AAA" });

        await sut.RunAsync();

        tracked.RequestedMax.Should().Be(60);
    }

    [Fact]
    public void defaults_match_the_design_cap_200_gets_60_symbols_15_30()
    {
        var o = new DailyFlowOptions();
        o.DailyCallCap.Should().Be(200);
        o.MaxTrackedSymbols.Should().Be(60);
        o.RefreshAfter.Should().Be(new TimeOnly(15, 30));
        o.BackfillMaxPages.Should().Be(2);
        (o.MaxTrackedSymbols * 3).Should().BeLessThanOrEqualTo(o.DailyCallCap, "làm mới hằng ngày 3 × 60 nằm trong trần");
    }
}
