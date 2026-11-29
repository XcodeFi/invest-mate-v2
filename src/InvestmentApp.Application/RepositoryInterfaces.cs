using MediatR;
using System.Threading;
using System.Threading.Tasks;
using InvestmentApp.Domain.Entities;
using InvestmentApp.Domain.ValueObjects;

namespace InvestmentApp.Application.Interfaces;

public interface IRepository<T> where T : class
{
    Task<T?> GetByIdAsync(string id, CancellationToken cancellationToken = default);
    Task<IEnumerable<T>> GetAllAsync(CancellationToken cancellationToken = default);
    Task AddAsync(T entity, CancellationToken cancellationToken = default);
    Task UpdateAsync(T entity, CancellationToken cancellationToken = default);
    Task DeleteAsync(string id, CancellationToken cancellationToken = default);
}

public interface IPortfolioRepository : IRepository<Portfolio>
{
    Task<IEnumerable<Portfolio>> GetByUserIdAsync(string userId, CancellationToken cancellationToken = default);
    Task<Portfolio?> GetByIdWithTradesAsync(string id, CancellationToken cancellationToken = default);
    Task<IReadOnlyDictionary<string, List<string>>> GetIdsByUserIdsAsync(IEnumerable<string> userIds, CancellationToken cancellationToken = default);
}

public interface ITradeRepository : IRepository<Trade>
{
    Task<IEnumerable<Trade>> GetByPortfolioIdAsync(string portfolioId, CancellationToken cancellationToken = default);
    Task<IEnumerable<Trade>> GetByPortfolioIdAndSymbolAsync(string portfolioId, string symbol, CancellationToken cancellationToken = default);
    Task<IEnumerable<Trade>> GetByUserPortfoliosAndSymbolAsync(IEnumerable<string> portfolioIds, string symbol, CancellationToken cancellationToken = default);
    Task<IEnumerable<Trade>> GetByPortfolioIdAndDateRangeAsync(string portfolioId, DateTime from, DateTime to, CancellationToken cancellationToken = default);
    /// <summary>Lệnh của nhiều danh mục trong MỘT truy vấn; <paramref name="from"/> là mốc UTC bắt đầu (gồm), <paramref name="to"/> là mốc UTC của ngày cuối (gồm cả ngày đó).</summary>
    Task<IEnumerable<Trade>> GetByPortfolioIdsAndDateRangeAsync(IEnumerable<string> portfolioIds, DateTime from, DateTime to, CancellationToken cancellationToken = default);
    Task<IEnumerable<Trade>> GetByTradePlanIdAsync(string tradePlanId, CancellationToken cancellationToken = default);
    Task<IReadOnlyDictionary<string, (int Count, DateTime? LastTradeAt)>> GetStatsByPortfolioIdsAsync(IEnumerable<string> portfolioIds, CancellationToken cancellationToken = default);
    Task<DateTime?> GetLastTradeDateByPortfolioIdsAsync(IEnumerable<string> portfolioIds, CancellationToken cancellationToken = default);
}

/// <summary>
/// Tâm trạng tự chấm, một bản ghi cho mỗi (user, ngày lịch VN). Xem ADR-0013.
/// </summary>
public interface IMoodCheckInRepository
{
    Task<MoodCheckIn?> GetByUserAndDateAsync(string userId, string dateKey, CancellationToken cancellationToken = default);

    /// <summary>Các ngày đã chấm của MỘT người dùng trong [fromKey, toKey] (so sánh chuỗi "YYYY-MM-DD", gồm cả hai đầu).</summary>
    Task<IReadOnlyList<MoodCheckIn>> GetByUserAndDateRangeAsync(string userId, string fromDateKey, string toDateKey, CancellationToken cancellationToken = default);

    /// <summary>Ném <see cref="DuplicateMoodCheckInException"/> khi đâm vào unique index (UserId, DateKey).</summary>
    Task AddAsync(MoodCheckIn entity, CancellationToken cancellationToken = default);

    Task UpdateAsync(MoodCheckIn entity, CancellationToken cancellationToken = default);
}

/// <summary>
/// Kế thừa <see cref="InvalidOperationException"/> để middleware map thành 409 chứ không phải 500.
/// </summary>
public class DuplicateMoodCheckInException : InvalidOperationException
{
    public DuplicateMoodCheckInException(string userId, string dateKey, Exception? inner = null)
        : base($"Mood check-in already exists for user {userId} on {dateKey}.", inner)
    {
        UserId = userId;
        DateKey = dateKey;
    }

