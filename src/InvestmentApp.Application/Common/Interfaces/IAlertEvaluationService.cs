namespace InvestmentApp.Application.Common.Interfaces;

/// <summary>
/// Service for evaluating alert rules and generating alerts.
/// </summary>
public interface IAlertEvaluationService
{
    /// <summary>Chỉ các quy tắc ĐÃ BẮN lần này (của đúng <paramref name="userId"/>, đang bật và còn lên đạn).</summary>
    Task<IEnumerable<AlertEvaluationResult>> EvaluateRulesAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>Kết quả của MỌI quy tắc đang bật và còn lên đạn của người dùng (kể cả không bắn, giá cũ, chưa có giá), để job ghi lại lần kiểm tra.</summary>
    Task<IReadOnlyList<AlertEvaluationResult>> EvaluateAllAsync(string userId, CancellationToken cancellationToken = default);
}

public class AlertEvaluationResult
{
    public string AlertRuleId { get; set; } = null!;
    public string AlertType { get; set; } = null!;
    public string Title { get; set; } = null!;
    public string Message { get; set; } = null!;
    public string? PortfolioId { get; set; }
    public string? Symbol { get; set; }
    public decimal? CurrentValue { get; set; }
    public decimal? ThresholdValue { get; set; }
    public bool IsTriggered { get; set; }

    /// <summary><c>ok</c>, <c>stale</c> (giá đã lưu cũ hơn phiên gần nhất), <c>no_price</c> (chưa có giá) hoặc <c>not_applicable</c>.</summary>
    public string Note { get; set; } = "ok";

    /// <summary>Lúc job giá ghi giá dùng để đánh giá (UTC); null khi không dùng giá.</summary>
    public DateTime? PriceFetchedAtUtc { get; set; }
}

public sealed record AlertRunSummary(int Users, int Rules, int Triggered, int Stale);

/// <summary>Chạy các quy tắc cảnh báo của MỌI người dùng có quy tắc đang bật; gọi từ job giá sau khi giá đã được lưu.</summary>
public interface IAlertRuleRunner
{
    Task<AlertRunSummary> RunAsync(CancellationToken cancellationToken = default);
}
