using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Valuation;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;

namespace InvestmentApp.Infrastructure.Repositories;

/// <summary>Bản ghi một mã: <c>_id</c> là mã. Số liệu quý (tỷ đồng) của tối đa 8 quý gần nhất, Decimal128; null = nguồn không có.</summary>
public class SymbolIncomeDocument
{
    [BsonId]
    public string Id { get; set; } = null!;

    public string Symbol { get; set; } = null!;

    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime FetchedAt { get; set; }

    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime CheckedAt { get; set; }

    public List<QuarterlyIncomeDocument> Quarters { get; set; } = new();

    /// <summary>Tên dòng doanh thu theo nguồn; bản ghi cũ không có thì null.</summary>
    public string? RevenueLabel { get; set; }

    /// <summary>ok | failed | empty. Bản ghi cũ không có thì null (= ok). failed/empty là bản ghi âm: không có quý, chỉ có CheckedAt.</summary>
    public string? Outcome { get; set; }
}

public class QuarterlyIncomeDocument
{
    public int Year { get; set; }
    public int Quarter { get; set; }

    [BsonRepresentation(BsonType.Decimal128)] public decimal? Revenue { get; set; }
    [BsonRepresentation(BsonType.Decimal128)] public decimal? NetProfit { get; set; }
}

public class SymbolIncomeStore : ISymbolIncomeStore
{
    public const string CollectionName = "symbol_income_quarters";

    private readonly IMongoCollection<SymbolIncomeDocument> _collection;

    public SymbolIncomeStore(IMongoDatabase database)
    {
        _collection = database.GetCollection<SymbolIncomeDocument>(CollectionName);
    }

    public async Task<CachedIncome?> GetAsync(string symbol, CancellationToken ct = default)
    {
        var id = Normalize(symbol);
        var doc = await _collection.Find(d => d.Id == id).FirstOrDefaultAsync(ct);
        return doc == null ? null : ToCached(doc);
    }

    public Task SaveAsync(CachedIncome income, CancellationToken ct = default)
    {
        var doc = ToDocument(income);
        return _collection.ReplaceOneAsync(d => d.Id == doc.Id, doc, new ReplaceOptions { IsUpsert = true }, ct);
    }

    private static string Normalize(string s) => s.ToUpperInvariant().Trim();

    public static SymbolIncomeDocument ToDocument(CachedIncome c)
    {
        var sym = Normalize(c.Symbol);
        return new SymbolIncomeDocument
        {
            Id = sym, Symbol = sym,
            FetchedAt = DateTime.SpecifyKind(c.FetchedAtUtc, DateTimeKind.Utc),
            CheckedAt = DateTime.SpecifyKind(c.CheckedAtUtc, DateTimeKind.Utc),
            Quarters = c.Quarters.OrderByDescending(q => q.Index).Take(8)
                .Select(q => new QuarterlyIncomeDocument { Year = q.Year, Quarter = q.Quarter, Revenue = q.Revenue, NetProfit = q.NetProfit }).ToList(),
            RevenueLabel = c.RevenueLabel,
            Outcome = c.Outcome == IncomeOutcome.Ok ? null : c.Outcome
        };
    }

    public static CachedIncome ToCached(SymbolIncomeDocument d) => new(
        d.Symbol, DateTime.SpecifyKind(d.FetchedAt, DateTimeKind.Utc), DateTime.SpecifyKind(d.CheckedAt, DateTimeKind.Utc),
        d.Quarters.Select(q => new QuarterlyIncome(q.Year, q.Quarter, q.Revenue, q.NetProfit)).ToList(), d.RevenueLabel,
        d.Outcome ?? IncomeOutcome.Ok);
}