    public string UserId { get; }
    public string DateKey { get; }
}

/// <summary>
/// Ngày nghỉ giao dịch, một bản ghi cho mỗi (user, ngày). T7/CN không lưu.
/// </summary>
public interface IMarketClosureRepository
{
    Task<IEnumerable<MarketClosure>> GetByUserAndRangeAsync(
        string userId, DateTime fromInclusive, DateTime toInclusive, CancellationToken cancellationToken = default);

    /// <summary>Trả <c>false</c> khi ngày đó đã có — nhập trùng là no-op, không phải lỗi.</summary>
    Task<bool> TryAddAsync(MarketClosure entity, CancellationToken cancellationToken = default);

    /// <summary>Trả <c>false</c> khi không có gì để xoá.</summary>
    Task<bool> DeleteByDateAsync(string userId, DateTime date, CancellationToken cancellationToken = default);

    /// <summary>Ngày nghỉ xa nhất đã nhập — mốc "lịch đã biết tới đâu" cho bản tin.</summary>
    Task<DateTime?> GetLatestDateAsync(string userId, CancellationToken cancellationToken = default);
}

public interface IUserRepository : IRepository<User>
{
    Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);
    Task<IEnumerable<User>> SearchByEmailAsync(string emailQuery, int limit, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<User> Items, long TotalCount)> GetPagedAsync(int page, int pageSize, CancellationToken cancellationToken = default);
}

public interface IImpersonationAuditRepository : IRepository<ImpersonationAudit>
{
    Task<IEnumerable<ImpersonationAudit>> GetActiveByAdminAsync(string adminUserId, CancellationToken cancellationToken = default);
    Task<DateTime?> GetLatestStartedAtByTargetAsync(string targetUserId, CancellationToken cancellationToken = default);
}

public interface IStockPriceRepository : IRepository<StockPrice>
{
    Task<StockPrice?> GetBySymbolAndDateAsync(string symbol, DateTime date, CancellationToken cancellationToken = default);
    Task<IEnumerable<StockPrice>> GetBySymbolAsync(string symbol, DateTime from, DateTime to, CancellationToken cancellationToken = default);
    Task<IEnumerable<StockPrice>> GetLatestPricesAsync(IEnumerable<string> symbols, CancellationToken cancellationToken = default);
    Task UpsertAsync(StockPrice stockPrice, CancellationToken cancellationToken = default);
}

public interface IMarketIndexRepository : IRepository<MarketIndex>
{
    Task<MarketIndex?> GetBySymbolAndDateAsync(string indexSymbol, DateTime date, CancellationToken cancellationToken = default);
    Task<IEnumerable<MarketIndex>> GetBySymbolAsync(string indexSymbol, DateTime from, DateTime to, CancellationToken cancellationToken = default);
    Task UpsertAsync(MarketIndex marketIndex, CancellationToken cancellationToken = default);
}

public interface ICapitalFlowRepository : IRepository<CapitalFlow>
{
    Task<IEnumerable<CapitalFlow>> GetByPortfolioIdAsync(string portfolioId, CancellationToken cancellationToken = default);
    Task<IEnumerable<CapitalFlow>> GetByPortfolioIdAsync(string portfolioId, DateTime from, DateTime to, CancellationToken cancellationToken = default);
    Task<decimal> GetTotalFlowByPortfolioIdAsync(string portfolioId, CancellationToken cancellationToken = default);
}

public interface ICorporateActionRepository : IRepository<CorporateAction>
{
    Task<IEnumerable<CorporateAction>> GetByPortfolioIdAsync(string portfolioId, CancellationToken cancellationToken = default);
    Task<IEnumerable<CorporateAction>> GetByPortfolioIdAndSymbolAsync(string portfolioId, string symbol, CancellationToken cancellationToken = default);
    Task<IEnumerable<CorporateAction>> GetByPortfolioIdsAsync(IEnumerable<string> portfolioIds, CancellationToken cancellationToken = default);
}

public interface IPortfolioSnapshotRepository : IRepository<PortfolioSnapshotEntity>
{
    Task<PortfolioSnapshotEntity?> GetByPortfolioIdAndDateAsync(string portfolioId, DateTime date, CancellationToken cancellationToken = default);
    Task<IEnumerable<PortfolioSnapshotEntity>> GetByPortfolioIdAsync(string portfolioId, DateTime from, DateTime to, CancellationToken cancellationToken = default);
    Task<PortfolioSnapshotEntity?> GetLatestByPortfolioIdAsync(string portfolioId, CancellationToken cancellationToken = default);
    Task UpsertAsync(PortfolioSnapshotEntity snapshot, CancellationToken cancellationToken = default);
}

