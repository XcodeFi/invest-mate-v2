using InvestmentApp.Application.Common.Interfaces;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace InvestmentApp.Infrastructure.Services;

/// <summary>
/// Chạy cảnh báo của người dùng sau mỗi lần job giá (không có bộ lập lịch riêng). Với mỗi người dùng có quy tắc đang bật và còn lên đạn:
/// đánh giá bằng giá vừa lưu, ghi lịch sử cho quy tắc đã bắn (đúng chủ của quy tắc) rồi tắt đạn (bắn MỘT lần, phải đặt lại mới bắn tiếp); tắt đạn GIÀNH trước bằng ghi có điều kiện,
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
                    if (result.Note == "stale") stale++;

                    // Ghi có điều kiện theo đúng ngưỡng, điều kiện và trạng thái lên đạn đã được đánh giá: người dùng sửa hay đặt lại quy tắc
                    // giữa lúc job chạy thì bộ lọc trượt, không bị ghi đè và không bắn hai lần.
                    var (threshold, condition, wasArmed) = (rule.Threshold, rule.Condition, rule.IsArmed);

                    if (!result.IsTriggered)
                    {
                        if (!await _rules.TryApplyEvaluationAsync(rule.Id, threshold, condition, wasArmed,
                                new AlertEvaluationState(now, result.Note, null, wasArmed), cancellationToken))
                        {
                            _logger.LogInformation("Alert rule {RuleId} changed during the run; its check result was skipped", rule.Id);
                            continue;
                        }
                        rule.RecordCheck(now, result.Note);
                        continue;
                    }

                    // Bắn: GIÀNH quyền bắn (tắt đạn có điều kiện) TRƯỚC, chỉ ghi lịch sử khi giành được
                    if (!await _rules.TryApplyEvaluationAsync(rule.Id, threshold, condition, wasArmed,
                            new AlertEvaluationState(now, result.Note, now, false), cancellationToken))
                    {
                        _logger.LogInformation("Alert rule {RuleId} changed or was already fired during the run; no history written, the next run evaluates its current state", rule.Id);
                        continue;
                    }

                    try
                    {
                        // Lịch sử luôn mang UserId của CHỦ quy tắc, không bao giờ của người dùng đang xử lý khác
                        await _history.AddAsync(new AlertHistory(rule.UserId, rule.Id, rule.AlertType, result.Title, result.Message,
                            rule.PortfolioId, rule.Symbol, result.CurrentValue, result.ThresholdValue), cancellationToken);
                    }
                    catch (Exception ex)
                    {
                        // Đã tắt đạn mà chưa ghi được lịch sử: trả đạn lại (có điều kiện, chỉ khi quy tắc còn đúng trạng thái vừa tắt) để lần chạy sau thử lại, không mất cảnh báo
                        await HandBackAsync(rule.Id, threshold, condition, now, result.Note);
                        if (ex is OperationCanceledException && cancellationToken.IsCancellationRequested) throw;
                        _logger.LogWarning(ex, "Alert history write failed for rule {RuleId}; the rule was re-armed for the next run", rule.Id);
                        continue;
                    }

                    rule.RecordCheck(now, result.Note);
                    rule.MarkTriggered();
                    triggered++;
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

    private async Task HandBackAsync(string ruleId, decimal threshold, string condition, DateTime now, string note)
    {
        try
        {
            await _rules.TryApplyEvaluationAsync(ruleId, threshold, condition, false, new AlertEvaluationState(now, note, null, true), CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not re-arm alert rule {RuleId} after a failed history write; the alert may be lost", ruleId);
        }
    }
}
