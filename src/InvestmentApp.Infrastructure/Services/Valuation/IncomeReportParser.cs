using System.Text.Json;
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

    public static IReadOnlyList<QuarterlyIncome> Parse(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) throw new FormatException("Thân phản hồi rỗng");
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("status", out var st) || !st.TryGetInt32(out var code) || code != 200
            || !root.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object
            || !data.TryGetProperty("headers", out var headers) || headers.ValueKind != JsonValueKind.Array
            || !data.TryGetProperty("rows", out var rows) || rows.ValueKind != JsonValueKind.Array)
            throw new FormatException("Báo cáo kết quả kinh doanh sai dạng");

        var revenue = Values(rows, RevenueKey);
        var profit = Values(rows, NetProfitKey);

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
        return result;
    }

    private static List<decimal?>? Values(JsonElement rows, string key)
    {
        foreach (var r in rows.EnumerateArray())
        {
            if (!r.TryGetProperty("key", out var k) || k.GetString() != key) continue;
            if (!r.TryGetProperty("values", out var v) || v.ValueKind != JsonValueKind.Array) throw new FormatException($"Hàng {key} thiếu values");
            return v.EnumerateArray().Select(e => e.ValueKind == JsonValueKind.Number && e.TryGetDecimal(out var d) ? (decimal?)d : null).ToList();
        }
        return null;
    }

    private static decimal? At(List<decimal?>? values, int i) => values != null && i < values.Count ? values[i] : null;
}
