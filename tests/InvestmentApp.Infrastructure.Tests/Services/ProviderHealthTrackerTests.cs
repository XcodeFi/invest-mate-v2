using FluentAssertions;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Infrastructure.Services.ProviderHealth;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace InvestmentApp.Infrastructure.Tests.Services;

/// <summary>Ngưỡng theo MÃ PHÂN BIỆT: một mã hỏng là mã đó thiếu dữ liệu, ba mã khác nhau cùng khối là hợp đồng đổi. Bắn đúng một lần mỗi cửa sổ; Upstream và NoData không bao giờ bắn.</summary>
public class ProviderHealthTrackerTests
{
    private sealed class FakeTime(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan by) => _now += by;
    }

    private sealed class RecordingChannel : IOpsAlertChannel
    {
        public List<OpsAlert> Sent { get; } = new();
        public Func<Exception?> Throws { get; set; } = () => null;

        public Task SendAsync(OpsAlert alert, CancellationToken ct = default)
        {
            lock (Sent) Sent.Add(alert);
            var ex = Throws();
            return ex != null ? Task.FromException(ex) : Task.CompletedTask;
        }
    }

    private static readonly DateTimeOffset T0 = new(2026, 11, 30, 3, 0, 0, TimeSpan.Zero);

    private readonly FakeTime _time = new(T0);
    private readonly RecordingChannel _channel = new();
    private readonly Mock<ILogger<ProviderHealthTracker>> _logger = new();

    private ProviderHealthTracker Sut(int symbols = 3, int hours = 6)
        => new(new MemoryCache(new MemoryCacheOptions()), Options.Create(new ProviderHealthOptions { DriftDistinctSymbols = symbols, WindowHours = hours }), _channel, _time, _logger.Object);

    private static void Drift(ProviderHealthTracker t, string section, string symbol, string? detail = "$.data là mảng, code khai object")
        => t.Record(section, SectionFailure.ContractDrift, symbol, detail);

    [Fact]
    public void the_same_symbol_in_different_case_or_padding_counts_as_one_distinct_symbol()
    {
        var t = Sut();

        Drift(t, "businessPlan", " fpt");
        Drift(t, "businessPlan", "FPT");
        Drift(t, "businessPlan", "HPG");

        _channel.Sent.Should().BeEmpty("hai mã chuẩn hoá (FPT, HPG) chưa đủ ngưỡng 3");
        Drift(t, "businessPlan", "VNM");
        _channel.Sent.Should().ContainSingle().Which.Symbols.Should().BeEquivalentTo("FPT", "HPG", "VNM");
    }

    [Fact]
    public void two_distinct_symbols_stay_silent_and_the_third_alerts_exactly_once_with_what_was_seen()
    {
        var t = Sut();

        Drift(t, "businessPlan", "HPG");
        Drift(t, "businessPlan", "VNM");
        _channel.Sent.Should().BeEmpty();
        Drift(t, "businessPlan", "FPT");

        var alert = _channel.Sent.Should().ContainSingle().Subject;
        alert.Section.Should().Be("businessPlan");
        alert.Title.Should().Be("Lệch hợp đồng 24hmoney");
        alert.Symbols.Should().BeEquivalentTo("HPG", "VNM", "FPT");
        alert.Detail.Should().Be("$.data là mảng, code khai object");
        alert.FirstSeenUtc.Should().Be(T0);
    }

    [Fact]
    public void the_same_symbol_repeated_never_counts_as_more_than_one()
    {
        var t = Sut();

        for (var i = 0; i < 10; i++) Drift(t, "peers", "HPG");

        _channel.Sent.Should().BeEmpty();
    }

    [Fact]
    public void the_fourth_and_fifth_symbol_in_the_same_window_stay_silent()
    {
        var t = Sut();
        foreach (var s in new[] { "A", "B", "C" }) Drift(t, "peers", s);

        Drift(t, "peers", "D");
        Drift(t, "peers", "E");

        _channel.Sent.Should().ContainSingle();
    }

    [Fact]
    public void after_the_window_has_passed_it_can_alert_again()
    {
        var t = Sut();
        foreach (var s in new[] { "A", "B", "C" }) Drift(t, "peers", s);
        _time.Advance(TimeSpan.FromHours(6) + TimeSpan.FromMinutes(1));

        foreach (var s in new[] { "D", "E", "F" }) Drift(t, "peers", s);

        _channel.Sent.Should().HaveCount(2);
        _channel.Sent[1].Symbols.Should().BeEquivalentTo("D", "E", "F");   // A, B, C đã quá cửa sổ nên bị quên
    }

    [Fact]
    public void symbols_seen_outside_the_window_do_not_add_up_with_new_ones()
    {
        var t = Sut();
        Drift(t, "peers", "A");
        Drift(t, "peers", "B");
        _time.Advance(TimeSpan.FromHours(6) + TimeSpan.FromMinutes(1));

        Drift(t, "peers", "C");

        _channel.Sent.Should().BeEmpty("A và B đã quá cửa sổ nên chỉ còn một mã");
    }

    [Fact]
    public void sections_are_counted_independently()
    {
        var t = Sut();
        Drift(t, "peers", "A");
        Drift(t, "businessPlan", "B");
        Drift(t, "dividendEvents", "C");

        _channel.Sent.Should().BeEmpty();
    }

    [Theory]
    [InlineData(SectionFailure.Upstream)]
    [InlineData(SectionFailure.NoData)]
    [InlineData(SectionFailure.None)]
    public void only_contract_drift_ever_alerts(SectionFailure failure)
    {
        var t = Sut();

        foreach (var s in new[] { "A", "B", "C", "D", "E" }) t.Record("peers", failure, s, "x");

        _channel.Sent.Should().BeEmpty();
    }

    [Fact]
    public void a_failing_channel_never_breaks_the_caller_and_is_logged_at_error_under_its_own_message()
    {
        _channel.Throws = () => new InvalidOperationException("telegram 401");
        var t = Sut();

        var act = () => { foreach (var s in new[] { "A", "B", "C" }) Drift(t, "peers", s); };

        act.Should().NotThrow();
        _logger.Invocations.Count(i => i.Method.Name == "Log" && (LogLevel)i.Arguments[0] == LogLevel.Error).Should().Be(1);
    }

    [Fact]
    public void a_channel_that_throws_synchronously_is_also_contained()
    {
        var channel = new Mock<IOpsAlertChannel>();
        channel.Setup(c => c.SendAsync(It.IsAny<OpsAlert>(), It.IsAny<CancellationToken>())).Throws(new InvalidOperationException("boom"));
        var t = new ProviderHealthTracker(new MemoryCache(new MemoryCacheOptions()), Options.Create(new ProviderHealthOptions()), channel.Object, _time, _logger.Object);

        var act = () => { foreach (var s in new[] { "A", "B", "C" }) Drift(t, "peers", s); };

        act.Should().NotThrow();
    }

    [Fact]
    public void many_parallel_requests_crossing_the_threshold_together_alert_only_once()
    {
        var t = Sut();
        var symbols = Enumerable.Range(0, 40).Select(i => $"S{i:00}").ToArray();

        Parallel.ForEach(symbols, new ParallelOptions { MaxDegreeOfParallelism = 16 }, s => Drift(t, "peers", s));

        _channel.Sent.Should().ContainSingle("dấu đã-bắn ghi trước khi gửi, nên hai request song song không cùng qua cổng");
    }

    // ---- cấu hình bị kẹp: cấu hình sai không được tắt cảnh báo trong im lặng

    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 2)]
    [InlineData(-5, 2)]
    [InlineData(2, 2)]
    [InlineData(50, 50)]
    [InlineData(500, 50)]
    public void the_symbol_threshold_is_clamped_to_2_through_50(int configured, int effective)
    {
        new ProviderHealthOptions { DriftDistinctSymbols = configured }.EffectiveDistinctSymbols.Should().Be(effective);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-3, 1)]
    [InlineData(1, 1)]
    [InlineData(48, 48)]
    [InlineData(9999, 48)]
    public void the_window_is_clamped_to_1_through_48_hours(int configured, int effective)
    {
        new ProviderHealthOptions { WindowHours = configured }.EffectiveWindow.Should().Be(TimeSpan.FromHours(effective));
    }

    [Fact]
    public void a_threshold_of_one_in_config_still_needs_two_symbols()
    {
        var t = Sut(symbols: 1);

        Drift(t, "peers", "A");

        _channel.Sent.Should().BeEmpty();
        Drift(t, "peers", "B");
        _channel.Sent.Should().ContainSingle();
    }

    [Fact]
    public void the_defaults_are_three_symbols_in_six_hours()
    {
        var o = new ProviderHealthOptions();

        o.EffectiveDistinctSymbols.Should().Be(3);
        o.EffectiveWindow.Should().Be(TimeSpan.FromHours(6));
    }

    [Fact]
    public void the_default_channel_logs_the_alert_at_error_level()
    {
        var logger = new Mock<ILogger<LogOpsAlertChannel>>();

        new LogOpsAlertChannel(logger.Object).SendAsync(new OpsAlert("Lệch hợp đồng 24hmoney", "peers", "x", new[] { "A", "B", "C" }, T0)).IsCompletedSuccessfully.Should().BeTrue();

        logger.Invocations.Count(i => i.Method.Name == "Log" && (LogLevel)i.Arguments[0] == LogLevel.Error).Should().Be(1);
    }
}
