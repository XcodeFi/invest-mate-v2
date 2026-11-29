namespace InvestmentApp.Application.MarketData.Screener;

/// <summary>
/// Một dòng của kho dữ liệu toàn thị trường (24hmoney technical-filter). Đơn vị đã chuẩn hoá khi đọc nguồn (xem <c>TechnicalFilterParser</c>):
/// vốn hoá và lợi nhuận tính bằng TỶ đồng, giá bằng đồng, khối lượng bằng cổ phiếu. <c>Rs*</c> là XẾP HẠNG PHÂN VỊ 1–99
/// (99 = mạnh hơn 99% số mã), KHÔNG phải tỉ suất sinh lời.
/// </summary>
public sealed record ScreenerRow(
    string Symbol,
    string Floor,
    string? IcbGroup,
    decimal MarketCapBn,
    decimal PriceVnd,
    decimal? AvgVolume10,
    decimal? Price10Vnd,
    decimal? Pe4Q,
    decimal? Pb4Q,
    decimal? Roe,
    decimal? Roa,
    decimal? ProfitAfterTaxBn,
    int? Rs1m,
    int? Rs3m,
    int? Rs52w,
    decimal? Beta)
{
    /// <summary>Giá trị giao dịch bình quân 10 phiên, tỷ đồng = KL TB 10 phiên × giá TB 10 phiên (rơi về giá hiện tại nếu thiếu).</summary>
    public decimal? AdtvBn
    {
        get
        {
            if (AvgVolume10 is not { } vol || vol < 0) return null;
            var price = Price10Vnd is > 0 ? Price10Vnd.Value : PriceVnd;
            return price > 0 ? vol * price / 1_000_000_000m : null;
        }
    }
}

/// <summary>Một mã nằm trong một danh sách diện đặc biệt của HOSE (cảnh báo, kiểm soát, hạn chế giao dịch, tạm ngừng...).</summary>
public sealed record HoseStatusEntry(string Symbol, string ListName, string Reason, DateTime? AppliedDate);

/// <summary>Mã HOSE đã có thông báo hủy niêm yết.</summary>
public sealed record HoseDelisting(string Symbol, DateTime? CancelDate);

/// <summary>Các danh sách diện đặc biệt và hủy niêm yết của HOSE ở một thời điểm.</summary>
public sealed record HoseLists(IReadOnlyList<HoseStatusEntry> Statuses, IReadOnlyList<HoseDelisting> Delistings);

/// <summary>Một lần lấy kho dữ liệu: các dòng, thời điểm lấy và các danh sách HOSE (null = chưa kiểm được, KHÔNG phải rỗng).</summary>
public sealed class ScreenerSnapshot
{
    public IReadOnlyList<ScreenerRow> Rows { get; init; } = Array.Empty<ScreenerRow>();
    public DateTimeOffset? AsOf { get; init; }
    public bool Stale { get; init; }
    public HoseLists? Hose { get; init; }
    public DateTimeOffset? HoseAsOf { get; init; }
    public bool HoseStale { get; init; }

    /// <summary>Có giá trị khi không có dữ liệu dùng được (chưa lấy được lần nào, hoặc đã cũ quá 48 giờ).</summary>
    public string? UnavailableReason { get; init; }

    public List<string> Notes { get; init; } = new();
}

/// <summary>Tiêu chí sàng lọc. Mặc định là bộ chốt trong ADR-0020; mọi giá trị đi qua <see cref="Clamped"/> trước khi dùng.</summary>
public sealed class ScreenerCriteria
{
    public static readonly string[] AllowedFloors = { "HOSE", "HNX", "UPCOM" };

    public IReadOnlyList<string> Floors { get; init; } = new[] { "HOSE", "HNX" };
    public bool IncludeUpcom { get; init; }
    public decimal MinAdtvBn { get; init; } = 5m;
    public decimal MinPriceVnd { get; init; } = 5_000m;
    public decimal MinMarketCapBn { get; init; } = 1_000m;
    public decimal MinRoe { get; init; } = 12m;

    /// <summary>Trần P/E; mặc định TẮT (null): P/E cao không phải lý do loại ngầm định.</summary>
    public decimal? MaxPe { get; init; }

    /// <summary>Xếp hạng sức mạnh 3 tháng tối thiểu (P1–P99, trong toàn bộ mã niêm yết); 50 = trung vị.</summary>
    public int MinRs3m { get; init; } = 50;