public interface IRiskProfileRepository : IRepository<RiskProfile>
{
    Task<RiskProfile?> GetByPortfolioIdAsync(string portfolioId, CancellationToken cancellationToken = default);
    Task UpsertAsync(RiskProfile riskProfile, CancellationToken cancellationToken = default);
}

public interface IStopLossTargetRepository : IRepository<StopLossTarget>
{
    Task<IEnumerable<StopLossTarget>> GetByPortfolioIdAsync(string portfolioId, CancellationToken cancellationToken = default);
    Task<StopLossTarget?> GetByTradeIdAsync(string tradeId, CancellationToken cancellationToken = default);
    Task<IEnumerable<StopLossTarget>> GetActiveByUserIdAsync(string userId, CancellationToken cancellationToken = default);
    Task<IEnumerable<StopLossTarget>> GetUntriggeredAsync(CancellationToken cancellationToken = default);
}

public interface IStrategyRepository : IRepository<Strategy>
{
    Task<IEnumerable<Strategy>> GetByUserIdAsync(string userId, CancellationToken cancellationToken = default);
    Task<IEnumerable<Strategy>> GetActiveByUserIdAsync(string userId, CancellationToken cancellationToken = default);
}

public interface ITradeJournalRepository : IRepository<TradeJournal>
{
    Task<TradeJournal?> GetByTradeIdAsync(string tradeId, CancellationToken cancellationToken = default);
    Task<IEnumerable<TradeJournal>> GetByUserIdAsync(string userId, CancellationToken cancellationToken = default);
    Task<IEnumerable<TradeJournal>> GetByPortfolioIdAsync(string portfolioId, CancellationToken cancellationToken = default);
}

public interface ITradePlanRepository : IRepository<TradePlan>
{
    Task<IEnumerable<TradePlan>> GetByUserIdAsync(string userId, CancellationToken cancellationToken = default);
    Task<TradePlan?> GetByTradeIdAsync(string tradeId, CancellationToken cancellationToken = default);
    Task<IEnumerable<TradePlan>> GetActiveByUserIdAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>Kế hoạch đang cần giá của MỌI người dùng (Sẵn sàng hoặc Đang chạy, chưa xoá): để job giá lấy giá cả những mã chưa có giao dịch.</summary>
    Task<IEnumerable<TradePlan>> GetOpenForPricesAsync(CancellationToken cancellationToken = default);
    Task<TradePlan?> GetActiveByPortfolioAndSymbolAsync(string portfolioId, string symbol, CancellationToken cancellationToken = default);
    Task<IEnumerable<TradePlan>> GetAdvancedInProgressAsync(CancellationToken cancellationToken = default);
    Task<IEnumerable<TradePlan>> GetExecutedByUserIdAsync(string userId, CancellationToken cancellationToken = default);
    Task<IEnumerable<TradePlan>> GetReviewedByUserIdAsync(string userId, CancellationToken cancellationToken = default);
    Task<IEnumerable<TradePlan>> GetReviewedByUserIdAndTimeHorizonAsync(string userId, TimeHorizon horizon, CancellationToken cancellationToken = default);

    /// <summary>
    /// Kế hoạch mà stop-loss còn hiệu lực: <c>Ready</c>, <c>InProgress</c>, <c>Executed</c>.
    /// Loại <c>Draft</c> — kế hoạch nháp không được làm im cảnh báo cho vị thế thật đang hở.
    /// </summary>
    Task<IEnumerable<TradePlan>> GetOpenByPortfolioIdAsync(string portfolioId, CancellationToken cancellationToken = default);
}

public interface IAlertRuleRepository : IRepository<AlertRule>
{
    Task<IEnumerable<AlertRule>> GetByUserIdAsync(string userId, CancellationToken cancellationToken = default);
    Task<IEnumerable<AlertRule>> GetActiveByUserIdAsync(string userId, CancellationToken cancellationToken = default);
    Task<IEnumerable<AlertRule>> GetActiveAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Ghi kết quả một lần đánh giá CHỈ khi quy tắc vẫn đúng như lúc được đánh giá (cùng ngưỡng, điều kiện và trạng thái lên đạn, chưa bị tắt hay xoá):
    /// ghi có điều kiện thay cho ghi đè cả tài liệu, nên người dùng sửa quy tắc giữa lúc job chạy không bị ghi đè và quy tắc đặt lại không bắn hai lần.
    /// Trả false khi quy tắc đã đổi (hoặc không còn): không ghi gì.
    /// </summary>
    Task<bool> TryApplyEvaluationAsync(string id, decimal expectedThreshold, string expectedCondition, bool expectedIsArmed,
        AlertEvaluationState state, CancellationToken cancellationToken = default);
}

