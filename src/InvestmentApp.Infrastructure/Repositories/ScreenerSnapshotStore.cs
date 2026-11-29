using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Screener;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;

namespace InvestmentApp.Infrastructure.Repositories;

/// <summary>
/// Bản ghi bền của bộ đệm sàng lọc. <c>_id</c> chính là loại (<c>universe</c> hoặc <c>hose</c>): mỗi loại một bản ghi,
/// ghi đè bằng một lệnh upsert, không cần chỉ mục thêm. Toàn thị trường ≈ 2.000 dòng, xa dưới giới hạn 16 MB của Mongo.
/// </summary>
public class ScreenerSnapshotDocument
{
    [BsonId]
    public string Id { get; set; } = null!;

    public string Kind { get; set; } = null!;

    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime AsOf { get; set; }

    public List<ScreenerRowDocument>? Rows { get; set; }
    public List<HoseStatusDocument>? Statuses { get; set; }
    public List<HoseDelistingDocument>? Delistings { get; set; }
}

public class ScreenerRowDocument
{
    public string Symbol { get; set; } = null!;
    public string Floor { get; set; } = null!;
    public string? IcbGroup { get; set; }
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal MarketCapBn { get; set; }
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal PriceVnd { get; set; }
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal? AvgVolume10 { get; set; }
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal? Price10Vnd { get; set; }
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal? Pe4Q { get; set; }
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal? Pb4Q { get; set; }
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal? Roe { get; set; }
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal? Roa { get; set; }
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal? ProfitAfterTaxBn { get; set; }
    public int? Rs1m { get; set; }
    public int? Rs3m { get; set; }
    public int? Rs52w { get; set; }
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal? Beta { get; set; }
}

public class HoseStatusDocument
{
    public string Symbol { get; set; } = null!;
    public string ListName { get; set; } = null!;
    public string Reason { get; set; } = null!;

    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime? AppliedDate { get; set; }
}

public class HoseDelistingDocument
{
    public string Symbol { get; set; } = null!;

    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime? CancelDate { get; set; }
}

public class ScreenerSnapshotStore : IScreenerSnapshotStore
{
    public const string CollectionName = "screener_snapshots";
    public const string UniverseKind = "universe";
    public const string HoseKind = "hose";

    private readonly IMongoCollection<ScreenerSnapshotDocument> _collection;

    public ScreenerSnapshotStore(IMongoDatabase database)
    {
        _collection = database.GetCollection<ScreenerSnapshotDocument>(CollectionName);
    }

    public async Task<PersistedUniverse?> GetUniverseAsync(CancellationToken ct = default)
    {
        var doc = await _collection.Find(d => d.Id == UniverseKind).FirstOrDefaultAsync(ct);
        return doc?.Rows == null ? null : ToUniverse(doc);
    }

    public Task SaveUniverseAsync(PersistedUniverse universe, CancellationToken ct = default)
        => Upsert(ToDocument(universe), ct);

    public async Task<PersistedHose?> GetHoseAsync(CancellationToken ct = default)
    {
        var doc = await _collection.Find(d => d.Id == HoseKind).FirstOrDefaultAsync(ct);
        return doc?.Statuses == null || doc.Delistings == null ? null : ToHose(doc);
    }

    public Task SaveHoseAsync(PersistedHose hose, CancellationToken ct = default)
        => Upsert(ToDocument(hose), ct);

    private Task Upsert(ScreenerSnapshotDocument doc, CancellationToken ct)
        => _collection.ReplaceOneAsync(d => d.Id == doc.Id, doc, new ReplaceOptions { IsUpsert = true }, ct);

    public static ScreenerSnapshotDocument ToDocument(PersistedUniverse u) => new()
    {
        Id = UniverseKind,
        Kind = UniverseKind,
        AsOf = u.AsOf.UtcDateTime,
        Rows = u.Rows.Select(r => new ScreenerRowDocument
        {
            Symbol = r.Symbol, Floor = r.Floor, IcbGroup = r.IcbGroup, MarketCapBn = r.MarketCapBn, PriceVnd = r.PriceVnd,
            AvgVolume10 = r.AvgVolume10, Price10Vnd = r.Price10Vnd, Pe4Q = r.Pe4Q, Pb4Q = r.Pb4Q, Roe = r.Roe, Roa = r.Roa,
            ProfitAfterTaxBn = r.ProfitAfterTaxBn, Rs1m = r.Rs1m, Rs3m = r.Rs3m, Rs52w = r.Rs52w, Beta = r.Beta
        }).ToList()
    };

    public static PersistedUniverse ToUniverse(ScreenerSnapshotDocument d) => new(
        d.Rows!.Select(r => new ScreenerRow(r.Symbol, r.Floor, r.IcbGroup, r.MarketCapBn, r.PriceVnd, r.AvgVolume10, r.Price10Vnd,
            r.Pe4Q, r.Pb4Q, r.Roe, r.Roa, r.ProfitAfterTaxBn, r.Rs1m, r.Rs3m, r.Rs52w, r.Beta)).ToList(),
        new DateTimeOffset(DateTime.SpecifyKind(d.AsOf, DateTimeKind.Utc)));

    public static ScreenerSnapshotDocument ToDocument(PersistedHose h) => new()
    {
        Id = HoseKind,
        Kind = HoseKind,
        AsOf = h.AsOf.UtcDateTime,
        Statuses = h.Lists.Statuses.Select(s => new HoseStatusDocument
        {
            Symbol = s.Symbol, ListName = s.ListName, Reason = s.Reason, AppliedDate = AsUtc(s.AppliedDate)
        }).ToList(),
        Delistings = h.Lists.Delistings.Select(x => new HoseDelistingDocument
        {
            Symbol = x.Symbol, CancelDate = AsUtc(x.CancelDate)
        }).ToList()
    };

    public static PersistedHose ToHose(ScreenerSnapshotDocument d) => new(
        new HoseLists(
            d.Statuses!.Select(s => new HoseStatusEntry(s.Symbol, s.ListName, s.Reason, AsUnspecified(s.AppliedDate))).ToList(),
            d.Delistings!.Select(x => new HoseDelisting(x.Symbol, AsUnspecified(x.CancelDate))).ToList()),
        new DateTimeOffset(DateTime.SpecifyKind(d.AsOf, DateTimeKind.Utc)));

    // Ngày áp dụng/hủy là ngày lịch, không phải thời điểm: lưu và đọc lại nguyên giá trị ngày, không lệch theo múi giờ máy.
    private static DateTime? AsUtc(DateTime? d) => d.HasValue ? DateTime.SpecifyKind(d.Value, DateTimeKind.Utc) : null;
    private static DateTime? AsUnspecified(DateTime? d) => d.HasValue ? DateTime.SpecifyKind(d.Value, DateTimeKind.Unspecified) : null;
}
