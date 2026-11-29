using InvestmentApp.Application.Common;
using InvestmentApp.Application.Common.Interfaces;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Domain.Entities;

namespace InvestmentApp.Infrastructure.Services;

public class AlertEvaluationService : IAlertEvaluationService
{
    private readonly IAlertRuleRepository _alertRuleRepository;
    private readonly IPortfolioRepository _portfolioRepository;
    private readonly IPortfolioSnapshotRepository _snapshotRepository;
    private readonly IStockPriceRepository _stockPriceRepository;
    private readonly ITradeRepository _tradeRepository;
    private readonly ICorporateActionRepository? _corporateActions;
    private readonly TimeProvider _time;

    public AlertEvaluationService(
        IAlertRuleRepository alertRuleRepository,
        IPortfolioRepository portfolioRepository,
        IPortfolioSnapshotRepository snapshotRepository,
        IStockPriceRepository stockPriceRepository,
        ITradeRepository tradeRepository,
        ICorporateActionRepository? corporateActions = null,
        TimeProvider? time = null)
    {
        _corporateActions = corporateActions;
        _time = time ?? TimeProvider.System;
        _alertRuleRepository = alertRuleRepository;
        _portfolioRepository = portfolioRepository;
        _snapshotRepository = snapshotRepository;
        _stockPriceRepository = stockPriceRepository;
        _tradeRepository = tradeRepository;
    }

    public async Task<IEnumerable<AlertEvaluationResult>> EvaluateRulesAsync(string userId, CancellationToken cancellationToken = default)
        => (await EvaluateAllAsync(userId, cancellationToken)).Where(r => r.IsTriggered).ToList();

    public async Task<IReadOnlyList<AlertEvaluationResult>> EvaluateAllAsync(string userId, CancellationToken cancellationToken = default)
    {
        // Chỉ quy tắc của đúng người dùng này, đang bật và còn lên đạn (đã bắn thì phải đặt lại mới bắn tiếp)
        var rules = (await _alertRuleRepository.GetActiveByUserIdAsync(userId, cancellationToken))
            .Where(r => r.UserId == userId && r.IsActive && !r.IsDeleted && r.IsArmed)
            .ToList();
        var results = new List<AlertEvaluationResult>();

        foreach (var rule in rules)
        {
            var result = rule.AlertType switch
            {
                "PriceAlert" => await EvaluatePriceAlert(rule, cancellationToken),
                "DrawdownAlert" => await EvaluateDrawdownAlert(rule, cancellationToken),
                "PortfolioValue" => await EvaluatePortfolioValueAlert(rule, cancellationToken),
                _ => new AlertEvaluationResult
                {
                    AlertRuleId = rule.Id,
                    AlertType = rule.AlertType,
                    IsTriggered = false,
                    Note = "not_applicable"
                }
            };

            results.Add(result);
        }

        return results;
    }

    /// <summary>
    /// Rule chỉ được đọc snapshot của danh mục thuộc chính chủ rule; dữ liệu cũ có thể trỏ sang
    /// danh mục của người khác nên không tin rule.PortfolioId mà không đối chiếu.
    /// </summary>
    private async Task<bool> IsOwnedByRuleOwnerAsync(AlertRule rule, CancellationToken cancellationToken)
    {
        var portfolio = await _portfolioRepository.GetByIdAsync(rule.PortfolioId!, cancellationToken);
        return portfolio != null && portfolio.UserId == rule.UserId;
    }

    private async Task<AlertEvaluationResult> EvaluatePriceAlert(AlertRule rule, CancellationToken cancellationToken)
    {
        var result = new AlertEvaluationResult
        {
            AlertRuleId = rule.Id,
            AlertType = rule.AlertType,
            Symbol = rule.Symbol,
            ThresholdValue = rule.Threshold,
            IsTriggered = false,
            Note = "not_applicable"
        };

        if (string.IsNullOrEmpty(rule.Symbol)) return result;

        var prices = await _stockPriceRepository.GetLatestPricesAsync(new[] { rule.Symbol }, cancellationToken);
        var latestPrice = prices.FirstOrDefault();
        if (latestPrice == null)
        {
            result.Note = "no_price";
            return result;
        }

        result.PriceFetchedAtUtc = latestPrice.FetchedAt;

        // Giá đã lưu phải thuộc phiên gần nhất đã kết thúc: giá của vài ngày trước không được kích hoạt cảnh báo "bây giờ"
        var lastSession = VietnamDate.LastCompletedSessionDate(_time.GetUtcNow().UtcDateTime);
        if (latestPrice.Date.Date < lastSession)
        {
            result.Note = "stale";
            result.CurrentValue = latestPrice.Close;
            return result;
        }

        result.Note = "ok";
        result.CurrentValue = latestPrice.Close;

        // Ngưỡng là giá tuyệt đối tại lúc đặt; sau ngày GDKHQ giá thị trường đã được điều chỉnh nên ngưỡng cũng phải điều chỉnh
        var threshold = await AdjustThresholdAsync(rule, cancellationToken);
        result.ThresholdValue = threshold;

        bool triggered = rule.Condition switch
        {
            "Above" => latestPrice.Close >= threshold,
            "Below" => latestPrice.Close <= threshold,
            _ => false
        };

        if (triggered)
        {
            result.IsTriggered = true;
            result.Title = $"Giá {rule.Symbol} {(rule.Condition == "Above" ? "vượt" : "dưới")} ngưỡng";
            var adjusted = threshold != rule.Threshold ? $", ngưỡng gốc {rule.Threshold:N0} đã điều chỉnh theo sự kiện quyền" : string.Empty;
            result.Message = $"{rule.Symbol}: {latestPrice.Close:N0} VNĐ ({rule.Condition} {threshold:N0} VNĐ{adjusted}). "
                             + $"Giá cập nhật lúc job {FormatVn(latestPrice.FetchedAt)}.";
        }

        return result;
    }

