using System.ComponentModel;
using InvestmentApp.Application.Common.Interfaces;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.Risk.Queries.CalculatePositionSizing;
using InvestmentApp.Application.Risk.Queries.GetCorrelation;
using InvestmentApp.Application.Risk.Queries.GetDrawdown;
using InvestmentApp.Application.Risk.Queries.GetPortfolioOptimization;
using InvestmentApp.Application.Risk.Queries.GetPortfolioRisk;
using InvestmentApp.Application.Risk.Queries.GetRiskBudget;
using InvestmentApp.Application.Risk.Queries.GetRiskProfile;
using InvestmentApp.Application.Risk.Queries.GetSectorExposureForPlan;
using InvestmentApp.Application.Risk.Queries.GetStopLossTargets;
using InvestmentApp.Application.Risk.Queries.GetTrailingStopAlerts;
using InvestmentApp.Application.Risk.Queries.GetVolatilitySizingForPlan;
using InvestmentApp.Application.TradePlans.Queries.GetEstimateCalibration;
using InvestmentApp.Application.TradePlans.Queries.GetScenarioAdvisories;
using InvestmentApp.Application.TradePlans.Queries.GetStrategyExpectancy;
using MediatR;
using Microsoft.AspNetCore.Http;
using InvestmentApp.Application.Risk.Queries.GetStressTest;
using ModelContextProtocol.Server;

namespace InvestmentApp.Api.Mcp;

[McpServerToolType]
public static class RiskTools
{
    [McpServerTool(Name = "get_portfolio_risk", ReadOnly = true)]
    [Description("Tổng quan rủi ro danh mục: volatility, VaR, Sharpe, max drawdown + chi tiết từng vị thế (khoảng cách tới SL).")]
    public static async Task<PortfolioRiskSummary> GetPortfolioRisk(
        [Description("ID danh mục (lấy từ list_portfolios).")] string portfolioId,
        IMediator mediator, IHttpContextAccessor http, CancellationToken ct)
        => await mediator.Send(new GetPortfolioRiskQuery { UserId = http.GetUserId(), PortfolioId = portfolioId }, ct);

    [McpServerTool(Name = "get_stop_loss_targets", ReadOnly = true)]
    [Description("Các mức stop-loss / target đang đặt cho một danh mục, kèm trạng thái triggered và risk-reward ratio.")]
    public static async Task<StopLossTargetsDto> GetStopLossTargets(
        [Description("ID danh mục (lấy từ list_portfolios).")] string portfolioId,
        IMediator mediator, IHttpContextAccessor http, CancellationToken ct)
        => await mediator.Send(new GetStopLossTargetsQuery { UserId = http.GetUserId(), PortfolioId = portfolioId }, ct);

    [McpServerTool(Name = "get_trailing_stop_alerts", ReadOnly = true)]
    [Description("Cảnh báo vị thế sát ngưỡng trailing stop trong một danh mục (severity: danger ≤2%, warning ≤5%).")]
    public static async Task<TrailingStopAlertsResult> GetTrailingStopAlerts(
        [Description("ID danh mục (lấy từ list_portfolios).")] string portfolioId,
        IMediator mediator, IHttpContextAccessor http, CancellationToken ct)
        => await mediator.Send(new GetTrailingStopAlertsQuery { UserId = http.GetUserId(), PortfolioId = portfolioId }, ct);

    [McpServerTool(Name = "get_volatility_sizing", ReadOnly = true)]
    [Description("Trần khối lượng theo ngân sách biến động cho một lệnh MUA dự kiến: biến động danh mục trước/sau, tương quan với danh mục, đóng góp rủi ro biên, và số cổ tối đa còn nằm trong ngân sách. Gọi TRƯỚC khi create_trade_plan để không đặt khối lượng vượt trần.")]
    public static async Task<VolatilitySizingResult> GetVolatilitySizing(
        [Description("ID danh mục (lấy từ list_portfolios).")] string portfolioId,
        [Description("Mã chứng khoán dự kiến mua, ví dụ FPT.")] string symbol,
        [Description("Giá vào lệnh dự kiến, đơn vị đồng.")] decimal entryPrice,
        [Description("Số cổ dự kiến mua.")] int quantity,
        IMediator mediator, IHttpContextAccessor http, CancellationToken ct)
        => await mediator.Send(new GetVolatilitySizingForPlanQuery
        {
            UserId = http.GetUserId(),
            PortfolioId = portfolioId,
            Symbol = symbol,
            EntryPrice = entryPrice,
            Quantity = quantity
        }, ct);