/// <summary>Kết quả một lần đánh giá để ghi vào quy tắc: mốc và ghi chú lần kiểm tra, mốc bắn (null = không đổi) và trạng thái lên đạn sau đó.</summary>
public sealed record AlertEvaluationState(DateTime CheckedAt, string Note, DateTime? LastTriggeredAt, bool IsArmed);

public interface IAlertHistoryRepository : IRepository<AlertHistory>
{
    Task<IEnumerable<AlertHistory>> GetByUserIdAsync(string userId, CancellationToken cancellationToken = default);
    Task<IEnumerable<AlertHistory>> GetByUserIdAndSymbolAsync(string userId, string symbol, DateTime? from = null, DateTime? to = null, CancellationToken cancellationToken = default);
    Task<IEnumerable<AlertHistory>> GetUnreadByUserIdAsync(string userId, CancellationToken cancellationToken = default);
    Task<int> GetUnreadCountAsync(string userId, CancellationToken cancellationToken = default);
    Task<IEnumerable<AlertHistory>> GetByAlertRuleIdAsync(string alertRuleId, string alertType, CancellationToken cancellationToken = default);
}

public interface IExchangeRateRepository : IRepository<ExchangeRate>
{
    Task<ExchangeRate?> GetLatestAsync(string baseCurrency, string targetCurrency, CancellationToken cancellationToken = default);
    Task<IEnumerable<ExchangeRate>> GetAllLatestAsync(string baseCurrency, CancellationToken cancellationToken = default);
    Task UpsertAsync(ExchangeRate rate, CancellationToken cancellationToken = default);
}

public interface IBacktestRepository : IRepository<Backtest>
{
    Task<IEnumerable<Backtest>> GetByUserIdAsync(string userId, CancellationToken cancellationToken = default);
    Task<IEnumerable<Backtest>> GetPendingAsync(CancellationToken cancellationToken = default);
}

public interface IDailyRoutineRepository : IRepository<DailyRoutine>
{
    Task<DailyRoutine?> GetByUserIdAndDateAsync(string userId, DateTime date, CancellationToken cancellationToken = default);
    Task<DailyRoutine?> GetAnyByUserIdAndDateAsync(string userId, DateTime date, CancellationToken cancellationToken = default);
    Task<IEnumerable<DailyRoutine>> GetByUserIdRangeAsync(string userId, DateTime from, DateTime to, CancellationToken cancellationToken = default);
    Task<DailyRoutine?> GetLatestByUserIdAsync(string userId, CancellationToken cancellationToken = default);
    Task HardDeleteAsync(string id, CancellationToken cancellationToken = default);
}

public interface IWatchlistRepository : IRepository<Watchlist>
{
    Task<IEnumerable<Watchlist>> GetByUserIdAsync(string userId, CancellationToken cancellationToken = default);
    Task<Watchlist?> GetDefaultByUserIdAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ghi đè có điều kiện: chỉ ghi khi bản đang lưu vẫn ở đúng <paramref name="expectedVersion"/> (Version đã đọc, TRƯỚC khi sửa). Trả false khi ai đó đã ghi xen vào
    /// (bản của ta cũ), để người gọi đọc lại và áp dụng lại thay vì ghi đè mất thay đổi của người kia. <see cref="IRepository{T}.UpdateAsync"/> thì ghi đè vô điều kiện.
    /// </summary>
    Task<bool> TryUpdateAsync(Watchlist entity, int expectedVersion, CancellationToken cancellationToken = default);
}

public interface IRoutineTemplateRepository : IRepository<RoutineTemplate>
{
    Task<IEnumerable<RoutineTemplate>> GetAllForUserAsync(string userId, CancellationToken cancellationToken = default);
    Task<IEnumerable<RoutineTemplate>> GetBuiltInAsync(CancellationToken cancellationToken = default);
}

