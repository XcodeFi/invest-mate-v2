using System.Globalization;
using System.Text.Json;
using InvestmentApp.Application.Interfaces;

namespace InvestmentApp.Infrastructure.Services.Flow;

/// <summary>
/// Đọc ba điểm cuối ajax không tài liệu của CafeF (<c>datahistory/GDKhoiNgoai|GDTuDoanh|PriceHistory.ashx</c>). Đơn vị đã đo trên bản chụp thật:
/// GDKhoiNgoai và GDTuDoanh trả ĐỒNG ĐẦY ĐỦ và số cổ phiếu; PriceHistory trả giá trị khớp lệnh và thoả thuận bằng TỶ đồng
/// (đổi sang đồng ở đây, một nơi duy nhất). Ngày dạng dd/MM/yyyy. Mỗi hàm là tất cả-hoặc-không: thiếu trường bắt buộc, sai ngày,
/// <c>Success</c> khác true hay sai dạng là ném lỗi (<see cref="FormatException"/> hoặc <see cref="JsonException"/>), không bao giờ trả một phần.
/// </summary>
public static class CafefFlowParser
{
    private const decimal Billion = 1_000_000_000m;

    public static FlowPage<ForeignFlowRow> ParseForeign(string body)
    {
        using var doc = Open(body);
        var data = doc.RootElement.GetProperty("Data");
        var rows = Array(data, "Data").Select(e => new ForeignFlowRow(
            Date(e, "Ngay"), Num(e, "KLMua"), Num(e, "GtMua"), Num(e, "KLBan"), Num(e, "GtBan"),
            Num(e, "KLGDRong"), Num(e, "GTDGRong"), OptNum(e, "RoomConLai"), OptNum(e, "DangSoHuu"))).ToList();
        return new FlowPage<ForeignFlowRow>(rows, Total(data, rows.Count));
    }

    public static FlowPage<ProprietaryFlowRow> ParseProprietary(string body)
    {
        using var doc = Open(body);
        var data = doc.RootElement.GetProperty("Data");
        var list = data.GetProperty("Data").GetProperty("ListDataTudoanh");
        if (list.ValueKind != JsonValueKind.Array) throw new FormatException("ListDataTudoanh không phải mảng");
        var rows = list.EnumerateArray().Select(e => new ProprietaryFlowRow(
            Date(e, "Date"), Num(e, "KLcpMua"), Num(e, "KlcpBan"), Num(e, "GtMua"), Num(e, "GtBan"))).ToList();
        return new FlowPage<ProprietaryFlowRow>(rows, Total(data, rows.Count));
    }

    public static FlowPage<MarketDayRow> ParseMarketDay(string body)
    {
        using var doc = Open(body);
        var data = doc.RootElement.GetProperty("Data");
        var rows = Array(data, "Data").Select(e => new MarketDayRow(
            Date(e, "Ngay"), Num(e, "KhoiLuongKhopLenh"), Num(e, "GiaTriKhopLenh") * Billion,
            Num(e, "KLThoaThuan"), Num(e, "GtThoaThuan") * Billion)).ToList();
        return new FlowPage<MarketDayRow>(rows, Total(data, rows.Count));
    }

    private static JsonDocument Open(string body)
    {
        if (string.IsNullOrWhiteSpace(body)) throw new FormatException("Thân phản hồi rỗng");
        JsonDocument doc;
        try { doc = JsonDocument.Parse(body); }
        catch (JsonException) { throw; }
        try
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("Success", out var ok) || ok.ValueKind != JsonValueKind.True
                || !root.TryGetProperty("Data", out var data) || data.ValueKind != JsonValueKind.Object)
                throw new FormatException("Phản hồi không có Success = true và Data");
            return doc;
        }
        catch { doc.Dispose(); throw; }
    }

    private static IEnumerable<JsonElement> Array(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var arr) || arr.ValueKind != JsonValueKind.Array)
            throw new FormatException($"Thiếu mảng {name}");
        return arr.EnumerateArray().ToList();
    }

    private static int Total(JsonElement data, int fallback)
        => data.TryGetProperty("TotalCount", out var t) && t.ValueKind == JsonValueKind.Number && t.TryGetInt32(out var n) ? n : fallback;

    private static DateTime Date(JsonElement e, string name)
    {
        if (!e.TryGetProperty(name, out var v) || v.ValueKind != JsonValueKind.String
            || !DateTime.TryParseExact(v.GetString(), "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
            throw new FormatException($"Ngày {name} không đọc được");
        return d;
    }

    private static decimal Num(JsonElement e, string name)
    {
        if (!e.TryGetProperty(name, out var v) || v.ValueKind != JsonValueKind.Number || !v.TryGetDecimal(out var d))
            throw new FormatException($"Thiếu số {name}");
        return d;
    }

    private static decimal? OptNum(JsonElement e, string name)
        => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDecimal(out var d) ? d : null;
}