    [McpServerTool(Name = "get_scenario_advisories", ReadOnly = true)]
    [Description("Cảnh báo kịch bản (scenario) đang vi phạm điều kiện trên các trade plan active.")]
    public static async Task<List<ScenarioAdvisory>> GetScenarioAdvisories(
        IMediator mediator, IHttpContextAccessor http, CancellationToken ct)
        => await mediator.Send(new GetScenarioAdvisoriesQuery { UserId = http.GetUserId() }, ct);

    // ---------- Đợt 2: rủi ro mở rộng. Mọi tool lấy UserId CHỈ từ người gọi (http.GetUserId()), không có tham số userId;
    // handler tương ứng kiểm danh mục thuộc người gọi trước khi đọc dữ liệu (RiskQueriesOwnershipTests). ----------

    [McpServerTool(Name = "get_risk_profile", ReadOnly = true)]
    [Description("Hồ sơ rủi ro đã thiết lập cho một danh mục: tỷ trọng vị thế/ngành tối đa, ngưỡng cảnh báo drawdown, R:R mặc định, rủi ro danh mục tối đa, số lệnh/ngày và ngưỡng lỗ/ngày. Trả về rỗng (null) nếu chưa thiết lập.")]
    public static async Task<RiskProfileDto?> GetRiskProfile(
        [Description("ID danh mục (lấy từ list_portfolios).")] string portfolioId,
        IMediator mediator, IHttpContextAccessor http, CancellationToken ct)
        => await mediator.Send(new GetRiskProfileQuery { UserId = http.GetUserId(), PortfolioId = portfolioId }, ct);

    [McpServerTool(Name = "get_drawdown", ReadOnly = true)]
    [Description("Phân tích drawdown của danh mục: mức sụt giảm tối đa và hiện tại (%), đỉnh và đáy (ngày, giá trị) cùng chuỗi drawdown theo ngày.")]
    public static async Task<DrawdownResult> GetDrawdown(
        [Description("ID danh mục (lấy từ list_portfolios).")] string portfolioId,
        IMediator mediator, IHttpContextAccessor http, CancellationToken ct)
        => await mediator.Send(new GetDrawdownQuery { UserId = http.GetUserId(), PortfolioId = portfolioId }, ct);

    [McpServerTool(Name = "get_correlation", ReadOnly = true)]
    [Description("Tương quan giá 90 ngày giữa từng cặp mã trong danh mục (danh sách cặp kèm hệ số). Danh mục dưới 2 mã thì không có cặp nào.")]
    public static async Task<CorrelationMatrix> GetCorrelation(
        [Description("ID danh mục (lấy từ list_portfolios).")] string portfolioId,
        IMediator mediator, IHttpContextAccessor http, CancellationToken ct)
        => await mediator.Send(new GetCorrelationQuery { UserId = http.GetUserId(), PortfolioId = portfolioId }, ct);

    [McpServerTool(Name = "get_portfolio_optimization", ReadOnly = true)]
    [Description("Phân tích tối ưu danh mục: điểm đa dạng hoá, cảnh báo tập trung vào một mã, tỷ trọng theo ngành, cảnh báo cặp mã tương quan cao và danh sách khuyến nghị. Chỉ là tham khảo, không tạo lệnh.")]
    public static async Task<PortfolioOptimizationResult> GetPortfolioOptimization(
        [Description("ID danh mục (lấy từ list_portfolios).")] string portfolioId,
        IMediator mediator, IHttpContextAccessor http, CancellationToken ct)
        => await mediator.Send(new GetPortfolioOptimizationQuery { UserId = http.GetUserId(), PortfolioId = portfolioId }, ct);

