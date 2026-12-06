using System.ComponentModel;
using InvestmentApp.Application.Backtests.Queries.GetBacktest;
using InvestmentApp.Application.Backtests.Queries.GetBacktests;
using InvestmentApp.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Http;
using ModelContextProtocol.Server;

namespace InvestmentApp.Api.Mcp;

public record BacktestListItem(
    string Id, string Name, string StrategyId, DateTime StartDate, DateTime EndDate,
    decimal InitialCapital, string Status, DateTime CreatedAt, bool HasResult);

/// <summary>Tóm tắt một lần back-test: chỉ số kết quả và SỐ điểm/lệnh, không kèm hai danh sách dài (có tool riêng).</summary>
public record BacktestDetail(
    string Id, string Name, string StrategyId, DateTime StartDate, DateTime EndDate, decimal InitialCapital,
    string Status, string? ErrorMessage, DateTime CreatedAt,
    BacktestMetrics? Result, int EquityCurvePoints, int SimulatedTrades);

public record BacktestMetrics(
    decimal FinalValue, decimal TotalReturn, decimal Cagr, decimal SharpeRatio, decimal MaxDrawdown,
    decimal WinRate, decimal ProfitFactor, int TotalTrades, int WinningTrades, int LosingTrades);

public record BacktestEquityCurveResult(string Status, int Total, int Returned, IReadOnlyList<EquityCurvePoint> EquityCurve);

public record BacktestTradesResult(string Status, int Total, int Returned, IReadOnlyList<SimulatedTrade> Trades);

/// <summary>
/// Kết quả back-test của chính người gọi (chỉ đọc; chạy back-test mới là ghi nên chưa có tool). Cùng query với REST
/// <c>BacktestsController</c>; chủ được kiểm trong handler: id lạ hoặc của người khác cho cùng một kết quả null.
/// </summary>
[McpServerToolType]
public static class BacktestTools
{
    private const int DefaultCurve = 250, MaxCurve = 2000;
    private const int DefaultTrades = 200, MaxTrades = 1000;

    [McpServerTool(Name = "list_backtests", ReadOnly = true)]
    [Description("Liệt kê các lần back-test của bạn (tên, chiến lược, khoảng ngày, vốn ban đầu, trạng thái Pending/Running/Completed/Failed, đã có kết quả chưa). Không kèm kết quả: dùng get_backtest.")]
    public static async Task<IEnumerable<BacktestListItem>> ListBacktests(
        IMediator mediator, IHttpContextAccessor http, CancellationToken ct)
    {
        var list = await mediator.Send(new GetBacktestsQuery(http.GetUserId()), ct);
        return list.Select(b => new BacktestListItem(
            b.Id, b.Name, b.StrategyId, b.StartDate, b.EndDate, b.InitialCapital, b.Status.ToString(), b.CreatedAt, b.Result != null)).ToList();
    }

    [McpServerTool(Name = "get_backtest", ReadOnly = true)]
    [Description("Tóm tắt một lần back-test: trạng thái, lỗi (nếu có), chỉ số kết quả (lợi suất, CAGR, Sharpe, drawdown tối đa, tỷ lệ thắng, profit factor) và số điểm đường cong/số lệnh mô phỏng. Đường cong và lệnh lấy bằng get_backtest_equity_curve và get_backtest_trades. Null nếu không có back-test đó hoặc không phải của bạn.")]
    public static async Task<BacktestDetail?> GetBacktest(
        [Description("ID back-test (lấy từ list_backtests).")] string backtestId,
        IMediator mediator, IHttpContextAccessor http, CancellationToken ct)
    {
        var b = await mediator.Send(new GetBacktestQuery(backtestId, http.GetUserId()), ct);
        if (b == null) return null;
        var r = b.Result;
        return new BacktestDetail(
            b.Id, b.Name, b.StrategyId, b.StartDate, b.EndDate, b.InitialCapital,
            b.Status.ToString(), b.ErrorMessage, b.CreatedAt,
            r == null ? null : new BacktestMetrics(r.FinalValue, r.TotalReturn, r.CAGR, r.SharpeRatio, r.MaxDrawdown,
                r.WinRate, r.ProfitFactor, r.TotalTrades, r.WinningTrades, r.LosingTrades),
            r?.EquityCurve.Count ?? 0, b.SimulatedTrades.Count);
    }

    [McpServerTool(Name = "get_backtest_equity_curve", ReadOnly = true)]
    [Description("Đường cong giá trị danh mục của một lần back-test (ngày, giá trị, lợi suất ngày, luỹ kế). Chỉ trả lastN điểm CUỐI (mặc định 250, tối đa 2000); total là số điểm thực có. Chưa có kết quả thì đường cong rỗng kèm trạng thái. Null nếu không có back-test đó hoặc không phải của bạn.")]
    public static async Task<BacktestEquityCurveResult?> GetBacktestEquityCurve(
        [Description("ID back-test (lấy từ list_backtests).")] string backtestId,
        IMediator mediator, IHttpContextAccessor http, CancellationToken ct,
        [Description("Số điểm cuối cần trả, 1 đến 2000 (bỏ trống = 250).")] int? lastN = null)
    {
        var b = await mediator.Send(new GetBacktestQuery(backtestId, http.GetUserId()), ct);
        if (b == null) return null;
        var curve = b.Result?.EquityCurve ?? new List<EquityCurvePoint>();
        var tail = curve.TakeLast(Math.Clamp(lastN ?? DefaultCurve, 1, MaxCurve)).ToList();
        return new BacktestEquityCurveResult(b.Status.ToString(), curve.Count, tail.Count, tail);
    }

    [McpServerTool(Name = "get_backtest_trades", ReadOnly = true)]
    [Description("Các lệnh mô phỏng của một lần back-test (mã, giá vào/ra, ngày, lãi/lỗ, %). Chỉ trả limit lệnh ĐẦU (mặc định 200, tối đa 1000); total là số lệnh thực có. Null nếu không có back-test đó hoặc không phải của bạn.")]
    public static async Task<BacktestTradesResult?> GetBacktestTrades(
        [Description("ID back-test (lấy từ list_backtests).")] string backtestId,
        IMediator mediator, IHttpContextAccessor http, CancellationToken ct,
        [Description("Số lệnh cần trả, 1 đến 1000 (bỏ trống = 200).")] int? limit = null)
    {
        var b = await mediator.Send(new GetBacktestQuery(backtestId, http.GetUserId()), ct);
        if (b == null) return null;
        var page = b.SimulatedTrades.Take(Math.Clamp(limit ?? DefaultTrades, 1, MaxTrades)).ToList();
        return new BacktestTradesResult(b.Status.ToString(), b.SimulatedTrades.Count, page.Count, page);
    }
}
