namespace InvestmentApp.Infrastructure.Services.Flow;

/// <summary>Nguồn dòng tiền chưa có địa chỉ gốc (cấu hình thiếu hoặc hỏng): dừng lượt làm mới êm với ghi chú "not-configured", không ném lỗi hệ thống.</summary>
public sealed class FlowSourceNotConfiguredException : Exception
{
    public FlowSourceNotConfiguredException() : base("CafeF flow source has no base address") { }
}

/// <summary>
/// Đọc địa chỉ gốc CafeF từ cấu hình (<c>ExternalApis:Cafef:BaseUrl</c>). Giá trị đi qua biến môi trường nên hay dính khoảng trắng hoặc dấu nháy; tách riêng để test được
/// và để log nói được LÝ DO nguồn bị tắt mà không bao giờ in giá trị thô.
/// </summary>
public static class CafefSourceConfig
{
    /// <summary><paramref name="reason"/>: "ok" | "missing" | "placeholder" (còn nguyên <c>{...}</c>) | "not-absolute" (không phải URL http/https tuyệt đối).</summary>
    public static bool TryResolveBaseAddress(string? raw, out Uri? uri, out string reason)
    {
        uri = null;
        var value = Clean(raw);
        if (value.Length == 0) { reason = "missing"; return false; }
        if (value.StartsWith('{') && value.EndsWith('}')) { reason = "placeholder"; return false; }
        if (!Uri.TryCreate(value, UriKind.Absolute, out var parsed) || (parsed.Scheme != Uri.UriSchemeHttps && parsed.Scheme != Uri.UriSchemeHttp))
        {
            reason = "not-absolute";
            return false;
        }
        uri = parsed;
        reason = "ok";
        return true;
    }

    /// <summary>Một dòng log khi khởi động: chỉ có host (đã cấu hình) hoặc lý do và độ dài giá trị thô (chưa cấu hình).</summary>
    public static string Describe(string? raw)
        => TryResolveBaseAddress(raw, out var uri, out var reason)
            ? $"CafeF flow source: configured host={uri!.Host}"
            : $"CafeF flow source: NOT configured ({reason}, raw length {raw?.Length ?? 0})";

    private static string Clean(string? raw)
        => (raw ?? string.Empty).Trim().Trim('"', '\'').Trim();
}
