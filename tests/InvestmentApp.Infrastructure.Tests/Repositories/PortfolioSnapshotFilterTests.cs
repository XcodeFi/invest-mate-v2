using FluentAssertions;
using InvestmentApp.Domain.Entities;
using InvestmentApp.Infrastructure.Repositories;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

namespace InvestmentApp.Infrastructure.Tests.Repositories;

/// <summary>
/// Snapshot được lưu ở nửa đêm UTC (<c>DateTime.UtcNow.Date</c>). Ngày đến từ API là chuỗi trần "YYYY-MM-DD" nên Kind = Unspecified;
/// driver Mongo coi Unspecified là giờ máy và đổi sang UTC, nên trên máy múi giờ +07 "2026-08-14" thành 2026-08-13T17:00Z và không bao giờ khớp.
/// Bộ lọc phải gắn Kind = Utc để kết quả không phụ thuộc múi giờ máy chủ.
/// </summary>
public class PortfolioSnapshotFilterTests
{
    private static BsonDocument Render<T>(FilterDefinition<T> filter)
    {
        var registry = BsonSerializer.SerializerRegistry;
        return filter.Render(new RenderArgs<T>(registry.GetSerializer<T>(), registry));
    }

    private static readonly DateTime Aug14Utc = new(2026, 8, 14, 0, 0, 0, DateTimeKind.Utc);

    // Khẳng định trực tiếp trên UtcDay: đỏ ở MỌI múi giờ máy (bộ lọc render bên dưới chỉ đỏ trên máy lệch UTC).
    [Theory]
    [InlineData(DateTimeKind.Unspecified)]
    [InlineData(DateTimeKind.Utc)]
    [InlineData(DateTimeKind.Local)]
    public void UtcDay_always_returns_kind_utc_and_keeps_the_calendar_day(DateTimeKind kind)
    {
        var result = PortfolioSnapshotRepository.UtcDay(new DateTime(2026, 8, 14, 0, 0, 0, kind));

        result.Kind.Should().Be(DateTimeKind.Utc);
        result.Should().Be(Aug14Utc);
    }

    [Fact]
    public void UtcDay_drops_the_time_of_day()
    {
        var result = PortfolioSnapshotRepository.UtcDay(new DateTime(2026, 8, 14, 23, 59, 59, DateTimeKind.Unspecified));

        result.Should().Be(Aug14Utc);
        result.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Theory]
    [InlineData(DateTimeKind.Unspecified)]
    [InlineData(DateTimeKind.Utc)]
    public void AtDate_matches_the_utc_midnight_of_the_calendar_day_whatever_the_input_kind_or_server_timezone(DateTimeKind kind)
    {
        var input = new DateTime(2026, 8, 14, 0, 0, 0, kind);

        var doc = Render(PortfolioSnapshotRepository.AtDateFilter("pf-1", input));

        doc["PortfolioId"].AsString.Should().Be("pf-1");
        doc["SnapshotDate"].ToUniversalTime().Should().Be(Aug14Utc);
    }

    [Fact]
    public void AtDate_ignores_the_time_of_day_of_the_input()
    {
        var doc = Render(PortfolioSnapshotRepository.AtDateFilter("pf-1", new DateTime(2026, 8, 14, 15, 30, 0, DateTimeKind.Unspecified)));

        doc["SnapshotDate"].ToUniversalTime().Should().Be(Aug14Utc);
    }

    [Fact]
    public void Range_is_inclusive_of_both_utc_calendar_days_whatever_the_input_kind()
    {
        var doc = Render(PortfolioSnapshotRepository.RangeFilter("pf-1",
            new DateTime(2026, 8, 1, 0, 0, 0, DateTimeKind.Unspecified), new DateTime(2026, 8, 14, 0, 0, 0, DateTimeKind.Unspecified)));

        var range = doc["SnapshotDate"].AsBsonDocument;
        range["$gte"].ToUniversalTime().Should().Be(new DateTime(2026, 8, 1, 0, 0, 0, DateTimeKind.Utc));
        range["$lte"].ToUniversalTime().Should().Be(Aug14Utc);
    }
}