    [McpServerTool(Name = "get_sector_exposure", ReadOnly = true)]
    [Description("Tỷ trọng ngành hiện tại của danh mục và SAU một lệnh mua dự kiến (mã + giá trị lệnh). Gọi trước khi lập kế hoạch để biết lệnh có đẩy một ngành vượt ngưỡng không.")]
    public static async Task<SectorExposureForPlan> GetSectorExposure(
        [Description("ID danh mục (lấy từ list_portfolios).")] string portfolioId,
        [Description("Mã chứng khoán dự kiến mua, ví dụ HPG.")] string symbol,
        [Description("Giá trị lệnh dự kiến, đơn vị đồng (giá × số lượng).")] decimal addValue,
        IMediator mediator, IHttpContextAccessor http, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(symbol))
            throw new ArgumentException("Cần nhập mã chứng khoán (symbol), ví dụ HPG.", nameof(symbol));
        return await mediator.Send(new GetSectorExposureForPlanQuery
        {
            UserId = http.GetUserId(),
            PortfolioId = portfolioId,
            Symbol = symbol.ToUpperInvariant().Trim(),
            AddValue = addValue
        }, ct);
    }

    [McpServerTool(Name = "get_risk_budget", ReadOnly = true)]
    [Description("Ngân sách rủi ro trong ngày của danh mục: số lệnh đã đặt và mức lỗ trong ngày so với giới hạn trong hồ sơ rủi ro.")]
    public static async Task<RiskBudgetStatus> GetRiskBudget(
        [Description("ID danh mục (lấy từ list_portfolios).")] string portfolioId,
        IMediator mediator, IHttpContextAccessor http, CancellationToken ct)
        => await mediator.Send(new GetRiskBudgetQuery { UserId = http.GetUserId(), PortfolioId = portfolioId }, ct);

    [McpServerTool(Name = "get_strategy_expectancy", ReadOnly = true)]
    [Description("Kỳ vọng theo R của các chiến dịch ĐÃ ĐÓNG (kế hoạch Mua đã review), nhóm theo chiến lược: số mẫu, % thắng kèm khoảng tin cậy 95%, R thắng/thua trung bình, kỳ vọng R (gồm cả lệnh hoà) và profit factor theo R. Dưới 10 mẫu thì chưa đủ tin. Giá trị null nghĩa là chưa đủ dữ liệu, không phải 0. evStatus tách CÙNG các chiến dịch đó theo việc đã qua cổng kỳ vọng lúc chốt: passed (EV > 0 lúc khoá, kể cả khi còn lý do cũ lỗi thời), overridden (EV ≤ 0 hoặc chưa ước lượng lúc khoá và người dùng đã ghi lý do), skipped (vào lệnh không qua cổng: EV ≤ 0 hoặc chưa ước lượng và không có lý do) và noGateData (kế hoạch cũ trước khi có cổng, không phân loại được); mỗi nhóm có n, wins, losses, draws, winRate (vắng mặt khi chưa có lệnh thắng hay thua), avgR và totalR (vắng mặt khi nhóm rỗng), bốn nhóm cộng lại bằng total.n. overrideReasons liệt kê tối đa 50 lần vượt cổng (planId, symbol, reason do người dùng viết, realizedR). Đây là số mô tả quá khứ để người dùng tự xem lại kỷ luật chọn kèo, KHÔNG phải kết luận về chất lượng quyết định; nhóm có n nhỏ thì đừng suy ra xu hướng.")]
    public static async Task<StrategyExpectancyDto> GetStrategyExpectancy(
        IMediator mediator, IHttpContextAccessor http, CancellationToken ct)
        => await mediator.Send(new GetStrategyExpectancyQuery { UserId = http.GetUserId() }, ct);

    [McpServerTool(Name = "get_estimate_calibration", ReadOnly = true)]
    [Description("Độ khớp giữa % thắng người dùng đã ước lượng khi vào lệnh và kết quả thật của các chiến dịch đã review (chỉ kế hoạch Mua có ước lượng đã khoá, hoà không tính): 4 mức ước lượng (0–40, 40–55, 55–70, 70–100%) với n, ước lượng trung bình và tỉ lệ thắng thật; mức n dưới 5 là chưa đủ mẫu. brier và optimismPoints (dương = lạc quan, điểm %) chỉ có khi tổng n từ 15 trở lên, dưới ngưỡng thì vắng mặt (không phải 0); trường sufficient cho biết đủ ngưỡng hay chưa. Các tỉ lệ là phân số 0–1.")]
    public static async Task<InvestmentApp.Domain.Services.CalibrationResult> GetEstimateCalibration(
        IMediator mediator, IHttpContextAccessor http, CancellationToken ct,
        [Description("Chỉ tính một chiến lược (bỏ trống = tất cả). ID lạ cho kết quả rỗng.")] string? strategyId = null)
        => await mediator.Send(new GetEstimateCalibrationQuery { UserId = http.GetUserId(), StrategyId = strategyId }, ct);

    [McpServerTool(Name = "calculate_position_size", ReadOnly = true)]
    [Description("Định cỡ vị thế (số cổ nên mua) theo nhiều mô hình: cố định % rủi ro, ATR, Kelly, Turtle, điều chỉnh theo biến động; kèm mô hình khuyến nghị. Không tạo lệnh, không ghi gì. Bật useHistory=true thì Kelly lấy từ dữ liệu R của chính người dùng (cận dưới 95%, ghi đè winRate/averageWin/averageLoss tự truyền) và kết quả có khối kellyFromHistory; không đủ 20 lệnh hoặc không có lợi thế thì không có mô hình Kelly, chỉ có khối đó kèm lý do. winRate là phân số 0–1.")]
    public static async Task<PositionSizingResult> CalculatePositionSize(
        [Description("Vốn tài khoản, đơn vị đồng, tối thiểu 1.")] decimal accountBalance,
        [Description("Giá vào lệnh dự kiến, đơn vị đồng, tối thiểu 0.01.")] decimal entryPrice,
        [Description("Giá cắt lỗ, đơn vị đồng, tối thiểu 0.01.")] decimal stopLoss,
        IMediator mediator, IHttpContextAccessor http, CancellationToken ct,
        [Description("% vốn chấp nhận rủi ro cho lệnh, 0.01–100 (bỏ trống = 2).")] decimal? riskPercent = null,
        [Description("% vốn tối đa cho một vị thế, 0.01–100 (bỏ trống = 20).")] decimal? maxPositionPercent = null,
        [Description("ATR (đồng) của mã, để có mô hình ATR và Turtle. Bỏ trống = không có hai mô hình đó.")] decimal? atr = null,
        [Description("Hệ số nhân ATR (bỏ trống = 2).")] decimal? atrMultiplier = null,
        [Description("Tỉ lệ thắng 0–1 (ví dụ 0.55) để có mô hình Kelly; bị bỏ qua khi useHistory=true.")] decimal? winRate = null,
        [Description("Lãi trung bình mỗi lệnh thắng (đồng) cho Kelly; bị bỏ qua khi useHistory=true.")] decimal? averageWin = null,
        [Description("Lỗ trung bình mỗi lệnh thua (đồng, số dương) cho Kelly; bị bỏ qua khi useHistory=true.")] decimal? averageLoss = null,
        [Description("ATR theo % giá, để có mô hình điều chỉnh theo biến động.")] decimal? atrPercent = null,
        [Description("true = Kelly lấy từ lịch sử R của chính người dùng (bỏ trống = false).")] bool? useHistory = null,
        [Description("Chỉ khi useHistory=true: tính Kelly riêng cho một chiến lược (bỏ trống = tất cả). ID lạ cho kết quả như chiến lược chưa có lệnh nào.")] string? strategyId = null)
    {
        var request = new PositionSizingRequest
        {
            AccountBalance = accountBalance,
            EntryPrice = entryPrice,
            StopLoss = stopLoss,
            Atr = atr,
            WinRate = winRate,
            AverageWin = averageWin,
            AverageLoss = averageLoss,
            AtrPercent = atrPercent
        };
        // Bỏ trống thì giữ mặc định của REST (2% / 20% / x2)
        if (riskPercent.HasValue) request.RiskPercent = riskPercent.Value;
        if (maxPositionPercent.HasValue) request.MaxPositionPercent = maxPositionPercent.Value;
        if (atrMultiplier.HasValue) request.AtrMultiplier = atrMultiplier.Value;

        // REST được [ApiController] chặn đầu vào sai bằng chính các thuộc tính Range này; MCP không qua đó nên tự chạy lại cùng bộ luật.
        var problems = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
        if (!System.ComponentModel.DataAnnotations.Validator.TryValidateObject(
                request, new System.ComponentModel.DataAnnotations.ValidationContext(request), problems, validateAllProperties: true))
            throw new ArgumentException(string.Join(" | ", problems.Select(p =>
                $"{string.Join(",", p.MemberNames.Select(n => char.ToLowerInvariant(n[0]) + n[1..]))}: {p.ErrorMessage}")));

        return await mediator.Send(new CalculatePositionSizingQuery
        {
            UserId = http.GetUserId(),
            Request = request,
            UseHistory = useHistory ?? false,
            StrategyId = strategyId
        }, ct);
    }

    // ---- FIFO #27 R3a ----

    [McpServerTool(Name = "get_stress_test", ReadOnly = true)]
    [Description("Kiểm thử căng thẳng danh mục: nếu cả thị trường đổi marketChangePercent phần trăm (ví dụ -20) thì giá trị danh mục, lỗ dự kiến và từng vị thế ra sao. Chỉ tính toán, không ghi gì. Danh mục không phải của bạn bị từ chối.")]
    public static async Task<StressTestResult> GetStressTest(
        [Description("ID danh mục (lấy từ list_portfolios).")] string portfolioId,
        [Description("Mức thay đổi thị trường giả định, theo phần trăm, ví dụ -20 là giảm 20%.")] decimal marketChangePercent,
        IMediator mediator, IHttpContextAccessor http, CancellationToken ct)
        => await mediator.Send(new GetStressTestQuery
        {
            UserId = http.GetUserId(), PortfolioId = portfolioId, MarketChangePercent = marketChangePercent
        }, ct);
}
