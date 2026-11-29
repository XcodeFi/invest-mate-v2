using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Flow;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;

namespace InvestmentApp.Infrastructure.Repositories;

/// <summary>Bản ghi một mã: <c>_id</c> là mã (không cần chỉ mục thêm), ghi đè bằng upsert. Số chưa điều chỉnh, Decimal128.</summary>
public class DailyFlowSeriesDocument
{
    [BsonId]
    public string Id { get; set; } = null!;

    public string Symbol { get; set; } = null!;

    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime RefreshedAt { get; set; }

    /// <summary>Thiếu trường (bản ghi cũ) đọc ra 0: coi như chưa lấy đủ lịch sử.</summary>
    public int BackfillVersion { get; set; }

    public List<DailyFlowBarDocument> Bars { get; set; } = new();
}

public class DailyFlowBarDocument
{
    /// <summary>Ngày lịch của phiên (không phải một thời điểm): lưu nửa đêm UTC của ngày đó.</summary>
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime Date { get; set; }

    [BsonRepresentation(BsonType.Decimal128)] public decimal? ForeignBuyVal { get; set; }
    [BsonRepresentation(BsonType.Decimal128)] public decimal? ForeignSellVal { get; set; }
    [BsonRepresentation(BsonType.Decimal128)] public decimal? ForeignNetVal { get; set; }
    [BsonRepresentation(BsonType.Decimal128)] public decimal? ForeignNetQty { get; set; }
    [BsonRepresentation(BsonType.Decimal128)] public decimal? ForeignOwnPct { get; set; }
    [BsonRepresentation(BsonType.Decimal128)] public decimal? PropBuyVal { get; set; }
    [BsonRepresentation(BsonType.Decimal128)] public decimal? PropSellVal { get; set; }
    [BsonRepresentation(BsonType.Decimal128)] public decimal? PropNetVal { get; set; }
    [BsonRepresentation(BsonType.Decimal128)] public decimal? PutThroughQty { get; set; }
    [BsonRepresentation(BsonType.Decimal128)] public decimal? PutThroughVal { get; set; }
    [BsonRepresentation(BsonType.Decimal128)] public decimal? MatchedQty { get; set; }
    [BsonRepresentation(BsonType.Decimal128)] public decimal? MatchedVal { get; set; }
}

public class DailyFlowStore : IDailyFlowStore
{
    public const string CollectionName = "daily_flow_series";

    /// <summary>Giữ tối đa chừng này phiên mới nhất mỗi mã (nguồn chỉ có ~250 phiên; trần chặn bản ghi phình vô hạn).</summary>
    public const int MaxBars = 600;

    private readonly IMongoCollection<DailyFlowSeriesDocument> _collection;

    public DailyFlowStore(IMongoDatabase database)
    {
        _collection = database.GetCollection<DailyFlowSeriesDocument>(CollectionName);
    }

    public async Task<DailyFlowSeries?> GetAsync(string symbol, CancellationToken ct = default)
    {
        var id = Normalize(symbol);
        var doc = await _collection.Find(d => d.Id == id).FirstOrDefaultAsync(ct);
        return doc == null ? null : ToSeries(doc);
    }

    /// <summary>Ghi đè bản ghi của mã bằng chuỗi ĐÃ gộp (người gọi gộp theo ngày bằng <see cref="DailyFlowMerger"/>), cắt còn <see cref="MaxBars"/> phiên mới nhất.</summary>
    public async Task SaveAsync(DailyFlowSeries series, CancellationToken ct = default)
    {
        var doc = ToDocument(series);
        await _collection.ReplaceOneAsync(d => d.Id == doc.Id, doc, new ReplaceOptions { IsUpsert = true }, ct);
    }

    public async Task<IReadOnlyDictionary<string, DateTime>> GetRefreshedAtAsync(IReadOnlyCollection<string> symbols, CancellationToken ct = default)
    {
        var ids = symbols.Select(Normalize).Distinct().ToList();
        if (ids.Count == 0) return new Dictionary<string, DateTime>();

        // Chỉ đọc _id và RefreshedAt: không tải mảng ngày
        var docs = await _collection.Find(d => ids.Contains(d.Id)).Project(d => new { d.Id, d.RefreshedAt }).ToListAsync(ct);
        return docs.ToDictionary(d => d.Id, d => DateTime.SpecifyKind(d.RefreshedAt, DateTimeKind.Utc));
    }

