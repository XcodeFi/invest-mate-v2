using System.ComponentModel;
using InvestmentApp.Application.Common.Interfaces;
using InvestmentApp.Application.Strategies.Queries.CompareStrategies;
using InvestmentApp.Application.Strategies.Queries.GetStrategies;
using InvestmentApp.Application.Strategies.Queries.GetStrategyPerformance;
using MediatR;
using Microsoft.AspNetCore.Http;
using ModelContextProtocol.Server;

namespace InvestmentApp.Api.Mcp;

/// <summary>
/// Chiến lược giao dịch của chính người gọi (chỉ đọc). Danh sách và chi tiết lọc theo UserId trong query;
/// hiệu suất và so sánh kiểm chủ từng strategyId trong <c>IStrategyPerformanceService</c>.
/// </summary>
[McpServerToolType]
public static class StrategyTools
{
    private const int MaxCompare = 10;

    [McpServerTool(Name = "list_strategies", ReadOnly = true)]
    [Description("Liệt kê các chiến lược giao dịch của bạn (quy tắc vào/ra/rủi ro, khung thời gian, đang dùng hay không, gợi ý cắt lỗ).")]
    public static async Task<IEnumerable<StrategyDto>> ListStrategies(
        IMediator mediator, IHttpContextAccessor http, CancellationToken ct)
        => await mediator.Send(new GetStrategiesQuery { UserId = http.GetUserId() }, ct);

    [McpServerTool(Name = "get_strategy", ReadOnly = true)]
    [Description("Chi tiết một chiến lược của bạn theo ID (lấy từ list_strategies). Null nếu không có chiến lược đó.")]
    public static async Task<StrategyDto?> GetStrategy(
        [Description("ID chiến lược.")] string strategyId,
        IMediator mediator, IHttpContextAccessor http, CancellationToken ct)
    {
        var all = await mediator.Send(new GetStrategiesQuery { UserId = http.GetUserId() }, ct);
        return all.FirstOrDefault(s => s.Id == strategyId);
    }

    [McpServerTool(Name = "get_strategy_performance", ReadOnly = true)]
    [Description("Hiệu suất của một chiến lược dựa trên các lệnh đã gắn: số lệnh, tỷ lệ thắng, tổng lãi/lỗ, profit factor. Chiến lược không phải của bạn bị từ chối. Khác get_strategy_expectancy (kỳ vọng theo R của các kế hoạch).")]
    public static async Task<StrategyPerformanceSummary> GetStrategyPerformance(
        [Description("ID chiến lược (lấy từ list_strategies).")] string strategyId,
        IMediator mediator, IHttpContextAccessor http, CancellationToken ct)
        => await mediator.Send(new GetStrategyPerformanceQuery { UserId = http.GetUserId(), StrategyId = strategyId }, ct);

    [McpServerTool(Name = "compare_strategies", ReadOnly = true)]
    [Description("So sánh hiệu suất nhiều chiến lược cạnh nhau (số lệnh, tỷ lệ thắng, tổng lãi/lỗ, profit factor), tối đa 10 ID. Mọi ID phải là chiến lược của bạn, một ID lạ làm cả lời gọi bị từ chối.")]
    public static async Task<IEnumerable<StrategyComparisonItem>> CompareStrategies(
        [Description("Các ID chiến lược (lấy từ list_strategies), 1 đến 10, ví dụ [\"abc\",\"def\"].")] List<string> strategyIds,
        IMediator mediator, IHttpContextAccessor http, CancellationToken ct)
    {
        var ids = (strategyIds ?? new List<string>())
            .Where(i => !string.IsNullOrWhiteSpace(i)).Select(i => i.Trim()).Distinct().ToList();
        if (ids.Count == 0 || ids.Count > MaxCompare)
            throw new ArgumentException($"strategyIds cần từ 1 đến {MaxCompare} ID chiến lược khác nhau.");

        return await mediator.Send(new CompareStrategiesQuery { UserId = http.GetUserId(), StrategyIds = ids }, ct);
    }
}
