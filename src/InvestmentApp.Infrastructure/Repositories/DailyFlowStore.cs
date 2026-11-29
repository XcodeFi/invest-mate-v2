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

/// <summary>Mối quan tâm tới một mã: <c>_id</c> là mã. Chỉ hai mốc thời gian; không có trường theo người dùng (kho dòng tiền cũng dùng chung theo mã).</summary>
public class FlowSymbolInterestDocument
{
    [BsonId]
    public string Id { get; set; } = null!;

    public string Symbol { get; set; } = null!;

    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime? LastViewedAt { get; set; }

    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime? RequestedAt { get; set; }
}

/// <summary>
/// Kho mối quan tâm tới mã (collection <c>flow_symbol_interest</c>). Đọc một bản ghi theo <c>_id</c> rồi để <c>FlowInterestPolicy</c> quyết định có ghi hay không,
/// nên xem một mã nhiều lần trong ngày không thành nhiều lần ghi. Phần Mongo ở đây là mã dán, không có test (cùng mức với phần còn lại của lớp kho này).
/// </summary>
public class FlowSymbolInterestStore : IFlowSymbolInterest
{
    public const string CollectionName = "flow_symbol_interest";
    private const int DuplicateKey = 11000;

    private readonly IMongoCollection<FlowSymbolInterestDocument> _collection;

    public FlowSymbolInterestStore(IMongoDatabase database)
    {
        _collection = database.GetCollection<FlowSymbolInterestDocument>(CollectionName);
    }

    public async Task TouchViewedAsync(string symbol, DateTime nowUtc, CancellationToken ct = default)
    {
        var id = Normalize(symbol);
        var doc = await _collection.Find(d => d.Id == id).FirstOrDefaultAsync(ct);
        if (!FlowInterestPolicy.ShouldTouchViewed(doc?.LastViewedAt, nowUtc)) return;
        await UpsertAsync(id, Builders<FlowSymbolInterestDocument>.Update.Set(d => d.LastViewedAt, nowUtc), ct);
    }

    public async Task<bool> RequestAsync(string symbol, DateTime nowUtc, CancellationToken ct = default)
    {
        var id = Normalize(symbol);
        var doc = await _collection.Find(d => d.Id == id).FirstOrDefaultAsync(ct);
        if (!FlowInterestPolicy.ShouldRequest(doc?.RequestedAt, nowUtc)) return true;
        await UpsertAsync(id, Builders<FlowSymbolInterestDocument>.Update.Set(d => d.RequestedAt, nowUtc).Set(d => d.LastViewedAt, nowUtc), ct);
        return true;
    }

    public async Task<IReadOnlyList<FlowInterest>> GetRecentAsync(DateTime sinceUtc, CancellationToken ct = default)
    {
        var docs = await _collection.Find(d => d.LastViewedAt >= sinceUtc || d.RequestedAt >= sinceUtc).ToListAsync(ct);
        return docs.Select(d => new FlowInterest(d.Symbol,
            d.LastViewedAt.HasValue ? DateTime.SpecifyKind(d.LastViewedAt.Value, DateTimeKind.Utc) : null,
            d.RequestedAt.HasValue ? DateTime.SpecifyKind(d.RequestedAt.Value, DateTimeKind.Utc) : null)).ToList();
    }

    private async Task UpsertAsync(string id, UpdateDefinition<FlowSymbolInterestDocument> set, CancellationToken ct)
    {
        var update = Builders<FlowSymbolInterestDocument>.Update.Combine(set, Builders<FlowSymbolInterestDocument>.Update.SetOnInsert(d => d.Symbol, id));
        try
        {
            await _collection.UpdateOneAsync(d => d.Id == id, update, new UpdateOptions { IsUpsert = true }, ct);
        }
        catch (MongoWriteException ex) when (ex.WriteError?.Category == ServerErrorCategory.DuplicateKey) { /* hai request cùng tạo bản ghi: bên kia thắng, đủ rồi */ }
        catch (MongoCommandException ex) when (ex.Code == DuplicateKey) { }
    }

    private static string Normalize(string symbol) => symbol.ToUpperInvariant().Trim();
}

/// <summary>Đánh dấu mã lỗi nguồn theo ngày Việt Nam (collection <c>job_state</c>, khoá <c>daily-flow-fail:{yyyy-MM-dd}:{mã}</c>); không đổi schema, tự hết tác dụng khi sang ngày mới.</summary>
public class FlowFailureMarkStore : IFlowFailureMarks
{
    private const int DuplicateKey = 11000;
    private readonly IMongoCollection<JobStateDocument> _collection;

    public FlowFailureMarkStore(IMongoDatabase database)
    {
        _collection = database.GetCollection<JobStateDocument>(WarmupCallBudgetStore.CollectionName);
    }

    public static string KeyFor(DateTime vnDay, string symbol) => $"daily-flow-fail:{vnDay:yyyy-MM-dd}:{symbol}";

    public async Task MarkFailedAsync(DateTime vnDay, string symbol, CancellationToken ct = default)
    {
        var id = KeyFor(vnDay, symbol);
        try
        {
            await _collection.ReplaceOneAsync(d => d.Id == id, new JobStateDocument { Id = id, Calls = 1 }, new ReplaceOptions { IsUpsert = true }, ct);
        }
        catch (MongoWriteException ex) when (ex.WriteError?.Category == ServerErrorCategory.DuplicateKey) { }
        catch (MongoCommandException ex) when (ex.Code == DuplicateKey) { }
    }

    public async Task<IReadOnlySet<string>> GetFailedAsync(DateTime vnDay, IReadOnlyCollection<string> symbols, CancellationToken ct = default)
    {
        if (symbols.Count == 0) return new HashSet<string>(StringComparer.Ordinal);
        var byId = symbols.Distinct(StringComparer.Ordinal).ToDictionary(s => KeyFor(vnDay, s), s => s, StringComparer.Ordinal);
        var ids = byId.Keys.ToList();
        var found = await _collection.Find(d => ids.Contains(d.Id)).Project(d => d.Id).ToListAsync(ct);
        return found.Where(byId.ContainsKey).Select(id => byId[id]).ToHashSet(StringComparer.Ordinal);
    }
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
