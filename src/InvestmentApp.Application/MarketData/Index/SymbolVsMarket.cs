using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Screener;

namespace InvestmentApp.Application.MarketData.Index;

/// <summary>
/// "So với thị trường" của một mã: sự kiện đo được trên nến ngày đã căn theo ngày với VN-Index, mỗi số kèm quy tắc cố định. KHÔNG điểm số, KHÔNG xếp hạng, KHÔNG khuyến nghị.
/// Thiếu dữ liệu thì ẩn số (null) kèm lý do và n, không bao giờ in 0 thay cho "không biết".
/// </summary>
public sealed class SymbolVsMarket
{
    public string Symbol { get; init; } = "";

    /// <summary>false khi không so sánh được (xem <see cref="UnavailableCode"/>); beta của nguồn vẫn có thể có vì không phụ thuộc nến chỉ số.</summary>
    public bool Available { get; init; }
    public string? UnavailableReason { get; init; }

    /// <summary><c>market-unavailable</c> | <c>no-stock-data</c> | <c>stock-stale</c>; null khi so sánh được.</summary>
    public string? UnavailableCode { get; init; }

    public MarketBlock Market { get; init; } = new();

    /// <summary>Số phiên mã và VN-Index cùng có nến (nối theo ngày).</summary>
    public int AlignedSessions { get; init; }
    /// <summary>Số lợi suất ngày chồng nhau (= phiên chồng nhau − 1, tối thiểu 0).</summary>
    public int OverlapReturns { get; init; }

    public PeriodReturn Return20 { get; init; } = new();
    public PeriodReturn Return60 { get; init; } = new();
    public BetaFact Beta { get; init; } = new();
    public CorrelationFact Correlation { get; init; } = new();
    public RelativeStrengthFact RelativeStrength20 { get; init; } = new();
    public DownDayFact DownDays { get; init; } = new();

    /// <summary>Một câu bối cảnh theo luật cố định (trạng thái thị trường × sức mạnh tương đối 20 phiên); null khi thiếu một trong hai.</summary>
    public string? Situation { get; init; }
    public string? Disclaimer { get; init; }

    /// <summary>Quy tắc cố định để đọc cạnh các số.</summary>
    public IReadOnlyList<string> Rules { get; init; } = Array.Empty<string>();
}

/// <summary>Trạng thái thị trường lúc so sánh (lấy nguyên từ <see cref="MarketContext"/>).</summary>
public sealed class MarketBlock
{
    public bool Available { get; init; }
    public string? State { get; init; }
    public string? StateLabel { get; init; }
    public string? Banner { get; init; }
    public DateTime? AsOf { get; init; }
}

public sealed class PeriodReturn
{
    public decimal? StockPct { get; init; }
    public decimal? IndexPct { get; init; }
    /// <summary>Mã trừ VN-Index, điểm %.</summary>
    public decimal? DifferencePoints { get; init; }
    /// <summary>"chưa đủ dữ liệu" khi không đủ nến thẳng hàng.</summary>
    public string? Note { get; init; }
}

public sealed class BetaFact
{
    public decimal? Value { get; init; }
    /// <summary>Nguồn của số: beta do nhà cung cấp dữ liệu công bố, KHÔNG tự tính và KHÔNG phải tương quan.</summary>
    public string Source { get; init; } = "";
    public string? Note { get; init; }
}

public sealed class CorrelationFact
{
    /// <summary>Hệ số tương quan Pearson của lợi suất ngày, [-1, 1]; null khi chưa đủ dữ liệu hoặc mã không đổi giá.</summary>
    public decimal? Value { get; init; }
    /// <summary>n: số lợi suất ngày đã dùng (≤ 60), luôn được in.</summary>
    public int Sessions { get; init; }
    public bool Shown { get; init; }
    public string? Note { get; init; }
}

public sealed class RelativeStrengthFact
{
    /// <summary>Đổi của tỷ lệ giá mã / điểm VN-Index qua 20 phiên, %.</summary>
    public decimal? ChangePct { get; init; }
    /// <summary><c>manh-hon</c> | <c>tuong-duong</c> | <c>yeu-hon</c>; null khi chưa đủ dữ liệu.</summary>
    public string? Trend { get; init; }
    public string? TrendLabel { get; init; }
    public string? Note { get; init; }
}

public sealed class DownDayFact
{
    /// <summary>n: số phiên VN-Index giảm hơn 1%, luôn được in.</summary>
    public int Sessions { get; init; }
    public bool Shown { get; init; }
    public decimal? AvgStockReturnPct { get; init; }
    public decimal? AvgIndexReturnPct { get; init; }
    public string? Note { get; init; }
}
