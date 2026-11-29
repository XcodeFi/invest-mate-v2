using System.Text.Json;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Valuation;

namespace InvestmentApp.Infrastructure.Services.Valuation;

/// <summary>
/// Đọc báo cáo kết quả kinh doanh theo quý của 24hmoney (<c>/v1/ios/company/financial-report?view=2&amp;period=2</c>): <c>data.headers[{year, quarter}]</c>
/// và <c>data.rows[{key, values[]}]</c>, đơn vị TỶ đồng, mới nhất trước. Lấy đúng hai hàng theo KHOÁ (không theo tên, nguồn viết hoa không nhất quán):
/// <c>isa3</c> = doanh thu thuần, <c>isa20</c> = lợi nhuận sau thuế TNDN. Hàng vắng (ví dụ báo cáo ngân hàng dùng khoá khác) cho số null,
/// không bao giờ 0. Cột năm (quý 0) bị bỏ. Sai dạng là ném <see cref="FormatException"/>.
/// </summary>
public static class IncomeReportParser
{
    public const string RevenueKey = "isa3";
    public const string NetProfitKey = "isa20";

    /// <summary>Doanh nghiệp phi tài chính: LNST ở <c>isa20</c>; ngân hàng và chứng khoán: <c>isa22</c> (đo 29/11/2026 trên FPT, VCB, SSI). Ưu tiên theo thứ tự này.</summary>
    private static readonly string[] NetProfitKeys = { NetProfitKey, "isa22" };

    /// <summary>Doanh thu: <c>isa3</c> (doanh nghiệp và chứng khoán) hoặc <c>total_revenue</c> "Tổng doanh thu" (ngân hàng).</summary>
    private static readonly string[] RevenueKeys = { RevenueKey, "total_revenue" };

    public static IReadOnlyList<QuarterlyIncome> Parse(string json) => ParseReport(json).Quarters;

    public static IncomeHistory ParseReport(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) throw new FormatException("Thân phản hồi rỗng");
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("status", out var st) || st.ValueKind != JsonValueKind.Number || !st.TryGetInt32(out var code) || code != 200
            || !root.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object
            || !data.TryGetProperty("headers", out var headers) || headers.ValueKind != JsonValueKind.Array
            || !data.TryGetProperty("rows", out var rows) || rows.ValueKind != JsonValueKind.Array)
            throw new FormatException("Báo cáo kết quả kinh doanh sai dạng");

        var (revenue, revenueLabel) = FindRow(rows, RevenueKeys, null);
        // LNST phải là dòng "lợi nhuận sau thuế": chỉ khớp khoá thôi chưa đủ (isa20/isa22 mang nghĩa khác nhau giữa các loại báo cáo).
        var (profit, _) = FindRow(rows, NetProfitKeys, "lợi nhuận sau thuế");

        var result = new List<QuarterlyIncome>();
        var i = 0;
        foreach (var h in headers.EnumerateArray())
        {
            var index = i++;
            if (!h.TryGetProperty("year", out var y) || !y.TryGetInt32(out var year)
                || !h.TryGetProperty("quarter", out var qv) || !qv.TryGetInt32(out var quarter))
                throw new FormatException("Tiêu đề kỳ thiếu năm hoặc quý");
            if (quarter is < 1 or > 4) continue;   // quý 0 = cột cả năm
            result.Add(new QuarterlyIncome(year, quarter, At(revenue, index), At(profit, index)));
        }
        return new IncomeHistory(result, revenueLabel);
    }

    /// <summary>Hàng đầu tiên theo thứ tự khoá ưu tiên (và, nếu có, tên chứa <paramref name="nameContains"/> không phân biệt hoa thường). Trả các giá trị và tên hàng theo nguồn.</summary>
    private static (List<decimal?>? Values, string? Name) FindRow(JsonElement rows, string[] keys, string? nameContains)
    {
        foreach (var key in keys)
            foreach (var r in rows.EnumerateArray())
            {
                if (!r.TryGetProperty("key", out var k) || k.GetString() != key) continue;
                var name = r.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null;
                if (nameContains != null && (name == null || !name.Contains(nameContains, StringComparison.OrdinalIgnoreCase))) continue;
                if (!r.TryGetProperty("values", out var v) || v.ValueKind != JsonValueKind.Array) throw new FormatException($"Hàng {key} thiếu values");
                return (v.EnumerateArray().Select(e => e.ValueKind == JsonValueKind.Number && e.TryGetDecimal(out var d) ? (decimal?)d : null).ToList(), name);
            }
        return (null, null);
    }

    private static decimal? At(List<decimal?>? values, int i) => values != null && i < values.Count ? values[i] : null;
}
