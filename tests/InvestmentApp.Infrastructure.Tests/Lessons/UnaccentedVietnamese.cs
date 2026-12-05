using System.Text.RegularExpressions;

namespace InvestmentApp.Infrastructure.Tests.Lessons;

/// <summary>
/// Bắt từ tiếng Việt thường gặp bị viết KHÔNG dấu (CLAUDE.md: mọi chữ hiển thị phải có dấu đầy đủ). Danh sách là từ không dấu phổ biến mà
/// không trùng từ tiếng Anh/thuật ngữ; không thay được rà bằng mắt nhưng chặn lỗi hay gặp nhất.
/// </summary>
internal static class UnaccentedVietnamese
{
    // Từ gần như CHỈ xuất hiện khi chữ Việt bị bỏ dấu (không có nghĩa nào khác khi viết trần).
    private static readonly HashSet<string> Strong = new()
    {
        "khong", "duoc", "nguoi", "cua", "gi", "va", "nhung", "nhu", "cac", "voi", "lenh", "rui", "neu", "hoc", "hoach", "dich", "phien",
        "thoi", "quen", "nhiem", "cuoi", "tuan", "truong", "giam", "gioi", "mot", "lai", "von", "tien", "nhan", "han", "bai",
    };

    // Từ trần vẫn là tiếng Việt hợp lệ ("thua", "mua", "hoa", "ngay"...) hoặc quá ngắn: chỉ tính khi đi cùng một từ chắc chắn.
    private static readonly HashSet<string> Weak = new()
    {
        "ban", "co", "so", "la", "ke", "ro", "lo", "den", "cho", "mua", "tri", "gia", "thua", "hoa", "thang", "trang", "ngay", "trong", "hang", "nay", "danh", "giao", "dung", "muc", "tinh",
    };

    // Chỉ những từ KHÔNG mơ hồ làm tín hiệu đơn lẻ; từ mơ hồ chỉ tính khi đi kèm một từ chắc chắn khác trong cùng câu.
    public static IReadOnlyList<string> Find(string text)
    {
        var ascii = Regex.Matches(text, @"[A-Za-zÀ-ỹ]+").Select(m => m.Value).Where(t => t.All(ch => ch < 128)).Select(t => t.ToLowerInvariant()).ToList();
        var strong = ascii.Where(Strong.Contains).ToList();
        var weak = ascii.Where(Weak.Contains).ToList();
        // Hai từ chắc chắn, hoặc một từ chắc chắn cộng một từ yếu, là dấu hiệu câu bỏ dấu; một từ lẻ thì có thể là chữ trần hợp lệ hoặc tiếng Anh.
        if (strong.Count >= 2) return strong;
        if (strong.Count == 1 && weak.Count >= 1) return strong.Concat(weak).ToList();
        return Array.Empty<string>();
    }
}
