using FluentAssertions;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Index;
using Xunit;

namespace InvestmentApp.Application.Tests.MarketData.Index;

/// <summary>
/// Quy tắc chia hệ số của nguồn cho nến VN-Index: MỘT chỗ, dùng cho mọi đường phục vụ nến chỉ số (bối cảnh, so sánh với mã, endpoint lịch sử giá, chuỗi chỉ báo).
/// Nguồn trả điểm ×1000; ngoài khoảng hợp lý [200, 5000] điểm thì đóng (null), không đoán.
/// </summary>
public class IndexBarScalingTests
{
    private static StockPriceData Bar(int day, decimal raw, decimal? high = null, decimal? low = null, long volume = 7) => new()
    {
        Symbol = "VNINDEX", Date = new DateTime(2026, 11, 1).AddDays(day), Open = raw, High = high ?? raw, Low = low ?? raw, Close = raw, Volume = volume, IsAdjusted = true,
        AdjustedAsOf = new DateTime(2026, 11, 27)
    };

    [Theory]
    [InlineData("VNINDEX", true)]
    [InlineData("vnindex", true)]
    [InlineData(" VN-Index ", true)]
    [InlineData("FPT", false)]
    [InlineData("VN30", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void only_the_vn_index_symbol_is_an_index_for_scaling(string? symbol, bool expected)
        => IndexBarScaling.IsIndexSymbol(symbol).Should().Be(expected);

    [Fact]
    public void provider_bars_times_1000_become_points_on_every_price_field()
    {
        var points = IndexBarScaling.ToPoints(new[] { Bar(0, 1_650_000m, 1_660_000m, 1_640_000m), Bar(1, 1_653_900m, 1_655_500m, 1_648_200m) });

        points.Should().NotBeNull();
        var last = points![^1];
        last.Open.Should().Be(1653.9m);
        last.High.Should().Be(1655.5m);
        last.Low.Should().Be(1648.2m);
        last.Close.Should().Be(1653.9m);
        last.Volume.Should().Be(7, "khối lượng không chia");
        last.Date.Should().Be(new DateTime(2026, 11, 2));
        last.IsAdjusted.Should().BeTrue();
        last.AdjustedAsOf.Should().Be(new DateTime(2026, 11, 27));
    }

    [Fact]
    public void input_bars_are_not_mutated()
    {
        var raw = new[] { Bar(0, 1_653_900m) };

        IndexBarScaling.ToPoints(raw);

        raw[0].Close.Should().Be(1_653_900m);
    }

    [Theory]
    [InlineData(199_999)]      // 199,999 điểm: dưới 200
    [InlineData(5_000_001)]    // 5000,001 điểm: trên 5000
    [InlineData(1_653)]        // nguồn đổi hệ số (đã là điểm): 1,653 điểm
    [InlineData(1_653_900_000)] // nguồn đổi hệ số lần nữa
    public void a_last_close_outside_the_plausible_range_closes_the_series(long raw)
        => IndexBarScaling.ToPoints(new[] { Bar(0, 1_000_000m), Bar(1, raw) }).Should().BeNull("lệch hệ số thì không in một mức chỉ số sai");

    [Theory]
    [InlineData(200_000)]
    [InlineData(5_000_000)]
    public void the_range_edges_are_inclusive(long raw)
        => IndexBarScaling.ToPoints(new[] { Bar(0, raw) }).Should().NotBeNull();

    [Fact]
    public void the_range_is_judged_on_the_latest_dated_bar_not_on_input_order()
    {
        // bar mới nhất (ngày 5) hợp lý, bar cũ hơn lệch: vẫn dùng được; thứ tự đầu vào không quyết định.
        var ok = IndexBarScaling.ToPoints(new[] { Bar(5, 1_600_000m), Bar(0, 10m) });
        var bad = IndexBarScaling.ToPoints(new[] { Bar(0, 1_600_000m), Bar(5, 10m) });

        ok.Should().NotBeNull();
        bad.Should().BeNull();
    }

    [Fact]
    public void empty_null_and_all_non_positive_close_the_series()
    {
        IndexBarScaling.ToPoints(null).Should().BeNull();
        IndexBarScaling.ToPoints(new List<StockPriceData>()).Should().BeNull();
        IndexBarScaling.ToPoints(new[] { Bar(0, 0m) }).Should().BeNull();
    }

    [Fact]
    public void the_scale_constants_are_the_ones_the_market_context_uses()
    {
        InvestmentApp.Application.MarketData.Screener.MarketContextEvaluator.ProviderPriceScale.Should().Be(IndexBarScaling.ProviderPriceScale);
        InvestmentApp.Application.MarketData.Screener.MarketContextEvaluator.MinPlausibleIndexPoints.Should().Be(IndexBarScaling.MinPlausiblePoints);
        InvestmentApp.Application.MarketData.Screener.MarketContextEvaluator.MaxPlausibleIndexPoints.Should().Be(IndexBarScaling.MaxPlausiblePoints);
    }

    [Fact]
    public void a_zero_close_on_the_latest_bar_does_not_close_the_series_when_an_earlier_bar_is_valid()
    {
        var points = IndexBarScaling.ToPoints(new[] { Bar(0, 1_650_000m), Bar(1, 0m) });

        points.Should().NotBeNull("nến mới nhất không có giá đóng thì lấy nến hợp lệ gần nhất để kiểm khoảng hợp lý, không đóng cả chuỗi");
        points![0].Close.Should().Be(1650m);
    }

    [Fact]
    public void when_every_close_is_zero_or_negative_there_are_no_points()
    {
        IndexBarScaling.ToPoints(new[] { Bar(0, 0m), Bar(1, 0m) }).Should().BeNull();
        IndexBarScaling.ToPoints(new[] { Bar(0, -5m), Bar(1, 0m) }).Should().BeNull();
    }
}
