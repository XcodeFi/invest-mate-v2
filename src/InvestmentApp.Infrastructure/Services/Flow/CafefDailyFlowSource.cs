using System.Text.RegularExpressions;
using InvestmentApp.Application.Interfaces;

namespace InvestmentApp.Infrastructure.Services.Flow;

/// <summary>
/// Nguồn dòng tiền hằng ngày từ ajax không tài liệu của CafeF. Mỗi hàm là ĐÚNG MỘT GET trơn: không thêm header, User-Agent hay Referer,
/// StartDate/EndDate luôn rỗng (đã đo: đổi StartDate không kéo được thêm lịch sử, nên không bao giờ thử đào sâu bằng cách đó).
/// Địa chỉ gốc lấy từ cấu hình <c>ExternalApis:Cafef:BaseUrl</c> (placeholder trong appsettings). Phản hồi không phải 2xx là ném
/// <see cref="HttpRequestException"/>; người gọi coi đó là "nguồn đang trục trặc" và dừng lượt.
/// </summary>
public class CafefDailyFlowSource : IDailyFlowSource
{
    private static readonly Regex SymbolPattern = new("^[A-Z0-9]{3,10}$", RegexOptions.Compiled);

    private readonly HttpClient _http;

    public CafefDailyFlowSource(HttpClient http) => _http = http;

    public bool IsConfigured => _http.BaseAddress != null;

    public async Task<FlowPage<ForeignFlowRow>> GetForeignPageAsync(string symbol, int pageIndex, int pageSize, CancellationToken ct = default)
        => CafefFlowParser.ParseForeign(await GetAsync("GDKhoiNgoai", symbol, pageIndex, pageSize, ct));

    public async Task<FlowPage<ProprietaryFlowRow>> GetProprietaryPageAsync(string symbol, int pageIndex, int pageSize, CancellationToken ct = default)
        => CafefFlowParser.ParseProprietary(await GetAsync("GDTuDoanh", symbol, pageIndex, pageSize, ct));

    public async Task<FlowPage<MarketDayRow>> GetMarketDayPageAsync(string symbol, int pageIndex, int pageSize, CancellationToken ct = default)
        => CafefFlowParser.ParseMarketDay(await GetAsync("PriceHistory", symbol, pageIndex, pageSize, ct));

    /// <summary>Mã hợp lệ để gọi nguồn: 3 đến 10 ký tự chữ hoa hoặc số (sau khi cắt khoảng trắng và đổi hoa).</summary>
    public static bool IsValidSymbol(string? symbol) => SymbolPattern.IsMatch((symbol ?? "").Trim().ToUpperInvariant());

    /// <summary>Đường dẫn tương đối của một yêu cầu; công khai để test khoá đúng dạng URL đã đo.</summary>
    public static string BuildPath(string endpoint, string symbol, int pageIndex, int pageSize)
    {
        var s = (symbol ?? "").Trim().ToUpperInvariant();
        if (!IsValidSymbol(s)) throw new ArgumentException("Mã không hợp lệ", nameof(symbol));
        if (pageIndex < 1) throw new ArgumentOutOfRangeException(nameof(pageIndex));
        if (pageSize < 1) throw new ArgumentOutOfRangeException(nameof(pageSize));
        return $"du-lieu/ajax/pagenew/datahistory/{endpoint}.ashx?Symbol={s}&StartDate=&EndDate=&PageIndex={pageIndex}&PageSize={pageSize}";
    }

    private async Task<string> GetAsync(string endpoint, string symbol, int pageIndex, int pageSize, CancellationToken ct)
    {
        if (_http.BaseAddress == null) throw new FlowSourceNotConfiguredException();
        using var response = await _http.GetAsync(BuildPath(endpoint, symbol, pageIndex, pageSize), ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(ct);
    }
}