    public async Task<IReadOnlyDictionary<string, int>> GetBackfillVersionsAsync(IReadOnlyCollection<string> symbols, CancellationToken ct = default)
    {
        var ids = symbols.Select(Normalize).Distinct().ToList();
        if (ids.Count == 0) return new Dictionary<string, int>();

        var docs = await _collection.Find(d => ids.Contains(d.Id)).Project(d => new { d.Id, d.BackfillVersion }).ToListAsync(ct);
        return docs.ToDictionary(d => d.Id, d => d.BackfillVersion);
    }

    private static string Normalize(string symbol) => symbol.ToUpperInvariant().Trim();

    public static DailyFlowSeriesDocument ToDocument(DailyFlowSeries s)
    {
        var symbol = Normalize(s.Symbol);
        return new DailyFlowSeriesDocument
        {
            Id = symbol,
            Symbol = symbol,
            RefreshedAt = DateTime.SpecifyKind(s.RefreshedAtUtc, DateTimeKind.Utc),
            BackfillVersion = s.BackfillVersion,
            Bars = s.Bars.OrderBy(b => b.Date).TakeLast(MaxBars).Select(b => new DailyFlowBarDocument
            {
                Date = DateTime.SpecifyKind(b.Date.Date, DateTimeKind.Utc),
                ForeignBuyVal = b.ForeignBuyVal, ForeignSellVal = b.ForeignSellVal, ForeignNetVal = b.ForeignNetVal,
                ForeignNetQty = b.ForeignNetQty, ForeignOwnPct = b.ForeignOwnPct,
                PropBuyVal = b.PropBuyVal, PropSellVal = b.PropSellVal, PropNetVal = b.PropNetVal,
                PutThroughQty = b.PutThroughQty, PutThroughVal = b.PutThroughVal, MatchedQty = b.MatchedQty, MatchedVal = b.MatchedVal
            }).ToList()
        };
    }

    public static DailyFlowSeries ToSeries(DailyFlowSeriesDocument d) => new(
        d.Symbol,
        DateTime.SpecifyKind(d.RefreshedAt, DateTimeKind.Utc),
        d.Bars.OrderBy(b => b.Date).Select(b => new DailyFlowBar
        {
            Date = b.Date.Date,
            ForeignBuyVal = b.ForeignBuyVal, ForeignSellVal = b.ForeignSellVal, ForeignNetVal = b.ForeignNetVal,
            ForeignNetQty = b.ForeignNetQty, ForeignOwnPct = b.ForeignOwnPct,
            PropBuyVal = b.PropBuyVal, PropSellVal = b.PropSellVal, PropNetVal = b.PropNetVal,
            PutThroughQty = b.PutThroughQty, PutThroughVal = b.PutThroughVal, MatchedQty = b.MatchedQty, MatchedVal = b.MatchedVal
        }).ToList())
    {
        BackfillVersion = d.BackfillVersion
    };
}

/// <summary>Bộ đếm GET tới nguồn dòng tiền theo ngày Việt Nam, cùng cơ chế nguyên tử với ngân sách lấy trước chuỗi giá (collection <c>job_state</c>, khoá riêng).</summary>
public class FlowCallBudgetStore : IFlowCallBudget
{
    private const int DuplicateKey = 11000;
    private readonly IMongoCollection<JobStateDocument> _collection;

    public FlowCallBudgetStore(IMongoDatabase database)
    {
        _collection = database.GetCollection<JobStateDocument>(WarmupCallBudgetStore.CollectionName);
    }

    public static string KeyFor(DateTime vnDay) => $"daily-flow:{vnDay:yyyy-MM-dd}";

    public async Task<int> GetUsedAsync(DateTime vnDay, CancellationToken ct = default)
    {
        var id = KeyFor(vnDay);
        var doc = await _collection.Find(d => d.Id == id).FirstOrDefaultAsync(ct);
        return doc?.Calls ?? 0;
    }

    public async Task<bool> TryConsumeAsync(DateTime vnDay, int dailyCap, CancellationToken ct = default)
    {
        if (dailyCap <= 0) return false;

        var filter = Builders<JobStateDocument>.Filter.And(
            Builders<JobStateDocument>.Filter.Eq(d => d.Id, KeyFor(vnDay)),
            Builders<JobStateDocument>.Filter.Lt(d => d.Calls, dailyCap));
        var update = Builders<JobStateDocument>.Update.Inc(d => d.Calls, 1);
        try
        {
            var doc = await _collection.FindOneAndUpdateAsync(filter, update,
                new FindOneAndUpdateOptions<JobStateDocument> { IsUpsert = true, ReturnDocument = ReturnDocument.After }, ct);
            return doc != null;
        }
        catch (MongoCommandException ex) when (ex.Code == DuplicateKey) { return false; }
        catch (MongoWriteException ex) when (ex.WriteError?.Category == ServerErrorCategory.DuplicateKey) { return false; }
    }
}
