using System.Text.RegularExpressions;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Screener;
using MediatR;

namespace InvestmentApp.Application.MarketData.Queries.ScreenStocks;

/// <summary>
/// Sàng lọc cổ phiếu toàn thị trường theo tiêu chí. Mọi tham số đều tuỳ chọn (null = mặc định trong ADR-0020) và được kẹp về khoảng hợp lý;
/// ngưỡng chỉ được áp trong bộ nhớ lên kho dữ liệu đã đệm, không bao giờ quyết định việc gọi nguồn.
/// </summary>
public class ScreenStocksQuery : IRequest<ScreenerResult>
{
    /// <summary>Danh sách sàn cách nhau bởi dấu phẩy, chỉ nhận HOSE, HNX, UPCOM. Mặc định HOSE,HNX.</summary>
    public string? Floors { get; set; }
    public bool? IncludeUpcom { get; set; }
    public decimal? MinAdtv { get; set; }
    public decimal? MinPrice { get; set; }
    public decimal? MinCap { get; set; }
    public decimal? MinRoe { get; set; }
    public decimal? MaxPe { get; set; }
    public int? MinRs3m { get; set; }
    public bool? SkipQualityLayer { get; set; }
    public bool? IncludeExcluded { get; set; }
    public int? ExcludedSkip { get; set; }
    public int? ExcludedTake { get; set; }
    public string? LookupSymbol { get; set; }

    /// <summary>Chế độ tiêu chí: <c>default</c> (hoặc null) hoặc <c>downturn-value</c> (bỏ tầng xu hướng, thêm "P/E thấp hơn trung vị ngành"). Giá trị khác là lỗi người gọi.</summary>
    public string? Preset { get; set; }
    /// <summary>Lọc theo tính chất (FIFO #21): nhãn cách nhau bởi dấu phẩy, mã phải có MỌI nhãn. Chỉ nhãn tính từ kho (xem <see cref="ScreenerCriteria.AllowedCharacterTags"/>).</summary>
    public string? CharacterTags { get; set; }

    /// <summary>Chủ yêu cầu (từ xác thực, KHÔNG nhận từ đối số): có thì mỗi dòng đạt được gắn cờ InWatchlist theo watchlist của họ.</summary>
    public string? UserId { get; set; }
}

public class ScreenStocksQueryHandler : IRequestHandler<ScreenStocksQuery, ScreenerResult>
{
    private static readonly Regex ValidSymbol = new(@"^[A-Z0-9]{1,10}\z", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private readonly IMarketScreenerService _service;
    private readonly IWatchlistRepository _watchlists;
    private readonly IMarketContextService _marketContext;

    public ScreenStocksQueryHandler(IMarketScreenerService service, IWatchlistRepository watchlists, IMarketContextService marketContext)
    {
        _service = service;
        _watchlists = watchlists;
        _marketContext = marketContext;
    }

    /// <summary>Chỉ nhận đúng <c>default</c> hoặc <c>downturn-value</c> (không phân biệt hoa thường, không cắt khoảng trắng); null là mặc định. Trả true cho chế độ giảm.</summary>
    private static bool ParsePreset(string? preset)
    {
        if (preset is null) return false;
        if (string.Equals(preset, ScreenerCriteria.PresetDefault, StringComparison.OrdinalIgnoreCase)) return false;
        if (string.Equals(preset, ScreenerCriteria.PresetDownturnValue, StringComparison.OrdinalIgnoreCase)) return true;
        throw new ArgumentException($"Chế độ preset \"{preset}\" không hợp lệ. Chỉ nhận default hoặc downturn-value.", nameof(preset));
    }

    public async Task<ScreenerResult> Handle(ScreenStocksQuery request, CancellationToken ct)
    {
        var defaults = new ScreenerCriteria();
        string? lookup = null;
        if (!string.IsNullOrWhiteSpace(request.LookupSymbol))
        {
            lookup = request.LookupSymbol.Trim().ToUpperInvariant();
            if (!ValidSymbol.IsMatch(lookup))
                throw new ArgumentException("Mã tra cứu không hợp lệ: chỉ gồm chữ và số, tối đa 10 ký tự, ví dụ FPT.", nameof(request));
        }

        // Kiểm tham số TRƯỚC khi chạm tới nguồn: tham số sai không được gây ra lần làm mới nào.
        var downturn = ParsePreset(request.Preset);
        var characterTags = ScreenerCriteria.ParseCharacterTags(request.CharacterTags);
        var criteria = new ScreenerCriteria
        {
            Floors = ScreenerCriteria.ParseFloors(request.Floors),
            IncludeUpcom = request.IncludeUpcom ?? defaults.IncludeUpcom,
            MinAdtvBn = request.MinAdtv ?? defaults.MinAdtvBn,
            MinPriceVnd = request.MinPrice ?? defaults.MinPriceVnd,
            MinMarketCapBn = request.MinCap ?? defaults.MinMarketCapBn,
            MinRoe = request.MinRoe ?? defaults.MinRoe,
            MaxPe = request.MaxPe,
            MinRs3m = request.MinRs3m ?? defaults.MinRs3m,
            SkipQualityLayer = request.SkipQualityLayer ?? false,
            SkipTrendLayer = downturn,
            BelowSectorPe = downturn,
            Preset = downturn ? ScreenerCriteria.PresetDownturnValue : null,
            IncludeExcluded = request.IncludeExcluded ?? false,
            ExcludedSkip = request.ExcludedSkip ?? 0,
            ExcludedTake = request.ExcludedTake ?? ScreenerCriteria.DefaultExcludedTake,
            LookupSymbol = lookup,
            CharacterTags = characterTags
        }.Clamped();

        var snapshot = await _service.GetSnapshotAsync(ct);
        // Bối cảnh chỉ để hiển thị và gắn cờ, không loại mã. Kho dữ liệu không dùng được thì không đi tìm VN-Index.
        ScreenerContext? context = null;
        if (snapshot.UnavailableReason == null)
            context = new ScreenerContext(await _marketContext.GetAsync(ct), SectorStrengthCalculator.Compute(snapshot.Rows));
        var result = ScreenerRules.Evaluate(snapshot, criteria, context);

        // Cờ theo người gọi: MỘT lần đọc watchlist của đúng userId từ xác thực. Dòng kết quả là đối tượng mới của lần gọi này nên gắn cờ không làm bẩn kho đệm.
        if (!string.IsNullOrEmpty(request.UserId))
        {
            var inList = (await _watchlists.GetByUserIdAsync(request.UserId, ct))
                .SelectMany(w => w.Items.Select(i => i.Symbol))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (inList.Count > 0)
                foreach (var row in result.Passed.Concat(result.UnverifiedHose))
                    row.InWatchlist = inList.Contains(row.Symbol);
        }
        return result;
    }
}
