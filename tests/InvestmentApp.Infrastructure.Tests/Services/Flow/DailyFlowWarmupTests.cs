using FluentAssertions;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Domain.Constants;
using InvestmentApp.Infrastructure.Services.Flow;
using Microsoft.Extensions.Logging;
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
        /// <summary>Trần kích thước trang theo nguồn ("foreign" | "prop" | "market"): nguồn thật lặng lẽ trả ít dòng hơn yêu cầu.</summary>
        public Dictionary<string, int> Caps = new();
        /// <summary>Từ trang này trở đi nguồn trả trang rỗng (TotalCount vẫn giữ nguyên).</summary>
        public int? EmptyFromPage;
        /// <summary>Gọi sau mỗi GET (để test đồng hồ giả trôi theo thời gian chờ nguồn).</summary>
        public Action? OnGet;
        public string? FailEndpoint;
        /// <summary>Chỉ lỗi với các mã này (null = mọi mã).</summary>
        public HashSet<string>? FailSymbols;

        private IEnumerable<DateTime> Page(string endpoint, int page, int size)
        {
            if (EmptyFromPage is { } e && page >= e) return Enumerable.Empty<DateTime>();
            var n = Caps.TryGetValue(endpoint, out var cap) ? Math.Min(size, cap) : size;
            return Enumerable.Range((page - 1) * n, n).Where(i => i < Total).Select(i => LastDay.AddDays(-i));
        }

        public Task<FlowPage<ForeignFlowRow>> GetForeignPageAsync(string symbol, int pageIndex, int pageSize, CancellationToken ct = default)
        {
            Record("foreign", symbol, pageIndex, pageSize);
            return Task.FromResult(new FlowPage<ForeignFlowRow>(
                Page("foreign", pageIndex, pageSize).Select(d => new ForeignFlowRow(d, 10, 1000, 5, 400, 5, 600, null, 24.5m)).ToList(), Total));
        }

        public Task<FlowPage<ProprietaryFlowRow>> GetProprietaryPageAsync(string symbol, int pageIndex, int pageSize, CancellationToken ct = default)
        {
            Record("prop", symbol, pageIndex, pageSize);
            return Task.FromResult(new FlowPage<ProprietaryFlowRow>(
                Page("prop", pageIndex, pageSize).Select(d => new ProprietaryFlowRow(d, 3, 2, 300, 200)).ToList(), Total));
        }

        public Task<FlowPage<MarketDayRow>> GetMarketDayPageAsync(string symbol, int pageIndex, int pageSize, CancellationToken ct = default)
        {
            Record("market", symbol, pageIndex, pageSize);
            return Task.FromResult(new FlowPage<MarketDayRow>(
                Page("market", pageIndex, pageSize).Select(d => new MarketDayRow(d, 100, 5000, 7, 700)).ToList(), Total));
        }

        private void Record(string ep, string symbol, int page, int size)
        {
            Gets.Add((ep, symbol, page, size));
            OnGet?.Invoke();
            var applies = FailSymbols == null || FailSymbols.Contains(symbol);
            var ex = applies && (FailEndpoint == null || FailEndpoint == ep) ? Fail?.Invoke() : null;
            if (ex != null) throw ex;
        }
    }

    private sealed class ListLogger : ILogger<DailyFlowWarmup>
    {
        public List<(LogLevel Level, string Message)> Entries = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Entries.Add((logLevel, formatter(state, exception)));
    }

    private sealed class FakeStore : IDailyFlowStore
    {
        public Dictionary<string, DailyFlowSeries> Data = new();
        public int Reads;
        public Task<DailyFlowSeries?> GetAsync(string symbol, CancellationToken ct = default) { Reads++; return Task.FromResult(Data.GetValueOrDefault(symbol)); }
        public Task SaveAsync(DailyFlowSeries series, CancellationToken ct = default) { Data[series.Symbol] = series; return Task.CompletedTask; }
        public Task<IReadOnlyDictionary<string, int>> GetBackfillVersionsAsync(IReadOnlyCollection<string> symbols, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyDictionary<string, int>>(Data.Where(kv => symbols.Contains(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value.BackfillVersion));
        public Task<IReadOnlyDictionary<string, DateTime>> GetRefreshedAtAsync(IReadOnlyCollection<string> symbols, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyDictionary<string, DateTime>>(Data.Where(kv => symbols.Contains(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value.RefreshedAtUtc));
    }

    private sealed class FakeBudget(int cap) : IFlowCallBudget
    {
        public int Used;
        public Task<int> GetUsedAsync(DateTime vnDay, CancellationToken ct = default) => Task.FromResult(Used);
        public Task<bool> TryConsumeAsync(DateTime vnDay, int dailyCap, CancellationToken ct = default)
        {
            if (Used >= Math.Min(cap, dailyCap)) return Task.FromResult(false);
            Used++;
            return Task.FromResult(true);
        }
    }

    private sealed class FakeMarks : IFlowFailureMarks
    {
        public HashSet<(DateTime Day, string Symbol)> Set = new();
        public Func<Exception?>? ThrowOnRead;
        public Func<Exception?>? ThrowOnWrite;
        public int Reads;
        public Task MarkFailedAsync(DateTime vnDay, string symbol, CancellationToken ct = default)
        {
            if (ThrowOnWrite?.Invoke() is { } ex) throw ex;
            Set.Add((vnDay.Date, symbol));
            return Task.CompletedTask;
        }
        public Task<IReadOnlySet<string>> GetFailedAsync(DateTime vnDay, IReadOnlyCollection<string> symbols, CancellationToken ct = default)
        {
            Reads++;
            if (ThrowOnRead?.Invoke() is { } ex) throw ex;
            return Task.FromResult<IReadOnlySet<string>>(Set.Where(m => m.Day == vnDay.Date && symbols.Contains(m.Symbol)).Select(m => m.Symbol).ToHashSet());
        }
    }

    private sealed class FakeTracked(params string[] symbols) : IFlowTrackedSymbols
    {
        public int? RequestedMax;
        /// <summary>Tầng và cờ "đã yêu cầu" theo mã; mã không có ở đây là tầng 1, chưa yêu cầu.</summary>
        public Dictionary<string, (int Tier, bool Requested)> Meta = new();
        public Task<IReadOnlyList<FlowTrackedSymbol>> GetAsync(int max, CancellationToken ct = default)
        {
            RequestedMax = max;
            return Task.FromResult<IReadOnlyList<FlowTrackedSymbol>>(symbols
                .Select(s => Meta.TryGetValue(s, out var m) ? new FlowTrackedSymbol(s, m.Tier, m.Requested) : new FlowTrackedSymbol(s, 1, false)).ToList());
        }
    }

    private static (DailyFlowWarmup Sut, FakeSource Source, FakeStore Store, FakeBudget Budget, FakeTime Time, FakeTracked Tracked) Build(
        DateTimeOffset now, string[] symbols, int budgetCap = 1000, Action<DailyFlowOptions>? tweak = null, ILogger<DailyFlowWarmup>? logger = null, FakeMarks? marks = null)
    {
        var source = new FakeSource();
        var store = new FakeStore();
        var budget = new FakeBudget(budgetCap);
        var time = new FakeTime(now);
        var tracked = new FakeTracked(symbols);
        var options = new DailyFlowOptions();
        tweak?.Invoke(options);
        var sut = new DailyFlowWarmup(source, store, budget, tracked, marks ?? new FakeMarks(), time, Options.Create(options), logger ?? NullLogger<DailyFlowWarmup>.Instance);
        return (sut, source, store, budget, time, tracked);
    }

    private static DailyFlowSeries Stored(string symbol, DateTime refreshedAtUtc, IReadOnlyList<DailyFlowBar> bars)
        => new(symbol, refreshedAtUtc, bars) { BackfillVersion = DailyFlowWarmup.CurrentBackfillVersion };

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
        store.Data["FPT"] = Stored("FPT", Vn(2026, 11, 27, 16).UtcDateTime, existing);

        await sut.RunAsync();

        source.Gets.Should().HaveCount(3, "30 ngày gần nhất chạm tới ngày đã lưu nên không cần trang hai");
        source.Gets.Should().OnlyContain(g => g.Size == 30 && g.Page == 1);
        store.Data["FPT"].DataAsOf.Should().Be(new DateTime(2026, 11, 27));
    }

    [Fact]
    public async Task a_gap_longer_than_one_page_fetches_a_second_page_but_never_more()
    {
        var (sut, source, store, _, _, _) = Build(Mon1600, new[] { "FPT" });
        store.Data["FPT"] = Stored("FPT", Vn(2026, 11, 20, 16).UtcDateTime,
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
        store.Data["FPT"] = Stored("FPT", Vn(2026, 11, 30, 15, 30).UtcDateTime.AddSeconds(secondsFromClose),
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
        var (sut, source, _, _, _, _) = Build(Mon1600, new[] { "AAA", "BBB" }, tweak: o => { o.DailyCallCap = 6; o.BackfillCallEstimate = 1; });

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
        store.Data["OLD"] = Stored("OLD", Vn(2026, 11, 26, 16).UtcDateTime, Array.Empty<DailyFlowBar>());
        store.Data["OLDER"] = Stored("OLDER", Vn(2026, 11, 25, 16).UtcDateTime, Array.Empty<DailyFlowBar>());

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
        source.Gets.Should().HaveCount(2, "mã đầu lỗi ở GET đầu tiên (không thử lại), mã kế cũng lỗi: hai lần liên tiếp thì dừng lượt");
        source.Gets.Select(g => g.Symbol).Should().Equal("AAA", "BBB");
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
        source.Gets.Should().HaveCount(getsMade * 2, "mỗi mã dừng ở GET lỗi (không sang nguồn kế); hai mã lỗi liên tiếp thì dừng lượt");
        store.Data.Should().BeEmpty("không ghi một phần dù hai nguồn đầu đã xong");
        budget.Used.Should().Be(getsMade * 2);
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


    // ---------------- lấy ngược khi nguồn lặng lẽ chặn kích thước trang (CafeF: GDKhoiNgoai và PriceHistory tối đa 30 dòng)

    [Fact]
    public async Task a_source_that_caps_the_page_at_30_is_walked_page_by_page_until_every_row_is_in()
    {
        var (sut, source, store, _, _, _) = Build(Mon1600, new[] { "NEW" });
        source.Caps["foreign"] = 30;
        source.Caps["market"] = 30;     // tự doanh không bị chặn

        var outcome = await sut.RunAsync();

        source.Gets.Count(g => g.Endpoint == "foreign").Should().Be(9, "ceil(246 / 30) trang");
        source.Gets.Count(g => g.Endpoint == "market").Should().Be(9);
        source.Gets.Count(g => g.Endpoint == "prop").Should().Be(2, "tự doanh trả đủ 150 mỗi trang: hai trang là hết");
        source.Gets.Where(g => g.Endpoint == "foreign").Select(g => g.Page).Should().Equal(1, 2, 3, 4, 5, 6, 7, 8, 9);
        source.Gets.Where(g => g.Endpoint == "foreign").Select(g => g.Size).Should().Equal(new[] { 150 }.Concat(Enumerable.Repeat(30, 8)), "trang một xin 150 để phát hiện trần, các trang sau xin đúng cỡ thật");
        outcome.Calls.Should().Be(20);
        var bars = store.Data["NEW"].Bars;
        bars.Should().HaveCount(246);
        bars.Should().OnlyContain(b => b.ForeignNetVal != null && b.PropNetVal != null && b.PutThroughVal != null, "đủ ba nguồn cho mọi phiên, không chỉ 60 phiên đầu");
        store.Data["NEW"].BackfillVersion.Should().Be(DailyFlowWarmup.CurrentBackfillVersion);
    }

    [Fact]
    public async Task an_uncapped_source_still_needs_only_two_pages_of_150()
    {
        var (sut, source, store, _, _, _) = Build(Mon1600, new[] { "NEW" });

        await sut.RunAsync();

        source.Gets.Should().HaveCount(6);
        source.Gets.Should().OnlyContain(g => g.Size == 150 && g.Page <= 2);
        store.Data["NEW"].Bars.Should().HaveCount(246);
    }

    [Fact]
    public async Task a_short_history_behind_a_capped_source_stops_after_the_last_partial_page()
    {
        var (sut, source, store, _, _, _) = Build(Mon1600, new[] { "NEW" });
        source.Total = 35;
        source.Caps["foreign"] = 30;

        await sut.RunAsync();

        source.Gets.Where(g => g.Endpoint == "foreign").Select(g => g.Page).Should().Equal(new[] { 1, 2 }, "30 dòng rồi 5 dòng còn lại là hết");
        source.Gets.Count(g => g.Endpoint == "prop").Should().Be(1, "35 dòng nằm gọn trong một trang 150");
        store.Data["NEW"].Bars.Should().HaveCount(35);
    }

    [Fact]
    public async Task an_empty_page_ends_the_walk_even_when_the_total_says_there_is_more()
    {
        var (sut, source, _, _, _, _) = Build(Mon1600, new[] { "NEW" });
        source.Caps["foreign"] = 30;
        source.EmptyFromPage = 3;

        await sut.RunAsync();

        source.Gets.Where(g => g.Endpoint == "foreign").Select(g => g.Page).Should().Equal(1, 2, 3);
    }

    [Fact]
    public async Task the_page_count_is_bounded_by_the_hard_cap_even_for_a_huge_total()
    {
        var (sut, source, _, _, _, _) = Build(Mon1600, new[] { "NEW" }, tweak: o => o.MaxPagesPerSource = 4);
        source.Total = 5000;
        source.Caps["foreign"] = 30;

        await sut.RunAsync();

        source.Gets.Count(g => g.Endpoint == "foreign").Should().Be(4);
    }

    [Fact]
    public async Task a_refresh_is_not_affected_by_the_adaptive_backfill()
    {
        var (sut, source, store, _, _, _) = Build(Mon1600, new[] { "FPT" });
        source.Caps["foreign"] = 30;
        store.Data["FPT"] = Stored("FPT", Vn(2026, 11, 27, 16).UtcDateTime,
            Enumerable.Range(0, 246).Select(i => new DailyFlowBar { Date = new DateTime(2026, 11, 26).AddDays(-i), ForeignNetVal = 1m }).ToList());

        await sut.RunAsync();

        source.Gets.Should().HaveCount(3);
        source.Gets.Should().OnlyContain(g => g.Size == 30 && g.Page == 1);
    }

    // ---------------- chuỗi đã lưu thiếu (phiên bản chưa đủ) được lấy lại mà không cần ghi tay vào DB

    [Fact]
    public async Task a_short_series_stored_without_the_version_marker_is_backfilled_again_on_the_next_run()
    {
        var (sut, source, store, _, _, _) = Build(Mon1600, new[] { "ACB" });
        source.Caps["foreign"] = 30;
        var shortBars = Enumerable.Range(0, 60).Select(i => new DailyFlowBar { Date = new DateTime(2026, 11, 27).AddDays(-i), ForeignNetVal = 7m, PropNetVal = 1m }).ToList();
        shortBars.Add(new DailyFlowBar { Date = new DateTime(2020, 1, 2), ForeignNetVal = 7m });   // ngày cũ hơn mọi thứ nguồn trả về: gộp phải giữ lại
        store.Data["ACB"] = new DailyFlowSeries("ACB", Vn(2026, 11, 30, 15, 45).UtcDateTime, shortBars);   // mới làm mới sau đóng cửa, nhưng chưa có dấu: coi như chưa từng lưu

        await sut.RunAsync();

        store.Data["ACB"].Bars.Should().HaveCount(247, "246 phiên từ nguồn cộng một ngày cũ đã lưu từ trước");
        store.Data["ACB"].BackfillVersion.Should().Be(DailyFlowWarmup.CurrentBackfillVersion);
        source.Gets.Count(g => g.Endpoint == "foreign").Should().Be(9);
        store.Data["ACB"].Bars.First(b => b.Date == new DateTime(2020, 1, 2)).ForeignNetVal.Should().Be(7m, "gộp giữ ngày đã có mà nguồn không còn trả");
    }

    [Fact]
    public async Task a_series_with_the_marker_is_not_backfilled_again()
    {
        var (sut, source, store, _, _, _) = Build(Mon1600, new[] { "ACB" });
        store.Data["ACB"] = Stored("ACB", Vn(2026, 11, 30, 15, 45).UtcDateTime, new[] { new DailyFlowBar { Date = new DateTime(2026, 11, 27) } });

        var outcome = await sut.RunAsync();

        outcome.Note.Should().Be("all-fresh");
        source.Gets.Should().BeEmpty();
    }

    [Fact]
    public async Task unversioned_series_sort_with_the_never_stored_ones_before_plain_refreshes()
    {
        var (sut, _, store, _, _, _) = Build(Mon1600, new[] { "STALE", "UNVER", "NEW" }, tweak: o => { o.SymbolsPerRun = 2; o.BackfillSymbolsPerRun = 2; });
        store.Data["STALE"] = Stored("STALE", Vn(2026, 11, 26, 16).UtcDateTime, new[] { new DailyFlowBar { Date = new DateTime(2026, 11, 25) } });
        store.Data["UNVER"] = new DailyFlowSeries("UNVER", Vn(2026, 11, 30, 15, 45).UtcDateTime, new[] { new DailyFlowBar { Date = new DateTime(2026, 11, 25) } });

        await sut.RunAsync();

        store.Data["NEW"].BackfillVersion.Should().Be(DailyFlowWarmup.CurrentBackfillVersion);
        store.Data["UNVER"].BackfillVersion.Should().Be(DailyFlowWarmup.CurrentBackfillVersion);
        store.Data["STALE"].RefreshedAtUtc.Should().Be(Vn(2026, 11, 26, 16).UtcDateTime, "hai chỗ trong lượt đã dành cho hai mã lấy ngược");
    }

    // ---------------- giới hạn thời gian và ngân sách của lấy ngược (khoảng 20 GET mỗi mã, tất cả-hoặc-không)

    [Fact]
    public async Task at_most_four_backfills_are_started_per_run_but_plain_refreshes_still_go_ahead()
    {
        var symbols = new[] { "AAA", "BBB", "CCC", "DDD", "EEE", "FFF", "OLA", "OLB" };
        var (sut, _, store, _, _, _) = Build(Mon1600, symbols);
        store.Data["OLA"] = Stored("OLA", Vn(2026, 11, 26, 16).UtcDateTime, new[] { new DailyFlowBar { Date = new DateTime(2026, 11, 25) } });
        store.Data["OLB"] = Stored("OLB", Vn(2026, 11, 26, 16).UtcDateTime, new[] { new DailyFlowBar { Date = new DateTime(2026, 11, 25) } });

        var outcome = await sut.RunAsync();

        store.Data.Keys.Where(k => !k.StartsWith("OL")).Should().HaveCount(4, "tối đa 4 lần lấy ngược mỗi lượt");
        store.Data["OLA"].RefreshedAtUtc.Should().Be(Mon1600.UtcDateTime);
        store.Data["OLB"].RefreshedAtUtc.Should().Be(Mon1600.UtcDateTime);
        outcome.Symbols.Should().Be(6);
    }

    [Fact]
    public async Task no_backfill_is_started_when_the_remaining_daily_budget_cannot_cover_it()
    {
        var (sut, source, store, budget, _, _) = Build(Mon1600, new[] { "NEW" }, tweak: o => o.DailyCallCap = 15);

        var outcome = await sut.RunAsync();

        outcome.Note.Should().Be("budget-low");
        outcome.Symbols.Should().Be(0);
        source.Gets.Should().BeEmpty();
        budget.Used.Should().Be(0);
        store.Data.Should().BeEmpty();
    }

    [Fact]
    public async Task a_low_budget_skips_the_backfill_but_a_plain_refresh_still_runs()
    {
        var (sut, source, store, _, _, _) = Build(Mon1600, new[] { "NEW", "OLD" }, tweak: o => o.DailyCallCap = 15);
        store.Data["OLD"] = Stored("OLD", Vn(2026, 11, 26, 16).UtcDateTime, new[] { new DailyFlowBar { Date = new DateTime(2026, 11, 25) } });

        var outcome = await sut.RunAsync();

        outcome.Note.Should().Be("ok");
        outcome.Symbols.Should().Be(1);
        store.Data.ContainsKey("NEW").Should().BeFalse();
        store.Data["OLD"].RefreshedAtUtc.Should().Be(Mon1600.UtcDateTime);
        source.Gets.Should().HaveCount(3);
    }

    [Fact]
    public async Task the_budget_check_counts_calls_already_used_today()
    {
        var (sut, source, _, budget, _, _) = Build(Mon1600, new[] { "NEW" });
        budget.Used = 185;      // còn 15 < 20

        var outcome = await sut.RunAsync();

        outcome.Note.Should().Be("budget-low");
        source.Gets.Should().BeEmpty();
    }


    // ---------------- "đủ" chỉ khi MỌI nguồn đã phủ hết min(TotalCount, mục tiêu); trần số trang chạm trước thì là "một phần" (phiên bản 1)

    [Fact]
    public async Task a_source_still_short_when_the_page_cap_hits_saves_a_partial_series_and_warns()
    {
        var log = new ListLogger();
        var (sut, source, store, _, _, _) = Build(Mon1600, new[] { "NEW" }, logger: log);
        source.Caps["foreign"] = 20;     // 10 trang x 20 = 200 dòng < 246
        source.Caps["market"] = 10;      // 100/246: cảnh báo phải nêu nguồn thiếu ĐẦU TIÊN (khối ngoại), không phải nguồn cuối

        await sut.RunAsync();

        store.Data["NEW"].BackfillVersion.Should().Be(1, "chưa phủ hết: không được đóng dấu đã lấy đủ");
        store.Data["NEW"].Bars.Should().NotBeEmpty("phần lấy được vẫn được lưu");
        source.Gets.Count(g => g.Endpoint == "foreign").Should().Be(10);
        log.Entries.Should().Contain(e => e.Level == LogLevel.Warning && e.Message == "partial backfill NEW: 200/246");
    }

    [Fact]
    public async Task a_partial_series_is_not_due_again_the_same_day()
    {
        var (sut, source, store, _, time, _) = Build(Mon1600, new[] { "NEW" });
        source.Caps["foreign"] = 20;
        await sut.RunAsync();
        source.Gets.Clear();

        time.Advance(TimeSpan.FromHours(1));
        var outcome = await sut.RunAsync();

        outcome.Note.Should().Be("all-fresh");
        source.Gets.Should().BeEmpty("một nguồn bị chặn dai dẳng chỉ tốn tối đa một lần lấy ngược mỗi ngày, không bao giờ thành vòng lặp");
        store.Data["NEW"].BackfillVersion.Should().Be(1);
    }

    [Fact]
    public async Task a_partial_series_is_backfilled_again_in_full_pages_on_the_next_trading_day()
    {
        var (sut, source, store, _, time, _) = Build(Mon1600, new[] { "NEW" });
        source.Caps["foreign"] = 20;
        await sut.RunAsync();
        source.Gets.Clear();

        time.Advance(TimeSpan.FromDays(1));       // thứ Ba 16:00
        await sut.RunAsync();

        source.Gets.Count(g => g.Endpoint == "foreign").Should().Be(10, "vẫn ở chế độ lấy ngược (trang đầy đủ), không phải làm mới 30 dòng");
        source.Gets.Where(g => g.Endpoint == "prop").Select(g => g.Size).Should().OnlyContain(s => s == 150);
        store.Data["NEW"].BackfillVersion.Should().Be(1);
    }

    [Fact]
    public async Task a_partial_series_that_is_later_fully_covered_is_stamped_complete()
    {
        var (sut, source, store, _, time, _) = Build(Mon1600, new[] { "NEW" });
        source.Caps["foreign"] = 20;
        await sut.RunAsync();

        source.Caps["foreign"] = 30;             // nguồn nới trần
        time.Advance(TimeSpan.FromDays(1));
        await sut.RunAsync();

        store.Data["NEW"].BackfillVersion.Should().Be(DailyFlowWarmup.CurrentBackfillVersion);
    }

    [Fact]
    public async Task a_source_with_more_rows_than_the_target_is_complete_once_the_target_is_covered()
    {
        var (sut, source, store, _, _, _) = Build(Mon1600, new[] { "NEW" });
        source.Total = 300;
        source.Caps["foreign"] = 30;     // 9 trang x 30 = 270 dòng: đủ mục tiêu 260 dù chưa hết 300
        source.Caps["market"] = 30;

        await sut.RunAsync();

        store.Data["NEW"].BackfillVersion.Should().Be(DailyFlowWarmup.CurrentBackfillVersion);
    }

    [Fact]
    public async Task a_short_listing_whose_total_is_covered_is_complete_even_though_it_is_below_the_target()
    {
        var (sut, source, store, _, _, _) = Build(Mon1600, new[] { "NEW" });
        source.Total = 105;
        source.Caps["foreign"] = 30;
        source.Caps["market"] = 30;

        await sut.RunAsync();

        store.Data["NEW"].Bars.Should().HaveCount(105);
        store.Data["NEW"].BackfillVersion.Should().Be(DailyFlowWarmup.CurrentBackfillVersion);
    }

    // ---------------- hạn bắt đầu: job có hạn 120 giây, mỗi lần lấy ngược có thể mất hàng chục giây

    [Fact]
    public async Task no_symbol_is_started_after_the_start_deadline_and_the_run_is_ok_if_something_was_done()
    {
        var (sut, source, store, _, time, _) = Build(Mon1600, new[] { "AAA", "BBB", "CCC", "DDD" });
        source.OnGet = () => time.Advance(TimeSpan.FromSeconds(5));     // 6 GET x 5 giây = 30 giây mỗi mã
        // mã ba bắt đầu ở giây 60 (< 75) nên chạy; mã bốn sẽ bắt đầu ở giây 90 (>= 75) nên không chạy

        var outcome = await sut.RunAsync();

        store.Data.Keys.Should().BeEquivalentTo(new[] { "AAA", "BBB", "CCC" });
        outcome.Symbols.Should().Be(3);
        outcome.Note.Should().Be("ok");
    }

    [Fact]
    public async Task the_start_deadline_stops_new_symbols_but_keeps_the_ones_already_done()
    {
        var (sut, source, store, _, time, _) = Build(Mon1600, new[] { "AAA", "BBB", "CCC", "DDD" }, tweak: o => o.BackfillStartDeadlineSeconds = 45);
        source.OnGet = () => time.Advance(TimeSpan.FromSeconds(5));     // 30 giây mỗi mã

        var outcome = await sut.RunAsync();

        store.Data.Keys.Should().BeEquivalentTo(new[] { "AAA", "BBB" }, "mã ba bắt đầu ở giây 60 >= 45");
        outcome.Symbols.Should().Be(2);
        outcome.Note.Should().Be("ok");
    }

    [Fact]
    public async Task when_the_deadline_is_already_reached_before_any_work_the_note_is_time_low()
    {
        var (sut, source, store, _, _, _) = Build(Mon1600, new[] { "AAA" }, tweak: o => o.BackfillStartDeadlineSeconds = 0);

        var outcome = await sut.RunAsync();

        outcome.Note.Should().Be("time-low");
        outcome.Symbols.Should().Be(0);
        source.Gets.Should().BeEmpty();
        store.Data.Should().BeEmpty();
    }

    // ---------------- biên của kiểm ngân sách: trần 200, ước lượng 20

    [Fact]
    public async Task a_backfill_starts_when_exactly_the_estimate_is_left_in_the_budget()
    {
        var (sut, _, store, budget, _, _) = Build(Mon1600, new[] { "NEW" });
        budget.Used = 180;      // còn đúng 20

        var outcome = await sut.RunAsync();

        outcome.Note.Should().Be("ok");
        store.Data.ContainsKey("NEW").Should().BeTrue();
    }

    [Fact]
    public async Task a_backfill_is_refused_when_one_call_short_of_the_estimate()
    {
        var (sut, source, store, budget, _, _) = Build(Mon1600, new[] { "NEW" });
        budget.Used = 181;      // còn 19

        var outcome = await sut.RunAsync();

        outcome.Note.Should().Be("budget-low");
        source.Gets.Should().BeEmpty();
        store.Data.Should().BeEmpty();
    }


    // ---------------- theo dõi theo tầng và yêu cầu theo mã (ADR-0023, FIFO #18 F2)

    [Fact]
    public async Task due_symbols_are_ordered_by_tier_then_staleness()
    {
        var (sut, _, store, _, _, tracked) = Build(Mon1600, new[] { "VIE", "WAT", "POS" }, tweak: o => o.SymbolsPerRun = 2);   // thứ tự danh sách ngược với tầng
        tracked.Meta["POS"] = (1, false);
        tracked.Meta["WAT"] = (2, false);
        tracked.Meta["VIE"] = (3, false);
        foreach (var s in new[] { "WAT", "POS", "VIE" })
            store.Data[s] = Stored(s, Vn(2026, 11, 26, 16).UtcDateTime, new[] { new DailyFlowBar { Date = new DateTime(2026, 11, 25) } });

        await sut.RunAsync();

        store.Data["POS"].RefreshedAtUtc.Should().Be(Mon1600.UtcDateTime);
        store.Data["WAT"].RefreshedAtUtc.Should().Be(Mon1600.UtcDateTime);
        store.Data["VIE"].RefreshedAtUtc.Should().Be(Vn(2026, 11, 26, 16).UtcDateTime, "tầng ba đứng sau khi chỉ có hai chỗ");
    }

    [Fact]
    public async Task a_requested_symbol_with_no_data_goes_first_even_from_the_lowest_tier()
    {
        var (sut, source, store, _, _, tracked) = Build(Mon1600, new[] { "POS", "REQ" }, tweak: o => { o.SymbolsPerRun = 1; o.BackfillSymbolsPerRun = 1; });
        tracked.Meta["POS"] = (1, false);
        tracked.Meta["REQ"] = (3, true);

        await sut.RunAsync();

        store.Data.Keys.Should().BeEquivalentTo(new[] { "REQ" });
        source.Gets.Should().OnlyContain(g => g.Symbol == "REQ");
    }

    [Fact]
    public async Task within_the_same_tier_staleness_still_decides()
    {
        var (sut, _, store, _, _, _) = Build(Mon1600, new[] { "AAA", "BBB" }, tweak: o => o.SymbolsPerRun = 1);
        store.Data["AAA"] = Stored("AAA", Vn(2026, 11, 26, 16).UtcDateTime, new[] { new DailyFlowBar { Date = new DateTime(2026, 11, 25) } });
        store.Data["BBB"] = Stored("BBB", Vn(2026, 11, 20, 16).UtcDateTime, new[] { new DailyFlowBar { Date = new DateTime(2026, 11, 19) } });

        await sut.RunAsync();

        store.Data["BBB"].RefreshedAtUtc.Should().Be(Mon1600.UtcDateTime);
        store.Data["AAA"].RefreshedAtUtc.Should().Be(Vn(2026, 11, 26, 16).UtcDateTime);
    }

    // ---------------- ngoại lệ trước giờ đóng cửa: chỉ lấy ngược mã ĐÃ YÊU CẦU và CHƯA TỪNG LƯU, bỏ hàng của hôm nay (mới có nửa phiên)

    private static readonly DateTimeOffset Mon1000 = Vn(2026, 11, 30, 10);

    [Fact]
    public async Task before_close_a_requested_never_stored_symbol_is_backfilled_without_todays_row()
    {
        var (sut, source, store, budget, _, tracked) = Build(Mon1000, new[] { "REQ" });
        tracked.Meta["REQ"] = (3, true);
        source.LastDay = new DateTime(2026, 11, 30);      // nguồn đã có hàng nửa phiên của hôm nay

        var outcome = await sut.RunAsync();

        outcome.Note.Should().Be("ok");
        var bars = store.Data["REQ"].Bars;
        bars.Should().NotBeEmpty();
        bars.Max(b => b.Date).Should().Be(new DateTime(2026, 11, 29), "hàng ngày 30/11 (hôm nay giờ VN) bị bỏ");
        bars.Should().NotContain(b => b.Date == new DateTime(2026, 11, 30));
        store.Data["REQ"].BackfillVersion.Should().Be(DailyFlowWarmup.CurrentBackfillVersion);
        budget.Used.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task before_close_a_symbol_that_was_not_requested_is_still_gated()
    {
        var (sut, source, store, budget, _, _) = Build(Mon1000, new[] { "NOT" });

        var outcome = await sut.RunAsync();

        outcome.Note.Should().Be("before-close");
        source.Gets.Should().BeEmpty();
        store.Data.Should().BeEmpty();
        budget.Used.Should().Be(0);
    }

    [Fact]
    public async Task before_close_a_requested_symbol_that_already_has_data_is_still_gated()
    {
        var (sut, source, store, _, _, tracked) = Build(Mon1000, new[] { "REQ" });
        tracked.Meta["REQ"] = (3, true);
        store.Data["REQ"] = Stored("REQ", Vn(2026, 11, 27, 16).UtcDateTime, new[] { new DailyFlowBar { Date = new DateTime(2026, 11, 27) } });

        var outcome = await sut.RunAsync();

        outcome.Note.Should().Be("before-close");
        source.Gets.Should().BeEmpty();
    }

    [Fact]
    public async Task before_close_an_unversioned_stored_requested_symbol_is_eligible_because_it_is_a_version_zero_backfill()
    {
        var (sut, source, store, _, _, tracked) = Build(Mon1000, new[] { "REQ" });
        tracked.Meta["REQ"] = (3, true);
        store.Data["REQ"] = new DailyFlowSeries("REQ", Vn(2026, 11, 27, 16).UtcDateTime, new[] { new DailyFlowBar { Date = new DateTime(2026, 11, 27) } });
        source.LastDay = new DateTime(2026, 11, 30);

        var outcome = await sut.RunAsync();

        outcome.Note.Should().Be("ok");
        store.Data["REQ"].BackfillVersion.Should().Be(DailyFlowWarmup.CurrentBackfillVersion);
        store.Data["REQ"].Bars.Should().NotContain(b => b.Date == new DateTime(2026, 11, 30));
    }

    [Fact]
    public async Task before_close_a_partial_version_one_requested_symbol_is_still_gated()
    {
        var (sut, source, store, _, _, tracked) = Build(Mon1000, new[] { "REQ" });
        tracked.Meta["REQ"] = (3, true);
        store.Data["REQ"] = new DailyFlowSeries("REQ", Vn(2026, 11, 26, 16).UtcDateTime, new[] { new DailyFlowBar { Date = new DateTime(2026, 11, 26) } }) { BackfillVersion = 1 };

        var outcome = await sut.RunAsync();

        outcome.Note.Should().Be("before-close");
        source.Gets.Should().BeEmpty();
    }

    [Fact]
    public async Task before_close_only_the_requested_ones_run_among_a_mix()
    {
        var (sut, _, store, _, _, tracked) = Build(Mon1000, new[] { "NOT", "REQ" });
        tracked.Meta["REQ"] = (3, true);

        await sut.RunAsync();

        store.Data.Keys.Should().BeEquivalentTo(new[] { "REQ" });
    }

    [Fact]
    public async Task after_close_the_same_symbol_refreshes_and_gets_todays_row()
    {
        var (sut, source, store, _, time, tracked) = Build(Mon1000, new[] { "REQ" });
        tracked.Meta["REQ"] = (3, true);
        source.LastDay = new DateTime(2026, 11, 30);
        await sut.RunAsync();
        source.Gets.Clear();

        time.Advance(TimeSpan.FromHours(6));              // 16:00
        var outcome = await sut.RunAsync();

        outcome.Note.Should().Be("ok");
        source.Gets.Should().HaveCount(3, "làm mới thường: một trang nhỏ mỗi nguồn");
        store.Data["REQ"].Bars.Should().Contain(b => b.Date == new DateTime(2026, 11, 30));
        store.Data["REQ"].DataAsOf.Should().Be(new DateTime(2026, 11, 30));
    }

    [Fact]
    public async Task before_close_the_backfill_exception_obeys_the_budget_check_and_the_per_run_limit()
    {
        var symbols = new[] { "AAA", "BBB", "CCC", "DDD", "EEE", "FFF" };
        var (sut, _, store, _, _, tracked) = Build(Mon1000, symbols);
        foreach (var s in symbols) tracked.Meta[s] = (3, true);

        await sut.RunAsync();

        store.Data.Should().HaveCount(4, "BackfillSymbolsPerRun vẫn áp dụng");

        var (low, lowSource, _, _, _, lowTracked) = Build(Mon1000, new[] { "AAA" }, tweak: o => o.DailyCallCap = 15);
        lowTracked.Meta["AAA"] = (3, true);
        (await low.RunAsync()).Note.Should().Be("budget-low");
        lowSource.Gets.Should().BeEmpty();
    }

    [Fact]
    public async Task before_close_an_unconfigured_source_still_reports_before_close_even_for_a_requested_symbol()
    {
        var (early, src, _, _, _, tr) = Build(Mon1000, new[] { "REQ" });
        tr.Meta["REQ"] = (3, true);
        src.IsConfigured = false;
        (await early.RunAsync()).Note.Should().Be("before-close");
    }

    // ---------------- một mã lỗi không chặn cả lượt (đánh dấu theo ngày VN), hai mã lỗi liên tiếp mới dừng lượt

    private static readonly DateTime MonDay = new(2026, 11, 30);

    [Fact]
    public async Task one_bad_symbol_does_not_block_the_others_and_is_marked_failed_for_the_day()
    {
        var marks = new FakeMarks();
        var (sut, source, store, _, _, _) = Build(Mon1600, new[] { "BAD", "OK1", "OK2" }, marks: marks);
        source.FailSymbols = new() { "BAD" };
        source.Fail = () => new HttpRequestException("chết");

        var outcome = await sut.RunAsync();

        outcome.Note.Should().Be("ok");
        outcome.Symbols.Should().Be(2);
        store.Data.Keys.Should().BeEquivalentTo(new[] { "OK1", "OK2" });
        marks.Set.Should().BeEquivalentTo(new[] { (MonDay, "BAD") });
    }

    [Fact]
    public async Task two_consecutive_symbol_failures_stop_the_run_with_source_failed_and_both_are_marked()
    {
        var marks = new FakeMarks();
        var (sut, source, store, _, _, _) = Build(Mon1600, new[] { "AAA", "BBB", "CCC" }, marks: marks);
        source.FailSymbols = new() { "AAA", "BBB" };
        source.Fail = () => new HttpRequestException("chết");

        var outcome = await sut.RunAsync();

        outcome.Note.Should().Be("source-failed");
        source.Gets.Select(g => g.Symbol).Distinct().Should().Equal("AAA", "BBB");
        store.Data.Should().BeEmpty();
        marks.Set.Select(m => m.Symbol).Should().BeEquivalentTo(new[] { "AAA", "BBB" });
    }

    [Fact]
    public async Task the_consecutive_failure_counter_resets_on_success()
    {
        var (sut, source, store, _, _, _) = Build(Mon1600, new[] { "AAA", "OK1", "BBB", "OK2" });
        source.FailSymbols = new() { "AAA", "BBB" };
        source.Fail = () => new HttpRequestException("chết");

        var outcome = await sut.RunAsync();

        outcome.Note.Should().Be("ok", "hai lỗi nhưng không liền nhau");
        store.Data.Keys.Should().BeEquivalentTo(new[] { "OK1", "OK2" });
    }

    [Fact]
    public async Task a_failed_symbol_is_skipped_for_the_rest_of_the_vn_day_and_retried_the_next_vn_day()
    {
        var marks = new FakeMarks();
        var (sut, source, store, _, time, _) = Build(Mon1600, new[] { "BAD", "OK1" }, marks: marks);
        source.FailSymbols = new() { "BAD" };
        source.Fail = () => new HttpRequestException("chết");
        await sut.RunAsync();
        source.Gets.Clear();
        source.Fail = null;                              // nguồn hồi phục, nhưng mã vẫn bị bỏ qua tới hết ngày

        time.Advance(TimeSpan.FromHours(2));             // 18:00 cùng ngày
        var sameDay = await sut.RunAsync();

        sameDay.Note.Should().Be("all-fresh");
        source.Gets.Should().BeEmpty("mã lỗi hôm nay không được thử lại trong ngày");
        store.Data.Should().NotContainKey("BAD");

        time.Advance(TimeSpan.FromDays(1));              // thứ Ba 18:00
        var nextDay = await sut.RunAsync();

        source.Gets.Should().Contain(g => g.Symbol == "BAD", "sang ngày VN mới thì thử lại");
        store.Data.Should().ContainKey("BAD");
        nextDay.Note.Should().Be("ok");
    }

    [Fact]
    public async Task a_failed_attempt_still_counts_against_the_budget_and_in_the_reported_calls()
    {
        var (sut, source, _, budget, _, _) = Build(Mon1600, new[] { "BAD", "OK1" });
        source.Total = 40;                               // một trang mỗi nguồn
        source.FailSymbols = new() { "BAD" };
        source.FailEndpoint = "prop";                    // BAD: GET foreign rồi GET prop lỗi (2 GET); OK1: 3 GET
        source.Fail = () => new HttpRequestException("chết");

        var outcome = await sut.RunAsync();

        budget.Used.Should().Be(5);
        outcome.Calls.Should().Be(5, "số GET của mã lỗi không bị mất khỏi báo cáo");
    }

    [Fact]
    public async Task a_single_failing_symbol_with_nothing_else_to_do_still_reports_source_failed()
    {
        var (sut, source, _, _, _, _) = Build(Mon1600, new[] { "BAD" });
        source.Fail = () => new HttpRequestException("chết");

        (await sut.RunAsync()).Note.Should().Be("source-failed");
    }

    [Fact]
    public async Task an_unreadable_or_unwritable_mark_store_degrades_to_the_old_behaviour_instead_of_breaking_the_run()
    {
        var marks = new FakeMarks { ThrowOnRead = () => new InvalidOperationException("db"), ThrowOnWrite = () => new InvalidOperationException("db") };
        var (sut, source, store, _, _, _) = Build(Mon1600, new[] { "BAD", "OK1" }, marks: marks);
        source.FailSymbols = new() { "BAD" };
        source.Fail = () => new HttpRequestException("chết");

        var outcome = await sut.RunAsync();

        outcome.Note.Should().Be("ok");
        store.Data.Keys.Should().BeEquivalentTo(new[] { "OK1" });
    }

    [Fact]
    public async Task the_marks_are_read_once_per_run_in_one_batch()
    {
        var marks = new FakeMarks();
        var (sut, _, _, _, _, _) = Build(Mon1600, new[] { "AAA", "BBB", "CCC" }, marks: marks);

        await sut.RunAsync();

        marks.Reads.Should().Be(1);
    }

    [Fact]
    public async Task a_failed_requested_never_stored_symbol_does_not_block_the_run_before_close_either()
    {
        var (sut, source, store, _, _, tracked) = Build(Mon1000, new[] { "REQBAD", "REQOK" });
        tracked.Meta["REQBAD"] = (3, true);
        tracked.Meta["REQOK"] = (3, true);
        source.FailSymbols = new() { "REQBAD" };
        source.Fail = () => new HttpRequestException("chết");

        var outcome = await sut.RunAsync();

        outcome.Note.Should().Be("ok");
        store.Data.Keys.Should().BeEquivalentTo(new[] { "REQOK" });
    }

    [Fact]
    public async Task before_close_a_requested_never_stored_symbol_that_failed_today_is_skipped_and_costs_no_budget()
    {
        var marks = new FakeMarks();
        marks.Set.Add((MonDay, "REQBAD"));
        var (sut, source, store, budget, _, tracked) = Build(Mon1000, new[] { "REQBAD", "REQOK" }, marks: marks);
        tracked.Meta["REQBAD"] = (3, true);
        tracked.Meta["REQOK"] = (3, true);

        var outcome = await sut.RunAsync();

        outcome.Note.Should().Be("ok");
        source.Gets.Select(g => g.Symbol).Distinct().Should().Equal("REQOK");
        store.Data.Keys.Should().BeEquivalentTo(new[] { "REQOK" });
        budget.Used.Should().Be(6);
    }

    [Fact]
    public async Task before_close_when_every_requested_symbol_already_failed_today_nothing_is_called()
    {
        var marks = new FakeMarks();
        marks.Set.Add((MonDay, "REQBAD"));
        var (sut, source, _, budget, _, tracked) = Build(Mon1000, new[] { "REQBAD" }, marks: marks);
        tracked.Meta["REQBAD"] = (3, true);

        var outcome = await sut.RunAsync();

        outcome.Note.Should().Be("before-close");
        source.Gets.Should().BeEmpty();
        budget.Used.Should().Be(0);
    }

    [Fact]
    public async Task a_budget_exhausted_stop_does_not_mark_the_symbol_as_failed()
    {
        var marks = new FakeMarks();
        var (sut, source, _, _, _, _) = Build(Mon1600, new[] { "AAA", "BBB" }, budgetCap: 1, marks: marks);
        source.Total = 40;

        var outcome = await sut.RunAsync();

        outcome.Note.Should().Be("budget-exhausted");
        marks.Set.Should().BeEmpty("hết ngân sách không phải lỗi của mã");
    }

    [Fact]
    public async Task the_source_failed_stop_after_two_failures_reports_exactly_the_gets_that_were_sent()
    {
        var (sut, source, _, budget, _, _) = Build(Mon1600, new[] { "AAA", "BBB", "CCC" });
        source.Total = 40;
        source.FailSymbols = new() { "AAA", "BBB" };
        source.FailEndpoint = "prop";                    // mỗi mã lỗi gửi 2 GET (foreign, prop)
        source.Fail = () => new HttpRequestException("chết");

        var outcome = await sut.RunAsync();

        outcome.Note.Should().Be("source-failed");
        source.Gets.Should().HaveCount(4);
        outcome.Calls.Should().Be(4);
        budget.Used.Should().Be(4);
    }

    [Fact]
    public async Task a_cancelled_run_is_not_swallowed_by_the_mark_store_read()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var marks = new FakeMarks { ThrowOnRead = () => new OperationCanceledException(cts.Token) };
        var (sut, _, _, _, _, _) = Build(Mon1600, new[] { "AAA" }, marks: marks);

        await FluentActions.Awaiting(() => sut.RunAsync(cts.Token)).Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task a_cancelled_run_is_not_swallowed_by_the_mark_store_write()
    {
        using var cts = new CancellationTokenSource();
        var marks = new FakeMarks { ThrowOnWrite = () => new OperationCanceledException(cts.Token) };
        var (sut, source, _, _, _, _) = Build(Mon1600, new[] { "AAA", "BBB" }, marks: marks);
        source.Fail = () => { cts.Cancel(); return new HttpRequestException("chết"); };      // lỗi nguồn rồi người gọi huỷ

        await FluentActions.Awaiting(() => sut.RunAsync(cts.Token)).Should().ThrowAsync<OperationCanceledException>();
    }

    // ---------------- trước giờ đóng cửa vẫn tôn trọng hạn bắt đầu 75 giây và số mã mỗi lượt

    [Fact]
    public async Task before_close_no_symbol_is_started_after_the_start_deadline()
    {
        var symbols = new[] { "AAA", "BBB", "CCC", "DDD" };
        var (sut, source, store, _, time, tracked) = Build(Mon1000, symbols);
        foreach (var s in symbols) tracked.Meta[s] = (3, true);
        source.OnGet = () => time.Advance(TimeSpan.FromSeconds(5));     // 30 giây mỗi mã

        var outcome = await sut.RunAsync();

        store.Data.Keys.Should().BeEquivalentTo(new[] { "AAA", "BBB", "CCC" }, "mã bốn sẽ bắt đầu ở giây 90 >= 75");
        outcome.Note.Should().Be("ok");
    }

    [Fact]
    public async Task before_close_the_symbols_per_run_limit_applies()
    {
        var symbols = new[] { "AAA", "BBB", "CCC", "DDD" };
        var (sut, _, store, _, _, tracked) = Build(Mon1000, symbols, tweak: o => o.SymbolsPerRun = 2);
        foreach (var s in symbols) tracked.Meta[s] = (3, true);

        await sut.RunAsync();

        store.Data.Should().HaveCount(2);
    }

    // ---------------- thứ tự "yêu cầu trước" cần CẢ đã yêu cầu VÀ phiên bản 0

    private static DailyFlowSeries StoredStale(string symbol)
        => Stored(symbol, Vn(2026, 11, 26, 16).UtcDateTime, new[] { new DailyFlowBar { Date = new DateTime(2026, 11, 25) } });

    [Fact]
    public async Task a_requested_symbol_that_already_has_complete_data_does_not_jump_the_tier_order()
    {
        var (sut, _, store, _, _, tracked) = Build(Mon1600, new[] { "REQ", "POS" }, tweak: o => o.SymbolsPerRun = 1);
        tracked.Meta["POS"] = (1, false);
        tracked.Meta["REQ"] = (3, true);
        store.Data["POS"] = StoredStale("POS");
        store.Data["REQ"] = StoredStale("REQ");

        await sut.RunAsync();

        store.Data["POS"].RefreshedAtUtc.Should().Be(Mon1600.UtcDateTime);
        store.Data["REQ"].RefreshedAtUtc.Should().Be(Vn(2026, 11, 26, 16).UtcDateTime, "đã có dữ liệu đủ nên không được ưu tiên vì cờ yêu cầu");
    }

    [Fact]
    public async Task a_never_stored_symbol_that_nobody_requested_does_not_jump_the_tier_order()
    {
        var (sut, _, store, _, _, tracked) = Build(Mon1600, new[] { "NEW", "POS" }, tweak: o => o.SymbolsPerRun = 1);
        tracked.Meta["POS"] = (1, false);
        tracked.Meta["NEW"] = (3, false);
        store.Data["POS"] = StoredStale("POS");

        await sut.RunAsync();

        store.Data["POS"].RefreshedAtUtc.Should().Be(Mon1600.UtcDateTime);
        store.Data.Should().NotContainKey("NEW", "chưa ai yêu cầu nên tầng một vẫn đứng trước");
    }

    [Fact]
    public void defaults_match_the_design_cap_200_gets_60_symbols_15_30()
    {
        var o = new DailyFlowOptions();
        o.DailyCallCap.Should().Be(200);
        o.MaxTrackedSymbols.Should().Be(60);
        o.RefreshAfter.Should().Be(new TimeOnly(15, 30));
        o.BackfillTargetRows.Should().Be(260);
        o.MaxPagesPerSource.Should().Be(10);
        o.BackfillSymbolsPerRun.Should().Be(4);
        o.BackfillCallEstimate.Should().Be(20);
        o.BackfillStartDeadlineSeconds.Should().Be(75);
        (o.MaxTrackedSymbols * 3).Should().BeLessThanOrEqualTo(o.DailyCallCap, "làm mới hằng ngày 3 × 60 nằm trong trần");
    }
}
