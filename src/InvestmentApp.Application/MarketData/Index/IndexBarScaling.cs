using InvestmentApp.Application.Interfaces;

namespace InvestmentApp.Application.MarketData.Index;

/// <summary>
/// Quy tắc chia hệ số của nguồn cho nến VN-Index, MỘT chỗ duy nhất. Nguồn trả điểm chỉ số nhân <see cref="ProviderPriceScale"/> (cùng hệ số với cổ phiếu, ví dụ 1.653.900 cho 1653,9 điểm).
/// Mọi đường phục vụ nến chỉ số (bối cảnh thị trường, so sánh mã với thị trường, endpoint lịch sử giá, chuỗi chỉ báo) đi qua <see cref="ToPoints"/>: ngoài khoảng hợp lý
/// [<see cref="MinPlausiblePoints"/>, <see cref="MaxPlausiblePoints"/>] điểm thì trả null (đóng, không đoán), để đổi hệ số ở nguồn thành "chưa có dữ liệu" thay vì một mức chỉ số sai.
/// Không chia ở phía giao diện.
/// </summary>
public static class IndexBarScaling
{
    public const decimal ProviderPriceScale = 1000m;
    public const decimal MinPlausiblePoints = 200m;
    public const decimal MaxPlausiblePoints = 5000m;

    /// <summary>Mã chỉ số cần chia hệ số. Chỉ VN-Index (các chỉ số khác chưa có đường phục vụ nến).</summary>
    public static bool IsIndexSymbol(string? symbol)
    {
        var s = (symbol ?? string.Empty).Trim();
        return s.Equals("VNINDEX", StringComparison.OrdinalIgnoreCase) || s.Equals("VN-INDEX", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Nến đã chia hệ số (bản sao mới, không đổi đầu vào), giữ nguyên thứ tự và khối lượng; null khi rỗng, mọi nến đóng cửa không dương, hoặc đóng cửa của nến MỚI NHẤT sau khi chia nằm ngoài khoảng hợp lý.
    /// </summary>
    public static List<StockPriceData>? ToPoints(IReadOnlyList<StockPriceData>? raw)
    {
        if (raw == null || raw.Count == 0) return null;

        var latest = raw.Where(b => b.Close > 0).OrderByDescending(b => b.Date).FirstOrDefault();
        if (latest == null) return null;

        var close = latest.Close / ProviderPriceScale;
        if (close < MinPlausiblePoints || close > MaxPlausiblePoints) return null;

        return raw.Select(b => new StockPriceData
        {
            Symbol = b.Symbol, Date = b.Date, Volume = b.Volume, IsAdjusted = b.IsAdjusted, AdjustedAsOf = b.AdjustedAsOf,
            Open = b.Open / ProviderPriceScale, High = b.High / ProviderPriceScale, Low = b.Low / ProviderPriceScale, Close = b.Close / ProviderPriceScale
        }).ToList();
    }
}