    public bool SkipQualityLayer { get; init; }

    /// <summary>Bỏ tầng 3 (xu hướng) bằng cờ tường minh, KHÔNG bằng MinRs3m = 0 (ngưỡng vẫn kẹp ở 1–99). Chỉ chế độ <see cref="PresetDownturnValue"/> đặt cờ này.</summary>
    public bool SkipTrendLayer { get; init; }

    /// <summary>Thêm điều kiện "P/E thấp hơn trung vị ngành" (trung vị trên tập cố định, P/E &gt; 0, từ 15 mã). Chỉ chế độ <see cref="PresetDownturnValue"/> đặt cờ này.</summary>
    public bool BelowSectorPe { get; init; }

    /// <summary>Tên chế độ đang dùng (<see cref="PresetDownturnValue"/>) hoặc null cho tiêu chí mặc định; chỉ để phản hồi lại cho người gọi.</summary>
    public string? Preset { get; init; }

    public const string PresetDefault = "default";
    public const string PresetDownturnValue = "downturn-value";

    public bool IncludeExcluded { get; init; }
    public int ExcludedSkip { get; init; }
    public int ExcludedTake { get; init; } = DefaultExcludedTake;
    public string? LookupSymbol { get; init; }

    /// <summary>Lọc theo tính chất (FIFO #21): mã phải có MỌI nhãn đã chọn. Chỉ các nhãn tính được từ kho đã có (<see cref="AllowedCharacterTags"/>); trống = không lọc.</summary>
    public IReadOnlyList<string> CharacterTags { get; init; } = Array.Empty<string>();

    /// <summary>Nhãn dùng để lọc danh sách: chỉ nhãn tính từ chính kho sàng lọc, KHÔNG gồm nhãn cần gọi nguồn từng mã (tăng trưởng, cổ tức).</summary>
    public static readonly string[] AllowedCharacterTags =
        { "cyclical", "defensive", "bank", "beta-high", "beta-low", "size-small", "size-mid", "size-large", "value-vs-industry" };

    public static IReadOnlyList<string> ParseCharacterTags(string? csv)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(csv)) return result;
        foreach (var part in csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var tag = part.ToLowerInvariant();
            if (!AllowedCharacterTags.Contains(tag))
                throw new ArgumentException($"Nhãn tính chất \"{part}\" không hợp lệ. Chỉ nhận: {string.Join(", ", AllowedCharacterTags)} (cách nhau bởi dấu phẩy).", nameof(csv));
            if (!result.Contains(tag)) result.Add(tag);
        }
        return result;
    }

    public const int DefaultExcludedTake = 100;
    public const int MaxExcludedTake = 200;

    /// <summary>Chỉ nhận đúng các giá trị HOSE, HNX, UPCOM (không phân biệt hoa thường, bỏ trùng); giá trị khác là lỗi người gọi.</summary>
    public static IReadOnlyList<string> ParseFloors(string? csv)
    {
        if (string.IsNullOrWhiteSpace(csv)) return new[] { "HOSE", "HNX" };
        var result = new List<string>();
        foreach (var part in csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var floor = part.ToUpperInvariant();
            if (!AllowedFloors.Contains(floor))
                throw new ArgumentException($"Sàn \"{part}\" không hợp lệ. Chỉ nhận HOSE, HNX, UPCOM (cách nhau bởi dấu phẩy), ví dụ HOSE,HNX.", nameof(csv));
            if (!result.Contains(floor)) result.Add(floor);
        }
        return result.Count == 0 ? new[] { "HOSE", "HNX" } : result;
    }

    /// <summary>Đưa mọi ngưỡng về khoảng hợp lý: giá trị vô lý (âm, quá lớn) không bao giờ làm hỏng lần lọc hay đòi thêm dữ liệu nguồn.</summary>
    public ScreenerCriteria Clamped() => new()
    {
        Floors = Floors.Select(f => f.ToUpperInvariant()).Where(f => AllowedFloors.Contains(f)).Distinct().ToArray(),
        IncludeUpcom = IncludeUpcom,
        MinAdtvBn = Math.Clamp(MinAdtvBn, 0m, 10_000m),
        MinPriceVnd = Math.Clamp(MinPriceVnd, 0m, 1_000_000m),
        MinMarketCapBn = Math.Clamp(MinMarketCapBn, 0m, 10_000_000m),
        MinRoe = Math.Clamp(MinRoe, -100m, 100m),
        MaxPe = MaxPe is { } pe ? Math.Clamp(pe, 0m, 1_000m) : null,
        MinRs3m = Math.Clamp(MinRs3m, 1, 99),
        SkipQualityLayer = SkipQualityLayer,
        SkipTrendLayer = SkipTrendLayer,
        BelowSectorPe = BelowSectorPe,
        Preset = Preset,
        IncludeExcluded = IncludeExcluded,
        ExcludedSkip = Math.Max(0, ExcludedSkip),
        ExcludedTake = Math.Clamp(ExcludedTake, 1, MaxExcludedTake),
        LookupSymbol = string.IsNullOrWhiteSpace(LookupSymbol) ? null : LookupSymbol.Trim().ToUpperInvariant(),
        CharacterTags = CharacterTags.Select(t => t.ToLowerInvariant()).Where(t => AllowedCharacterTags.Contains(t)).Distinct().ToArray()
    };
}

