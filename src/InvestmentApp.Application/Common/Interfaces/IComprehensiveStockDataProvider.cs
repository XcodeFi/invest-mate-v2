namespace InvestmentApp.Application.Interfaces;

/// <summary>
/// Provider for comprehensive stock data used in AI analysis reports.
/// Aggregates financial indicators, company details, income statements,
/// peer comparison, news/events, and macro data from 24hmoney APIs.
/// </summary>
public interface IComprehensiveStockDataProvider
{
    Task<ComprehensiveStockData?> GetComprehensiveDataAsync(string symbol, CancellationToken ct = default);

    /// <summary>
    /// Như <see cref="GetComprehensiveDataAsync"/> nhưng KÈM lỗi từng khối ngay cả khi không có dữ liệu để trả (cả hai phần lõi hỏng thì dữ liệu là null).
    /// Dành cho sổ sức khoẻ provider (ADR-0027): lệch hợp đồng toàn phần là ca phải ra tiếng nhất, nên lỗi không được mất cùng với kết quả null.
    /// </summary>
    Task<ComprehensiveFetch> GetComprehensiveFetchAsync(string symbol, CancellationToken ct = default);
}

/// <summary>Dữ liệu (null khi không có gì dùng được) kèm vì sao từng khối không lấy được. Không đi ra DTO nào.</summary>
public sealed record ComprehensiveFetch(ComprehensiveStockData? Data, IReadOnlyDictionary<string, SectionFailureInfo> Failures)
{
    /// <summary>Bọc một kết quả đã có: lỗi lấy từ <see cref="ComprehensiveStockData.SectionFailures"/> (rỗng khi dữ liệu null).</summary>
    public static ComprehensiveFetch Of(ComprehensiveStockData? data)
        => new(data, data?.SectionFailures ?? new Dictionary<string, SectionFailureInfo>());
}

public class ComprehensiveStockData
{
    public string Symbol { get; set; } = null!;

    // Section 1: Company Overview
    public CompanyOverview? Company { get; set; }

    // Section 2: Financial Indicators (P/E, P/B, ROE, ROA, EPS, etc.)
    public FinanceIndicators? Indicators { get; set; }

    // Section 3: Income Statement (quarterly revenue & profit)
    public List<IncomeStatementItem> IncomeStatements { get; set; } = new();

    // Section 4: Peer Comparison
    public List<PeerStock> Peers { get; set; } = new();

    // Section 5: News & Events
    public List<DividendEvent> DividendEvents { get; set; } = new();
    public CompanyPlan? BusinessPlan { get; set; }
    public List<AnalystReport> AnalystReports { get; set; } = new();

    // Section 6: Foreign Trading
    public ForeignTradingSummary? ForeignTrading { get; set; }

    // Section 7: Market Index (VN-Index)
    public MarketIndexSnapshot? MarketIndex { get; set; }

    /// <summary>
    /// Vì sao từng khối không lấy được (khoá = tên khối của provider; chỉ có khối lỗi hoặc rỗng). Chỉ cho tầng query ghi nhận sức khoẻ provider (ADR-0027):
    /// KHÔNG được đưa vào DTO REST hay MCP nào.
    /// </summary>
    public Dictionary<string, SectionFailureInfo> SectionFailures { get; } = new();
}

/// <summary>Loại lỗi và một câu ngắn (không stack trace) của một khối.</summary>
public sealed record SectionFailureInfo(SectionFailure Failure, string? Detail);

public class CompanyOverview
{
    public string? CompanyName { get; set; }
    public string? ShortName { get; set; }
    public string? Exchange { get; set; }
    public string? Industry { get; set; }
    public List<Shareholder> MajorShareholders { get; set; } = new();
    public List<CompanyLeader> Leaders { get; set; } = new();
    public long? ListedShares { get; set; }
    public long? OutstandingShares { get; set; }
    public decimal? FreeFloatRate { get; set; }        // %
}

public class Shareholder
{
    public string? Name { get; set; }
    public decimal Quantity { get; set; }
    public decimal Percentage { get; set; }            // %
}

public class CompanyLeader
{
    public string? Name { get; set; }
    public string? Position { get; set; }
}

