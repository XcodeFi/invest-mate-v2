using InvestmentApp.Application.Common.Interfaces;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace InvestmentApp.Infrastructure.Services;

/// <summary>
/// Chạy cảnh báo của người dùng sau mỗi lần job giá (không có bộ lập lịch riêng). Với mỗi người dùng có quy tắc đang bật và còn lên đạn:
/// đánh giá bằng giá vừa lưu, ghi lịch sử cho quy tắc đã bắn (đúng chủ của quy tắc) rồi tắt đạn (bắn MỘT lần, phải đặt lại mới bắn tiếp),
/// và ghi lại mọi lần kiểm tra (kể cả "chưa có giá mới"). Lỗi của một người dùng không làm hỏng người khác hay job giá.
/// </summary>
public class AlertRuleRunner : IAlertRuleRunner
{
    private readonly IAlertRuleRepository _rules;
    private readonly IAlertEvaluationService _evaluation;
    private readonly IAlertHistoryRepository _history;
    private readonly TimeProvider _time;
    private readonly ILogger<AlertRuleRunner> _logger;

    public AlertRuleRunner(IAlertRuleRepository rules, IAlertEvaluationService evaluation, IAlertHistoryRepository history,
        ILogger<AlertRuleRunner> logger, TimeProvider? time = null)
    {
        _rules = rules;
        _evaluation = evaluation;
        _history = history;
        _logger = logger;
        _time = time ?? TimeProvider.System;
    }

    public async Task<AlertRunSummary> RunAsync(CancellationToken cancellationToken = default)
    {
        var armed = (await _rules.GetActiveAsync(cancellationToken)).Where(r => r.IsActive && !r.IsDeleted && r.IsArmed).ToList();
        int users = 0, rules = 0, triggered = 0, stale = 0;

        foreach (var group in armed.GroupBy(r => r.UserId))
        {
            cancellationToken.ThrowIfCancellationRequested();
            users++;
            try
            {
                var results = (await _evaluation.EvaluateAllAsync(group.Key, cancellationToken)).ToDictionary(r => r.AlertRuleId);
                var now = _time.GetUtcNow().UtcDateTime;

                foreach (var rule in group)
                {
                    rules++;
                    if (!results.TryGetValue(rule.Id, out var result)) continue;

                    rule.RecordCheck(now, result.Note);
                    if (result.Note == "stale") stale++;

                    if (result.IsTriggered)
                    {
                        // Lịch sử luôn mang UserId của CHỦ quy tắc, không bao giờ của người dùng đang xử lý khác
                        await _history.AddAsync(new AlertHistory(rule.UserId, rule.Id, rule.AlertType, result.Title, result.Message,
                            rule.PortfolioId, rule.Symbol, result.CurrentValue, result.ThresholdValue), cancellationToken);
                        rule.MarkTriggered();
                        triggered++;
                    }
                    await _rules.UpdateAsync(rule, cancellationToken);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Alert rules run failed for one user; other users are unaffected");
            }
        }

        return new AlertRunSummary(users, rules, triggered, stale);
    }
}