/// <summary>Một mã vượt qua bộ lọc. Cố ý KHÔNG có điểm số hay thứ hạng: danh sách chỉ là tập thoả tiêu chí.</summary>
public sealed class ScreenerPassedRow
{
    public string Symbol { get; init; } = "";
    public string Floor { get; init; } = "";
    public string? Sector { get; init; }
    /// <summary>Tên ngành của mã ICB (chỉ các mã đã đối chiếu với nguồn 24hmoney); null khi chưa có tên: không đoán.</summary>
    public string? SectorName { get; init; }
    public decimal? AdtvBn { get; init; }
    public decimal MarketCapBn { get; init; }
    public decimal PriceVnd { get; init; }
    public decimal? Roe { get; init; }
    public decimal? Pe { get; init; }
    public int? Rs3m { get; init; }

    /// <summary>Trung vị RS3T của ngành của mã (tập cố định); null khi ngành ít mã hoặc chưa có bối cảnh.</summary>
    public decimal? SectorMedianRs3m { get; init; }

    /// <summary>Số mã có RS3T trong ngành của mã (mẫu số của trung vị); null khi chưa có bối cảnh.</summary>
    public int? SectorN { get; init; }

    /// <summary>Trung vị P/E 4 quý của ngành (tập cố định, chỉ P/E &gt; 0); chỉ có ở chế độ "P/E thấp hơn trung vị ngành", không thì null.</summary>
    public decimal? SectorMedianPe { get; init; }

    /// <summary>Số mã có P/E dương trong ngành (mẫu số của trung vị P/E); chỉ có ở chế độ "P/E thấp hơn trung vị ngành".</summary>
    public int? SectorPeN { get; init; }

    /// <summary>Lý do đạt (vượt từng tầng nào).</summary>
    public List<string> Reasons { get; init; } = new();

    /// <summary>Cờ biến động (dựa trên xếp hạng tương đối): chỉ để người dùng cân nhắc, KHÔNG loại mã.</summary>
    public List<string> Flags { get; init; } = new();

    /// <summary>Ghi chú riêng của dòng, ví dụ chưa kiểm được danh sách cảnh báo HNX.</summary>
    public List<string> Notes { get; init; } = new();

    /// <summary>Mã đã nằm trong một watchlist của CHÍNH người gọi. Điền sau khi lọc, trên dòng kết quả của lần gọi này (không phải trên kho đệm dùng chung); không có người gọi thì luôn false.</summary>
    public bool InWatchlist { get; set; }

    /// <summary>So với nhóm ngành cấp 1 của mã (P/E 4 quý, P/B, ROE, vốn hoá), tính từ chính kho dữ liệu: không thêm lệnh gọi. Vị trí là số đo, không phải điểm hay kết luận.</summary>
    public InvestmentApp.Application.MarketData.Valuation.IndustryComparison? Industry { get; init; }

    /// <summary>Tính chất của mã theo quy tắc (chu kỳ, phòng thủ, ngân hàng, beta, quy mô, giá trị so ngành), tính từ chính kho: không thêm lệnh gọi. Mỗi nhãn kèm quy tắc và số làm căn cứ; không phải khuyến nghị.</summary>
    public InvestmentApp.Application.MarketData.Character.CharacterProfile? Character { get; init; }
}

