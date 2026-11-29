using InvestmentApp.Domain.Entities;

namespace InvestmentApp.Domain.Services;

/// <summary>Kế hoạch đã qua cổng kỳ vọng lúc chốt như thế nào (dữ liệu có sẵn: Estimate, EvGateReason, EvGateSkipped).</summary>
public enum EvStatus
{
    /// <summary>EV &gt; 0 lúc khoá ước lượng: qua cổng, không cần lý do.</summary>
    Passed,

    /// <summary>EV ≤ 0 hoặc chưa ước lượng nhưng người dùng ghi lý do để chuyển Sẵn sàng (có <c>EvGateReason</c>).</summary>
    Overridden,

    /// <summary>Vào lệnh không qua cổng: lúc khớp đầu EV ≤ 0 hoặc chưa ước lượng và không có lý do (<c>EvGateSkipped</c>).</summary>
    Skipped,

    /// <summary>Không có dữ liệu cổng: kế hoạch cũ (trước khi có ước lượng và cổng), không có Estimate và không có cờ nào.</summary>
    NoGateData
}

public static class EvStatusClassifier
{
    /// <summary>Phân loại theo thứ tự cố định: bỏ qua cổng, rồi vượt cổng có lý do, rồi qua cổng (EV &gt; 0), còn lại là không có dữ liệu.</summary>
    public static EvStatus Classify(TradePlan plan)
    {
        if (plan.EvGateSkipped) return EvStatus.Skipped;
        if (!string.IsNullOrWhiteSpace(plan.EvGateReason)) return EvStatus.Overridden;
        if (plan.Estimate?.EvR is > 0m) return EvStatus.Passed;
        return EvStatus.NoGateData;
    }
}
