namespace InvestmentApp.Application.JournalEntries.Commands;

/// <summary>
/// Danh sách cảm xúc duy nhất của nhật ký: 7 giá trị tiếng Việt chuẩn, cũng là bộ mà
/// <c>BehavioralAnalysisService</c> so khớp (FOMO/Hào hứng/Tham lam → vào lệnh vì hưng phấn;
/// Sợ hãi/Lo lắng → bán vội) và là bộ chip của trang Dòng thời gian mã.
///
/// Chuẩn hoá ở LÚC GHI (create/update), không phải lúc đọc: nhật ký TradeJournal cũ và client cũ
/// gửi tiếng Anh ("Fearful"), mà so khớp theo chuỗi thì "Fearful" không bao giờ bằng "Sợ hãi" —
/// mẫu hành vi hụt âm thầm, không có lỗi nào lộ ra. Chuỗi lạ bị từ chối (400) thay vì lưu rồi
/// không ai đếm.
///
/// Hợp đồng này được ghi ở docs/adr/0031 (xem ADR cho lý do chọn 7 giá trị và việc không thêm giá trị mới).
/// </summary>
public static class JournalEmotion
{
    public static readonly string[] Canonical =
    {
        "Tự tin", "Bình tĩnh", "Hào hứng", "Lo lắng", "Sợ hãi", "Tham lam", "FOMO"
    };

    // Bí danh → giá trị chuẩn. So khớp không phân biệt hoa/thường, đã Trim.
    private static readonly Dictionary<string, string> Aliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Confident"] = "Tự tin",
        ["Calm"] = "Bình tĩnh",
        ["Excited"] = "Hào hứng",
        ["Hưng phấn"] = "Hào hứng",
        ["Anxious"] = "Lo lắng",
        ["Fearful"] = "Sợ hãi",
        ["Greedy"] = "Tham lam"
    };

    public static readonly string Message =
        $"EmotionalState phải là một trong: {string.Join(", ", Canonical)} (hoặc để trống).";

    /// <summary>
    /// true + giá trị chuẩn nếu hợp lệ; trống/null → true + null (không ghi cảm xúc);
    /// chuỗi lạ → false.
    /// </summary>
    public static bool TryNormalize(string? value, out string? normalized)
    {
        normalized = null;
        if (string.IsNullOrWhiteSpace(value)) return true;

        var v = value.Trim();
        var canonical = Canonical.FirstOrDefault(c => string.Equals(c, v, StringComparison.OrdinalIgnoreCase));
        if (canonical != null) { normalized = canonical; return true; }

        if (Aliases.TryGetValue(v, out var mapped)) { normalized = mapped; return true; }

        return false;
    }

    public static bool IsAllowed(string? value) => TryNormalize(value, out _);

    /// <summary>Dùng sau khi validator đã cho qua: trả giá trị chuẩn hoặc null.</summary>
    public static string? Normalize(string? value)
        => TryNormalize(value, out var n) ? n : throw new ArgumentException(Message, nameof(value));
}
