using InvestmentApp.Domain.Entities;

namespace InvestmentApp.Application.TradePlans.Services;

/// <summary>
/// Áp mục đích và giả thuyết từ yêu cầu lên kế hoạch. Bỏ trống cả hai thì không làm gì. Gửi lại đúng giá trị đang có thì là no-op
/// (client gửi lại toàn bộ form mỗi lần lưu không được vấp phải khoá của kế hoạch đã khớp); khác đi mà kế hoạch đã khoá thì domain ném lỗi.
/// </summary>
public static class PlanPurposeInput
{
    public static void Apply(TradePlan plan, string? purpose, string? hypothesis)
    {
        if (string.IsNullOrWhiteSpace(purpose) && hypothesis == null) return;

        var target = string.IsNullOrWhiteSpace(purpose) ? plan.Purpose : Parse(purpose);
        var text = target == PlanPurpose.Experiment ? (hypothesis ?? plan.Hypothesis)?.Trim() : null;
        if (text is { Length: 0 }) text = null;

        if (target == plan.Purpose && text == plan.Hypothesis) return;
        plan.SetPurpose(target, text);
    }

    /// <summary>Chỉ nhận đúng tên Core hoặc Experiment (không phân biệt hoa thường). Số ("5", "1") và danh sách ("Core,Experiment") bị từ chối dù Enum.TryParse chịu nhận.</summary>
    public static PlanPurpose Parse(string value)
    {
        var text = value.Trim();
        return text.Length > 0 && text.All(char.IsLetter)
               && Enum.TryParse<PlanPurpose>(text, ignoreCase: true, out var p) && Enum.IsDefined(p)
            ? p
            : throw new ArgumentException("Mục đích không hợp lệ: chỉ nhận Core hoặc Experiment.", nameof(value));
    }
}