    /// <summary>
    /// Điều chỉnh ngưỡng theo sự kiện quyền (chia tách, thưởng, cổ tức tiền) có ngày GDKHQ sau lúc đặt ngưỡng, giống cắt lỗ/chốt lời của vị thế.
    /// Chỉ dùng sự kiện của các danh mục THUỘC CHÍNH chủ quy tắc (danh mục của người khác không bao giờ ảnh hưởng ngưỡng của họ); sự kiện
    /// ghi trùng ở nhiều danh mục được tính một lần.
    /// </summary>
    private async Task<decimal> AdjustThresholdAsync(AlertRule rule, CancellationToken ct)
    {
        if (_corporateActions == null || string.IsNullOrEmpty(rule.Symbol)) return rule.Threshold;

        var portfolios = (await _portfolioRepository.GetByUserIdAsync(rule.UserId, ct)).Where(p => p.UserId == rule.UserId).ToList();
        if (!string.IsNullOrEmpty(rule.PortfolioId) && portfolios.Any(p => p.Id == rule.PortfolioId))
            portfolios = portfolios.Where(p => p.Id == rule.PortfolioId).ToList();
        if (portfolios.Count == 0) return rule.Threshold;

        var symbol = rule.Symbol.ToUpperInvariant();
        var actions = (await _corporateActions.GetByPortfolioIdsAsync(portfolios.Select(p => p.Id), ct))
            .Where(a => string.Equals(a.Symbol, symbol, StringComparison.OrdinalIgnoreCase))
            .GroupBy(a => (a.Type, ExDate: a.ExDate.Date, a.Multiplier, a.AmountPerShare))
            .Select(g => g.First())
            .ToList();

        return CorporateActionAdjuster.AdjustPrice(rule.Threshold, rule.EffectiveThresholdSetAt, actions, _time.GetUtcNow().UtcDateTime);
    }

    /// <summary>"dd/MM HH:mm" giờ Việt Nam của một mốc UTC.</summary>
    private static string FormatVn(DateTime utc)
        => DateTime.SpecifyKind(utc, DateTimeKind.Utc).Add(VietnamDate.Offset).ToString("dd/MM HH:mm");

    private async Task<AlertEvaluationResult> EvaluateDrawdownAlert(AlertRule rule, CancellationToken cancellationToken)
    {
        var result = new AlertEvaluationResult
        {
            AlertRuleId = rule.Id,
            AlertType = rule.AlertType,
            PortfolioId = rule.PortfolioId,
            ThresholdValue = rule.Threshold,
            IsTriggered = false
        };

        if (string.IsNullOrEmpty(rule.PortfolioId)) return result;
        if (!await IsOwnedByRuleOwnerAsync(rule, cancellationToken)) return result;

        var snapshots = await _snapshotRepository.GetByPortfolioIdAsync(
            rule.PortfolioId, DateTime.UtcNow.AddMonths(-3), DateTime.UtcNow, cancellationToken);

        var snapshotList = snapshots.ToList();
        if (snapshotList.Count < 2) return result;

        decimal peak = snapshotList.Max(s => s.TotalValue);
        decimal current = snapshotList.Last().TotalValue;
        decimal drawdown = peak > 0 ? (peak - current) / peak * 100 : 0;

        result.CurrentValue = drawdown;

        if (drawdown >= rule.Threshold)
        {
            result.IsTriggered = true;
            result.Title = $"Drawdown vượt ngưỡng {rule.Threshold}%";
            result.Message = $"Drawdown hiện tại: {drawdown:F2}% (Ngưỡng: {rule.Threshold}%)";
        }

        return result;
    }

    private async Task<AlertEvaluationResult> EvaluatePortfolioValueAlert(AlertRule rule, CancellationToken cancellationToken)
    {
        var result = new AlertEvaluationResult
        {
            AlertRuleId = rule.Id,
            AlertType = rule.AlertType,
            PortfolioId = rule.PortfolioId,
            ThresholdValue = rule.Threshold,
            IsTriggered = false
        };

        if (string.IsNullOrEmpty(rule.PortfolioId)) return result;
        if (!await IsOwnedByRuleOwnerAsync(rule, cancellationToken)) return result;

        var latest = await _snapshotRepository.GetLatestByPortfolioIdAsync(rule.PortfolioId, cancellationToken);
        if (latest == null) return result;

        result.CurrentValue = latest.TotalValue;

        bool triggered = rule.Condition switch
        {
            "Above" => latest.TotalValue >= rule.Threshold,
            "Below" => latest.TotalValue <= rule.Threshold,
            "Exceeds" => latest.TotalValue >= rule.Threshold,
            _ => false
        };

        if (triggered)
        {
            result.IsTriggered = true;
            result.Title = $"Giá trị danh mục {(rule.Condition == "Below" ? "dưới" : "vượt")} ngưỡng";
            result.Message = $"Giá trị hiện tại: {latest.TotalValue:N0} VNĐ (Ngưỡng: {rule.Threshold:N0} VNĐ)";
        }

        return result;
    }
}
