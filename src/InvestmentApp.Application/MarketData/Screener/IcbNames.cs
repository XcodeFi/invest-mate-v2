namespace InvestmentApp.Application.MarketData.Screener;

/// <summary>
/// Tên ngành theo mã <c>icb_group</c> mà 24hmoney trả ở technical-filter (mã 4 chữ số, các cấp khác nhau). Phản hồi technical-filter KHÔNG có tên ngành,
/// và mã của 24hmoney không trùng chuẩn ICB 2019, nên bảng này chỉ chứa các mã ĐÃ ĐỐI CHIẾU với nguồn thật của 24hmoney (<c>group_industry</c> ở
/// <c>/v2/ios/companies/index</c>, cặp icb_code và icb_name). Mã chưa có trong bảng không có tên: không đoán theo chuẩn ICB.
/// Luật đối chiếu: icb_group của mã cổ phiếu mẫu phải BẰNG icb_code trong group_industry của chính cổ phiếu đó, so sánh theo SỐ
/// (<see cref="SameCode"/>): "0001" của technical-filter là dạng đệm 4 chữ số của icb_code "1" (Dầu khí) ở nguồn.
/// Thêm mã mới chỉ khi đã đối chiếu và ghi mã đối chiếu vào <see cref="Verification"/>.
/// </summary>
public static class IcbNames
{
    /// <summary>Mã, tên và mã cổ phiếu dùng để đối chiếu với nguồn (nguồn nói mã đó thuộc ngành đó).</summary>
    public static readonly IReadOnlyList<(string Code, string Name, string VerifiedWith)> Verification = new (string, string, string)[]
    {
        ("0001", "Dầu khí", "BSR: icb_group 0001 = icb_code 1 (đệm 4 chữ số)"),
        ("1000", "Nguyên vật liệu", "finance_indicators của HPG, 29/11/2026"),
        ("2000", "Công nghiệp", "finance_indicators của ACV, 29/11/2026"),
        ("2700", "Hàng & Dịch vụ Công nghiệp", "tệp mẫu finance_indicators (HAH)"),
        ("2770", "Vận tải", "tệp mẫu finance_indicators (HAH)"),
        ("2777", "Kho bãi, hậu cần và bảo dưỡng", "tệp mẫu finance_indicators (HAH)"),
        ("3000", "Hàng Tiêu dùng", "finance_indicators của MCH, 29/11/2026"),
        ("4000", "Dược phẩm và Y tế", "finance_indicators của DHG, 29/11/2026"),
        ("5000", "Dịch vụ Tiêu dùng", "finance_indicators của VPL, 29/11/2026"),
        ("6000", "Viễn thông", "finance_indicators của VGI, 29/11/2026"),
        ("7000", "Tiện ích Cộng đồng", "finance_indicators của GAS, 29/11/2026"),
        ("8000", "Tài chính", "finance_indicators của VIC, 29/11/2026"),
        ("8301", "Ngân hàng", "finance_indicators của VCB, 29/11/2026"),
        ("9000", "Công nghệ Thông tin", "finance_indicators của FPT, 29/11/2026"),
    };

    public static readonly IReadOnlyDictionary<string, string> All = Verification.ToDictionary(v => v.Code, v => v.Name, StringComparer.Ordinal);

    /// <summary>Hai mã là cùng một mã khi cả hai là số nguyên không âm và bằng nhau (bỏ số 0 đệm và khoảng trắng); không phải số thì không bao giờ cùng mã.</summary>
    public static bool SameCode(string? a, string? b)
        => int.TryParse(a?.Trim(), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var x)
           && int.TryParse(b?.Trim(), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var y)
           && x == y;

    /// <summary>Tên ngành của mã, hoặc null khi mã trống hoặc chưa được đối chiếu.</summary>
    public static string? NameOf(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        return All.TryGetValue(code.Trim(), out var name) ? name : null;
    }
}