public sealed class ScreenerExcludedRow
{
    public string Symbol { get; init; } = "";
    public string Floor { get; init; } = "";
    public string Reason { get; init; } = "";
}

public sealed class ScreenerSectorCount
{
    /// <summary>Tên ngành của mã (khoá của từ điển); null khi chưa có tên.</summary>
    public string? Name { get; set; }
    public int Passed { get; set; }
    public int Excluded { get; set; }
}

/// <summary>Kết quả tra "Vì sao mã X không có?".</summary>
public sealed class ScreenerLookup
{
    public string Symbol { get; init; } = "";

    /// <summary><c>passed</c>, <c>unverified_hose</c>, <c>excluded</c> hoặc <c>not_in_universe</c>.</summary>
    public string State { get; init; } = "";
    public string? Reason { get; init; }
}

public sealed class ScreenerResult
{
    public const string DisclaimerText = "Danh sách lọc theo tiêu chí, không phải khuyến nghị mua. Dữ liệu từ nguồn công khai không chính thức, có thể trễ. Cờ dựa trên xếp hạng tương đối, không phải đánh giá rủi ro. Bối cảnh và cờ bối cảnh dựa trên quy tắc cố định và xếp hạng tương đối, không phải dự báo.";

    /// <summary><c>ok</c>, <c>stale</c> (đang dùng dữ liệu cũ vì làm mới lỗi) hoặc <c>unavailable</c> (không có dữ liệu dùng được).</summary>
    public string Status { get; init; } = "ok";
    public bool Stale { get; init; }
    public DateTimeOffset? AsOf { get; init; }
    public DateTimeOffset? HoseListsAsOf { get; init; }
    public bool HoseListsStale { get; init; }
    public string? Reason { get; init; }
    public int UniverseCount { get; init; }

    public List<ScreenerPassedRow> Passed { get; init; } = new();

    /// <summary>Mã HOSE qua mọi tầng nhưng chưa kiểm được danh sách diện đặc biệt/hủy niêm yết: KHÔNG nằm trong <see cref="Passed"/>.</summary>
    public List<ScreenerPassedRow> UnverifiedHose { get; init; } = new();

    public Dictionary<string, int> ExcludedCounts { get; init; } = new();
    public Dictionary<string, ScreenerSectorCount> SectorCounts { get; init; } = new();

    /// <summary>Số mã chỉ bị loại bởi tầng chất lượng/trần P/E trong khi xu hướng và thanh khoản đạt ("loại vì định giá/chất lượng nhưng xu hướng tốt"). Null ở chế độ bỏ tầng xu hướng (không có nghĩa).</summary>
    public int? TradeoffCount { get; init; }

    /// <summary>Chế độ đã áp dụng (<c>downturn-value</c>); null với tiêu chí mặc định.</summary>
    public string? Preset { get; init; }

    /// <summary>Lời nhắc cố định của chế độ (danh sách theo dõi, không phải tín hiệu mua); null với tiêu chí mặc định.</summary>
    public string? PresetNote { get; init; }

    public const string DownturnValueNote = "Rẻ có thể rẻ hơn nữa. Đây là danh sách theo dõi, không phải tín hiệu mua.";

    /// <summary>Bối cảnh VN-Index (chỉ hiển thị, không loại mã); null khi kho dữ liệu không dùng được.</summary>
    public MarketContext? MarketContext { get; init; }

    /// <summary>Bảng sức mạnh nhóm ngành trên tập cố định; null khi kho dữ liệu không dùng được.</summary>
    public SectorStrengthSummary? Sectors { get; init; }

    public int? ExcludedTotal { get; init; }
    public List<ScreenerExcludedRow>? Excluded { get; init; }
    public ScreenerLookup? Lookup { get; init; }
    public List<string> Notes { get; init; } = new();
    public string Disclaimer { get; init; } = DisclaimerText;

    /// <summary>Ghi chú cố định về độ thô của so sánh ngành (xem <c>passed[].industry</c>).</summary>
    public string IndustryNote { get; init; } = InvestmentApp.Application.MarketData.Valuation.ValuationPicture.GranularityNote;
}

/// <summary>Bối cảnh đi kèm một lần lọc: do người gọi tính (VN-Index và bảng ngành), bộ luật chỉ đọc để gắn cờ. Null = không có bối cảnh, không cờ bối cảnh nào được gắn.</summary>
public sealed record ScreenerContext(MarketContext Market, SectorStrengthSummary Sectors);
