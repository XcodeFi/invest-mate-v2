namespace InvestmentApp.Application.Interfaces;

/// <summary>
/// Một ngày dòng tiền đã công bố của một mã, gộp từ ba nguồn theo ngày. TẤT CẢ là số CHƯA điều chỉnh (đồng đầy đủ, cổ phiếu, %),
/// không bao giờ nhân với hệ số điều chỉnh giá. Trường <c>null</c> = nguồn đó không có ngày này (KHÔNG phải 0).
/// </summary>
public sealed record DailyFlowBar
{
    public DateTime Date { get; init; }

    public decimal? ForeignBuyVal { get; init; }
    public decimal? ForeignSellVal { get; init; }
    public decimal? ForeignNetVal { get; init; }
    public decimal? ForeignNetQty { get; init; }

    /// <summary>% cổ phiếu khối ngoại đang sở hữu (cuối ngày), ví dụ 24,51 nghĩa là 24,51%.</summary>
    public decimal? ForeignOwnPct { get; init; }

    public decimal? PropBuyVal { get; init; }
    public decimal? PropSellVal { get; init; }

    /// <summary>Tự doanh ròng = mua − bán (nguồn không có trường ròng nên tính ở đây).</summary>
    public decimal? PropNetVal { get; init; }

    public decimal? PutThroughQty { get; init; }
    public decimal? PutThroughVal { get; init; }

    /// <summary>Khớp lệnh (không gồm thoả thuận): mẫu số doanh số, lấy từ nguồn thô chứ không từ giá điều chỉnh.</summary>
    public decimal? MatchedQty { get; init; }
    public decimal? MatchedVal { get; init; }
}

public sealed record FlowPage<T>(IReadOnlyList<T> Rows, int TotalCount);

/// <summary>Khối ngoại một ngày (CafeF GDKhoiNgoai). Giá trị bằng đồng đầy đủ.</summary>
public sealed record ForeignFlowRow(DateTime Date, decimal BuyQty, decimal BuyVal, decimal SellQty, decimal SellVal,
    decimal NetQty, decimal NetVal, decimal? RoomLeftQty, decimal? OwnPct);

/// <summary>Tự doanh một ngày (CafeF GDTuDoanh). Giá trị bằng đồng đầy đủ; nguồn không có trường ròng.</summary>
public sealed record ProprietaryFlowRow(DateTime Date, decimal BuyQty, decimal SellQty, decimal BuyVal, decimal SellVal);

/// <summary>Khớp lệnh và thoả thuận một ngày (CafeF PriceHistory). Giá trị đã đổi từ tỷ đồng sang đồng đầy đủ.</summary>
public sealed record MarketDayRow(DateTime Date, decimal MatchedQty, decimal MatchedVal, decimal PutThroughQty, decimal PutThroughVal);

/// <summary>
/// Nguồn dòng tiền hằng ngày (khối ngoại, tự doanh, thoả thuận). MỖI hàm là ĐÚNG MỘT yêu cầu GET trơn (không đổi StartDate để đào sâu hơn,
/// không thêm header), để người gọi đếm ngân sách theo từng lần gọi. Trang lỗi hay sai dạng là ném lỗi, không bao giờ trả một phần.
/// </summary>
public interface IDailyFlowSource
{
    /// <summary>false khi nguồn chưa có địa chỉ gốc (cấu hình thiếu hoặc hỏng): lượt làm mới phải dừng trước khi đụng tới kho hay ngân sách.</summary>
    bool IsConfigured { get; }

    Task<FlowPage<ForeignFlowRow>> GetForeignPageAsync(string symbol, int pageIndex, int pageSize, CancellationToken ct = default);
    Task<FlowPage<ProprietaryFlowRow>> GetProprietaryPageAsync(string symbol, int pageIndex, int pageSize, CancellationToken ct = default);
    Task<FlowPage<MarketDayRow>> GetMarketDayPageAsync(string symbol, int pageIndex, int pageSize, CancellationToken ct = default);
}

/// <summary>Chuỗi dòng tiền đã lưu bền của một mã.</summary>
public sealed record DailyFlowSeries(string Symbol, DateTime RefreshedAtUtc, IReadOnlyList<DailyFlowBar> Bars)
{
    /// <summary>Ngày cuối có dữ liệu ("dữ liệu dòng tiền đến ngày X"); null khi chưa có ngày nào.</summary>
    public DateTime? DataAsOf => Bars.Count == 0 ? null : Bars.Max(b => b.Date);

    /// <summary>
    /// Dấu "đã lấy đủ lịch sử". Bản ghi cũ không có trường này đọc ra 0 nên được coi là chưa từng lấy đủ và tự lấy lại, không cần ghi tay vào DB
    /// (nguồn từng lặng lẽ chặn cỡ trang nên các mã lấy lần đầu chỉ có khoảng 60 phiên cho khối ngoại và thoả thuận).
    /// </summary>
    public int BackfillVersion { get; init; }
}

/// <summary>Kho bền của chuỗi dòng tiền, mỗi mã một bản ghi, gộp theo ngày khi thêm. Chỉ đọc từ kho này (không gọi nguồn khi đọc).</summary>
public interface IDailyFlowStore
{
    Task<DailyFlowSeries?> GetAsync(string symbol, CancellationToken ct = default);
    Task SaveAsync(DailyFlowSeries series, CancellationToken ct = default);

    /// <summary>Thời điểm làm mới gần nhất của từng mã đã có bản lưu (mã chưa có thì vắng mặt). Không tải các ngày.</summary>
    Task<IReadOnlyDictionary<string, DateTime>> GetRefreshedAtAsync(IReadOnlyCollection<string> symbols, CancellationToken ct = default);

    /// <summary><see cref="DailyFlowSeries.BackfillVersion"/> của từng mã đã có bản lưu (mã chưa có thì vắng mặt; bản ghi thiếu trường thì 0). Không tải các ngày.</summary>
    Task<IReadOnlyDictionary<string, int>> GetBackfillVersionsAsync(IReadOnlyCollection<string> symbols, CancellationToken ct = default);
}

/// <summary>Ngân sách số lần GET tới nguồn dòng tiền mỗi ngày Việt Nam, lưu bền (instance khởi động lại không làm tròn về 0).</summary>
public interface IFlowCallBudget
{
    Task<bool> TryConsumeAsync(DateTime vnDay, int dailyCap, CancellationToken ct = default);

    /// <summary>Số GET đã dùng trong ngày Việt Nam này (chỉ đọc, không trừ gì). Để quyết định có đủ chỗ cho một lần lấy ngược dài hay không.</summary>
    Task<int> GetUsedAsync(DateTime vnDay, CancellationToken ct = default);
}

/// <summary>Các mã cần theo dõi dòng tiền: VN30 cộng mã trong mọi watchlist và vị thế đang mở, tối đa <paramref name="max"/>.</summary>
public interface IFlowTrackedSymbols
{
    Task<IReadOnlyList<string>> GetAsync(int max, CancellationToken ct = default);
}

public sealed record DailyFlowWarmupOutcome(int Symbols, int Calls, string Note);

/// <summary>Lượt làm mới dòng tiền chạy theo job dòng tiền riêng, chỉ sau 15:30 giờ Việt Nam. Mọi lỗi đều không được làm hỏng job gọi nó.</summary>
public interface IDailyFlowWarmup
{
    Task<DailyFlowWarmupOutcome> RunAsync(CancellationToken ct = default);
}
