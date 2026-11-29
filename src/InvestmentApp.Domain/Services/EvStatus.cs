using InvestmentApp.Domain.Entities;

namespace InvestmentApp.Domain.Services;

/// <summary>Kế hoạch đã qua cổng kỳ vọng lúc chốt như thế nào (dữ liệu có sẵn: Estimate, EvGateReason, EvGateSkipped).</summary>
public enum EvStatus
{
    /// <summary>EV &gt; 0 lúc khoá ước lượng: qua cổng, không cần lý do. Một lý do cũ còn trên kế hoạch (ghi lúc EV ≤ 0 rồi kịch bản được sửa khi đang Sẵn sàng) là lỗi thời: kế hoạch vào lệnh với EV &gt; 0 nên vẫn là Passed.</summary>
    Passed,

    /// <summary>EV ≤ 0 hoặc chưa ước lượng LÚC KHOÁ và người dùng đã ghi lý do (có <c>EvGateReason</c> không trống).</summary>
    Overridden,

    /// <summary>Vào lệnh không qua cổng: lúc khớp đầu EV ≤ 0 hoặc chưa ước lượng và không có lý do (<c>EvGateSkipped</c>).</summary>
    Skipped,

    /// <summary>Không có dữ liệu cổng: kế hoạch cũ (trước khi có ước lượng và cổng), không có Estimate và không có cờ nào.</summary>
    NoGateData
}

public static class EvStatusClassifier
{
    /// <summary>
    /// Phân loại theo EV lúc khoá, thứ tự cố định: bỏ qua cổng (<c>EvGateSkipped</c>, đã dựa trên EV lúc khớp đầu), rồi qua cổng (<c>Estimate.EvR &gt; 0</c>),
    /// rồi vượt cổng có lý do (<c>EvGateReason</c> không trống, tức EV ≤ 0 hoặc chưa ước lượng), còn lại là không có dữ liệu.
    /// </summary>
    public static EvStatus Classify(TradePlan plan)
    {
        if (plan.EvGateSkipped) return EvStatus.Skipped;
        if (plan.Estimate?.EvR is > 0m) return EvStatus.Passed;
        if (!string.IsNullOrWhiteSpace(plan.EvGateReason)) return EvStatus.Overridden;
        return EvStatus.NoGateData;
    }
}
