namespace InvestmentApp.Application.MarketData.Scenarios;

/// <summary>Khoá các trạng thái kịch bản. Dùng chung cho bộ dò, bộ back-test và số liệu lịch sử.</summary>
public static class ScenarioKeys
{
    public const string Breakout20 = "breakout-20";
    public const string Breakout55 = "breakout-55";
    public const string FailedBreakout = "failed-breakout";
    public const string Breakdown20 = "breakdown-20";
    public const string BearTrap = "bear-trap";

    /// <summary>Thứ tự cố định khi hai kịch bản cùng tuổi.</summary>
    public static readonly IReadOnlyList<string> All = new[] { BearTrap, FailedBreakout, Breakout55, Breakout20, Breakdown20 };
}

/// <summary>
/// Một kịch bản đang xảy ra tại phiên cuối. Cố ý KHÔNG có điểm số, xác suất, dự đoán hay phán quyết: chỉ là trạng thái đo được từ nến, kèm mức làm kịch bản sai.
/// </summary>
public sealed class ScenarioState
{
    /// <summary>breakout-20 | breakout-55 | failed-breakout | breakdown-20 | bear-trap.</summary>
    public string Key { get; init; } = "";
    public string TitleVi { get; init; } = "";
    /// <summary>Số phiên kể từ phiên tín hiệu (vượt đỉnh, thủng đáy, hoặc phiên quay lại/lấy lại), 0 đến 5.</summary>
    public int AgeSessions { get; init; }
    /// <summary>"0" (đúng phiên tín hiệu) hoặc "1-5": nhóm tuổi của số liệu lịch sử có điều kiện.</summary>
    public string Bucket { get; init; } = "0";
    public DateTime SignalDate { get; init; }
    /// <summary>Đỉnh (pivot) hoặc đáy (hỗ trợ) 20 hoặc 55 phiên trước phiên phá vỡ.</summary>
    public decimal Level { get; init; }
    /// <summary>Mức làm kịch bản sai; cũng là mức cắt lỗ của mô phỏng lịch sử (một con số duy nhất cho thẻ và back-test).</summary>
    public decimal InvalidationLevel { get; init; }
    public string InvalidationRule { get; init; } = "";
    public string Definition { get; init; } = "";
    /// <summary>Số phiên còn lại trong cửa sổ theo dõi 5 phiên (vượt đỉnh, thủng đáy); null với bẫy tăng và bẫy giảm.</summary>
    public int? SessionsLeftInWindow { get; init; }
}

/// <summary>Kết quả dò: các kịch bản đang xảy ra (tối đa 2, mới nhất trước) hoặc lý do không có kịch bản.</summary>
public sealed class ScenarioDetection
{
    public List<ScenarioState> States { get; init; } = new();
    /// <summary>insufficient-history | unadjusted | stale | no-scenario; null khi có ít nhất một kịch bản.</summary>
    public string? Reason { get; init; }
    public string? ReasonText { get; init; }
}
