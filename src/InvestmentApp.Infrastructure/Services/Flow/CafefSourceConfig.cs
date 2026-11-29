using System.Globalization;
using System.Text.RegularExpressions;

namespace InvestmentApp.Infrastructure.Services.Flow;

/// <summary>Nguồn dòng tiền chưa có địa chỉ gốc (cấu hình thiếu hoặc hỏng): dừng lượt làm mới êm với ghi chú "not-configured", không ném lỗi hệ thống.</summary>
public sealed class FlowSourceNotConfiguredException : Exception
{
    public FlowSourceNotConfiguredException() : base("CafeF flow source has no base address") { }
}

/// <summary>
/// Đọc địa chỉ gốc CafeF từ cấu hình (<c>ExternalApis:Cafef:BaseUrl</c>). Giá trị đi qua biến môi trường nên hay dính khoảng trắng, dấu nháy (kể cả nháy cong) và ký tự ẩn
/// (BOM, khoảng trắng độ rộng không) khi dán; tách riêng để test được và để log nói được LÝ DO nguồn bị tắt mà không bao giờ in giá trị thô.
/// </summary>
public static partial class CafefSourceConfig
{
    private const string Quotes = "\"'\u201C\u201D\u2018\u2019`";

    [GeneratedRegex("^[A-Za-z0-9.-]+$")]
    private static partial Regex CleanHost();

    /// <summary>
    /// <paramref name="reason"/>: "ok" | "missing" | "placeholder" (còn nguyên <c>{...}</c>) | "not-absolute" (không phải URL http/https tuyệt đối) |
    /// "invalid-host" (host không phải tên DNS thuần ASCII, ví dụ có ký tự ẩn nằm GIỮA host: không được âm thầm vá).
    /// </summary>
    public static bool TryResolveBaseAddress(string? raw, out Uri? uri, out string reason)
        => Resolve(raw, out uri, out reason, out _);

    /// <summary>Một dòng log khi khởi động: chỉ có host (đã cấu hình) hoặc lý do kèm độ dài và số ký tự không ASCII của giá trị thô (chưa cấu hình). Không bao giờ in giá trị.</summary>
    public static string Describe(string? raw)
    {
        if (Resolve(raw, out var uri, out var reason, out var hidden))
            return hidden > 0
                ? $"CafeF flow source: configured host={uri!.Host} (cleaned {hidden} hidden chars)"
                : $"CafeF flow source: configured host={uri!.Host}";
        var nonAscii = (raw ?? string.Empty).Count(c => c > 127);
        return $"CafeF flow source: NOT configured ({reason}, raw length {raw?.Length ?? 0}, non-ascii {nonAscii})";
    }

    private static bool Resolve(string? raw, out Uri? uri, out string reason, out int hiddenStripped)
    {
        uri = null;
        var value = StripEdges(raw ?? string.Empty, out hiddenStripped);
        if (value.Length == 0) { reason = "missing"; return false; }
        if (value.StartsWith('{') && value.EndsWith('}')) { reason = "placeholder"; return false; }
        if (!Uri.TryCreate(value, UriKind.Absolute, out var parsed) || (parsed.Scheme != Uri.UriSchemeHttps && parsed.Scheme != Uri.UriSchemeHttp))
        {
            reason = "not-absolute";
            return false;
        }
        if (Uri.CheckHostName(parsed.Host) != UriHostNameType.Dns || !CleanHost().IsMatch(parsed.Host))
        {
            reason = "invalid-host";
            return false;
        }
        uri = parsed;
        reason = "ok";
        return true;
    }

    /// <summary>Bóc ở HAI ĐẦU: khoảng trắng, ký tự điều khiển, ký tự định dạng (BOM, ZWSP, ZWNJ, ZWJ, word joiner) và dấu nháy, theo bất kỳ thứ tự nào. Ký tự ở giữa không bị đụng tới.</summary>
    private static string StripEdges(string s, out int hidden)
    {
        var start = 0;
        var end = s.Length;
        hidden = 0;
        while (start < end && IsEdgeNoise(s[start], ref hidden)) start++;
        while (end > start && IsEdgeNoise(s[end - 1], ref hidden)) end--;
        return s[start..end];
    }

    private static bool IsEdgeNoise(char c, ref int hidden)
    {
        var cat = char.GetUnicodeCategory(c);
        if (cat is UnicodeCategory.Format or UnicodeCategory.Control) { hidden++; return true; }
        return char.IsWhiteSpace(c) || Quotes.Contains(c);
    }
}