public interface IJournalEntryRepository : IRepository<JournalEntry>
{
    Task<IEnumerable<JournalEntry>> GetByUserIdAndSymbolAsync(string userId, string symbol, DateTime? from = null, DateTime? to = null, CancellationToken cancellationToken = default);
    Task<IEnumerable<JournalEntry>> GetByUserIdAsync(string userId, CancellationToken cancellationToken = default);
    Task<IEnumerable<JournalEntry>> GetByTradeIdAsync(string tradeId, CancellationToken cancellationToken = default);
}

public interface IMarketEventRepository : IRepository<MarketEvent>
{
    Task<IEnumerable<MarketEvent>> GetBySymbolAsync(string symbol, DateTime? from = null, DateTime? to = null, CancellationToken cancellationToken = default);
}

public interface IAiSettingsRepository : IRepository<Domain.Entities.AiSettings>
{
    Task<Domain.Entities.AiSettings?> GetByUserIdAsync(string userId, CancellationToken cancellationToken = default);
    Task<Domain.Entities.AiSettings?> GetByUserIdIncludingDeletedAsync(string userId, CancellationToken cancellationToken = default);
}

public interface IApiKeyRepository : IRepository<ApiKey>
{
    Task<IEnumerable<ApiKey>> GetByUserIdAsync(string userId, CancellationToken cancellationToken = default);
    Task<ApiKey?> GetByHashAsync(string keyHash, CancellationToken cancellationToken = default);
}

public interface IFinancialProfileRepository : IRepository<FinancialProfile>
{
    /// <summary>Lấy profile của user, null nếu chưa tồn tại. Loại bỏ soft-deleted records.</summary>
    Task<FinancialProfile?> GetByUserIdAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>Lấy profile kể cả đã soft-deleted — dùng trong Upsert để restore thay vì tạo mới (unique index trên UserId).</summary>
    Task<FinancialProfile?> GetByUserIdIncludingDeletedAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>Upsert atomic: insert nếu chưa có, update nếu có. Dùng trong handler khi không chắc entity đã tồn tại.</summary>
    Task UpsertAsync(FinancialProfile profile, CancellationToken cancellationToken = default);
}

public interface IFeeCalculationService
{
    Money CalculateTransactionFee(Money transactionAmount, bool isBuy, bool isListed = true, SecurityType securityType = SecurityType.Stock);
    Money CalculateSecuritiesTax(Money transactionAmount, SecurityType securityType, bool isBuy);
    Money CalculateTransferFee(Money transferAmount, SecurityType securityType);
    Money CalculateCustodyFee(int stockCount, int bondCount, int months = 1);
    Money CalculateVAT(Money baseAmount, string serviceType);
    Money CalculateAnnualManagementFee(Money portfolioValue);
    TradingFeesSummary GetFeesSummary(Money transactionAmount, SecurityType securityType, bool isBuy, bool isListed = true);
}

public interface IFeeConfiguration
{
    IReadOnlyList<TransactionFeeTier> TransactionFeeTiers { get; }
    decimal UnlistedStockFee { get; }
    decimal ListedBondFee { get; }
    decimal UnlistedBondFee { get; }
    decimal PersonalIncomeTax { get; }
    decimal StockTransferTax { get; }
    decimal BondTransferTax { get; }
    decimal MinTransferFee { get; }
    decimal MonthlyStockCustodyFee { get; }
    decimal MonthlyBondCustodyFee { get; }
    decimal VATRate { get; }
    IReadOnlyList<string> VATApplicableServices { get; }
    decimal AnnualManagementFee { get; }
    decimal MinManagementFee { get; }
    string LastUpdated { get; }
    string Source { get; }
}

public class TransactionFeeTier
{
    public decimal MinValue { get; set; }
    public decimal MaxValue { get; set; }
    public decimal BuyFee { get; set; }
    public decimal SellFee { get; set; }
}

public class TradingFeesSummary
{
    public Money TransactionAmount { get; set; } = new Money(0, "VND");
    public Money TransactionFee { get; set; } = new Money(0, "VND");
    public Money Tax { get; set; } = new Money(0, "VND");
    public Money SubtotalFees { get; set; } = new Money(0, "VND");
    public Money VAT { get; set; } = new Money(0, "VND");
    public Money TotalFees { get; set; } = new Money(0, "VND");
    public Money NetAmount { get; set; } = new Money(0, "VND");
    public string FeeConfigSource { get; set; } = string.Empty;
    public string LastUpdated { get; set; } = string.Empty;
    public SecurityType SecurityType { get; set; } = SecurityType.Stock;
    public bool IsListed { get; set; } = true;
    public bool IsBuy { get; set; } = true;
}