public class FinanceIndicators
{
    public decimal? PE { get; set; }
    public decimal? PE4Q { get; set; }
    public decimal? PB { get; set; }
    public decimal? PB4Q { get; set; }
    public decimal? EPS { get; set; }                  // VND
    public decimal? EPS4Q { get; set; }                // VND
    public decimal? ROE { get; set; }                  // %
    public decimal? ROE4Q { get; set; }                // %
    public decimal? ROA { get; set; }                  // %
    public decimal? ROA4Q { get; set; }                // %
    public decimal? MarketCap { get; set; }            // VND (raw)
    public decimal? BookValue { get; set; }            // VND per share
    public decimal? Beta { get; set; }
    public decimal? EvPerEbitda { get; set; }
    public decimal? EvPerEbit { get; set; }
    public decimal? FreeFloatRate { get; set; }        // %
    public decimal? Min52W { get; set; }
    public decimal? Max52W { get; set; }
    public string? IndustryGroup { get; set; }
    public string? AuditFirmName { get; set; }
    public bool? AuditIsBig4 { get; set; }
}

public class IncomeStatementItem
{
    public string? Period { get; set; }                // e.g. "Q1/2025"
    public decimal? Revenue { get; set; }              // tỷ VND
    public decimal? NetProfit { get; set; }            // tỷ VND
    public decimal? GrossProfit { get; set; }          // tỷ VND
}

public class PeerStock
{
    public string? Symbol { get; set; }
    public string? CompanyName { get; set; }
    public decimal? Price { get; set; }
    public decimal? PE { get; set; }
    public decimal? PB { get; set; }
    public decimal? MarketCap { get; set; }            // tỷ VND
    public decimal? ChangePercent { get; set; }        // %
}

public class DividendEvent
{
    public string? EventType { get; set; }             // "cash", "stock", etc.
    public string? Description { get; set; }
    public string? ExDate { get; set; }
    public string? PayDate { get; set; }
    public decimal? Value { get; set; }
}

public class CompanyPlan
{
    public int? Year { get; set; }
    public int? Quarter { get; set; }                  // kỳ luỹ kế của cột "thực hiện"
    public List<CompanyPlanTarget> Targets { get; set; } = new();
}

public class CompanyPlanTarget
{
    public string? Label { get; set; }                 // nhãn do nguồn đặt, VD "Doanh thu"
    public decimal? Planned { get; set; }              // tỷ VND
    public decimal? Actual { get; set; }               // tỷ VND, luỹ kế tới Quarter
    public decimal? PercentComplete { get; set; }      // %
}

public class AnalystReport
{
    public string? Title { get; set; }
    public string? Source { get; set; }
    public string? PublishDate { get; set; }
    public string? Summary { get; set; }
}

/// <summary>
/// Tổng hợp giao dịch khối ngoại theo giá trị (tỷ VND).
/// Nguồn không còn trả chuỗi theo ngày — chỉ còn diễn biến trong phiên và các mức tổng hợp,
/// nên không dựng lại được lịch sử nhiều ngày từ đây.
/// </summary>
public class ForeignTradingSummary
{
    public decimal? TodayBuyValue { get; set; }
    public decimal? TodaySellValue { get; set; }
    public decimal? WeekBuyValue { get; set; }
    public decimal? WeekSellValue { get; set; }
    public decimal? MonthBuyValue { get; set; }
    public decimal? MonthSellValue { get; set; }

    public decimal? TodayNetValue => Net(TodayBuyValue, TodaySellValue);
    public decimal? WeekNetValue => Net(WeekBuyValue, WeekSellValue);
    public decimal? MonthNetValue => Net(MonthBuyValue, MonthSellValue);

    private static decimal? Net(decimal? buy, decimal? sell)
        => buy is null && sell is null ? null : (buy ?? 0) - (sell ?? 0);
}

public class MarketIndexSnapshot
{
    public decimal? Value { get; set; }
    public decimal? Change { get; set; }
    public decimal? ChangePercent { get; set; }
    public int? Advances { get; set; }
    public int? Declines { get; set; }
    public int? NoChange { get; set; }
    public decimal? TotalVolume { get; set; }          // triệu CP
    public decimal? TotalValue { get; set; }           // tỷ VND
    public decimal? ForeignBuyValue { get; set; }      // tỷ VND
    public decimal? ForeignSellValue { get; set; }     // tỷ VND
}
