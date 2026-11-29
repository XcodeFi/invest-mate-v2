using InvestmentApp.Application.Interfaces;
using InvestmentApp.Domain.Entities;
using MongoDB.Driver;

namespace InvestmentApp.Infrastructure.Repositories;

public class AlertRuleRepository : IAlertRuleRepository
{
    private readonly IMongoCollection<AlertRule> _collection;

    public AlertRuleRepository(IMongoDatabase database)
    {
        _collection = database.GetCollection<AlertRule>("alert_rules");

        var userIndex = Builders<AlertRule>.IndexKeys.Ascending(r => r.UserId);
        _collection.Indexes.CreateOne(new CreateIndexModel<AlertRule>(userIndex));

        var activeIndex = Builders<AlertRule>.IndexKeys.Combine(
            Builders<AlertRule>.IndexKeys.Ascending(r => r.IsActive),
            Builders<AlertRule>.IndexKeys.Ascending(r => r.IsDeleted)
        );
        _collection.Indexes.CreateOne(new CreateIndexModel<AlertRule>(activeIndex));
    }

    public async Task<AlertRule?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        return await _collection.Find(r => r.Id == id && !r.IsDeleted).FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IEnumerable<AlertRule>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await _collection.Find(r => !r.IsDeleted).ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<AlertRule>> GetByUserIdAsync(string userId, CancellationToken cancellationToken = default)
    {
        return await _collection.Find(r => r.UserId == userId && !r.IsDeleted)
            .SortByDescending(r => r.CreatedAt).ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<AlertRule>> GetActiveByUserIdAsync(string userId, CancellationToken cancellationToken = default)
    {
        return await _collection.Find(r => r.UserId == userId && r.IsActive && !r.IsDeleted)
            .ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<AlertRule>> GetActiveAsync(CancellationToken cancellationToken = default)
    {
        return await _collection.Find(r => r.IsActive && !r.IsDeleted)
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(AlertRule entity, CancellationToken cancellationToken = default)
    {
        await _collection.InsertOneAsync(entity, null, cancellationToken);
    }

    public async Task UpdateAsync(AlertRule entity, CancellationToken cancellationToken = default)
    {
        await _collection.ReplaceOneAsync(r => r.Id == entity.Id, entity, cancellationToken: cancellationToken);
    }

    /// <summary>Ghi có điều kiện bằng một lệnh $set trên bộ lọc Id + ngưỡng + điều kiện + lên đạn (+ còn bật, chưa xoá); phần Mongo này là mã dán, không có test đơn vị.</summary>
    public async Task<bool> TryApplyEvaluationAsync(string id, decimal expectedThreshold, string expectedCondition, bool expectedIsArmed,
        AlertEvaluationState state, CancellationToken cancellationToken = default)
    {
        var b = Builders<AlertRule>.Filter;
        var filter = b.Eq(r => r.Id, id) & b.Eq(r => r.Threshold, expectedThreshold) & b.Eq(r => r.Condition, expectedCondition)
                     & b.Eq(r => r.IsActive, true) & b.Eq(r => r.IsDeleted, false);
        // Tài liệu cũ không có trường IsArmed (đọc ra true): khớp cả khi vắng mặt
        filter &= expectedIsArmed
            ? b.Or(b.Eq(r => r.IsArmed, true), b.Exists(r => r.IsArmed, false))
            : b.Eq(r => r.IsArmed, false);

        var u = Builders<AlertRule>.Update;
        var update = u.Set(r => r.LastCheckedAt, state.CheckedAt).Set(r => r.LastCheckNote, state.Note).Set(r => r.IsArmed, state.IsArmed);
        if (state.LastTriggeredAt.HasValue) update = update.Set(r => r.LastTriggeredAt, state.LastTriggeredAt.Value).Set(r => r.UpdatedAt, state.LastTriggeredAt.Value);

        var result = await _collection.UpdateOneAsync(filter, update, cancellationToken: cancellationToken);
        return result.ModifiedCount > 0 || result.MatchedCount > 0;
    }

    public async Task DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        var update = Builders<AlertRule>.Update
            .Set(r => r.IsDeleted, true)
            .Set(r => r.UpdatedAt, DateTime.UtcNow);
        await _collection.UpdateOneAsync(r => r.Id == id, update, cancellationToken: cancellationToken);
    }
}
