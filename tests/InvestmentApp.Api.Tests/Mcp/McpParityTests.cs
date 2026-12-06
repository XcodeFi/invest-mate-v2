using System.Reflection;
using FluentAssertions;
using InvestmentApp.Api.Mcp;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;

namespace InvestmentApp.Api.Tests.Mcp;

/// <summary>
/// Cổng chặn "tính năng mới lọt khỏi bề mặt agent" (FIFO #27): mọi action [Http*] của controller người
/// dùng phải nằm trong ĐÚNG MỘT danh sách dưới đây:
///   Covered  — đã có tool MCP (tên tool phải thật sự được đăng ký);
///   Excluded — cố ý không có tool, kèm lý do;
///   Pending  — sẽ có tool, kèm tên lát cắt PR (R* đọc, W* ghi), danh sách này chỉ được co lại.
/// Cùng hình dạng với nav-config.spec.ts đối chiếu app.routes.ts: thêm action mà không khai là đỏ.
/// Khoá = "TênController.TênPhươngThức" (không phân tích chuỗi route nên đổi route không làm vỡ).
/// Bản đồ này dựng từ kiểm kê 2026-12-05; mỗi dòng ghép theo query/command MediatR hai bên gửi, không theo chữ trong route.
/// </summary>
public class McpParityTests
{
    // Controller không phải đích của tool, kèm lý do. AiAgent* xử lý bằng quy tắc tiền tố bên dưới.
    private static readonly Dictionary<string, string> SkippedControllers = new()
    {
        ["AdminController"] = "admin và giả danh, chỉ JWT: agent không bao giờ được tới",
        ["AuthController"] = "đăng nhập, làm mới, đăng xuất: thông tin xác thực",
        ["ApiKeysController"] = "cấp khoá API cho agent là nâng quyền",
        ["InternalJobsController"] = "endpoint OIDC của Cloud Scheduler",
        ["ClientLogsController"] = "nhật ký lỗi từ trình duyệt",
        ["AiSettingsController"] = "khoá và cấu hình LLM của chính người dùng (bí mật)",
        ["AiController"] = "tính năng LLM trong app: agent MCP tự là LLM; payload ngữ cảnh đã có ở get_daily_digest",
    };

    // Controller AiAgent* là bản REST (scheme ApiKey) song hành của tool MCP: không phải đích kiểm kê.
    // Nhận diện bằng kiểu (lớp cơ sở AiAgentControllerBase + AiAgentController gốc), không bằng tiền tố tên,
    // để một controller người dùng mới tên "AiAgent..." không lọt qua.
    private static bool IsAgentTwin(Type t) =>
        typeof(InvestmentApp.Api.Controllers.AiAgentControllerBase).IsAssignableFrom(t) || t.Name == "AiAgentController";

    // Tool không có action REST tương ứng (thêm kèm lý do). Hiện rỗng: mọi tool đều là đích của một dòng Covered.
    private static readonly Dictionary<string, string> ToolsWithoutRestTwin = new();

    private static readonly Dictionary<string, string[]> Covered = new()
    {
        ["AdvancedAnalyticsController.GetPerformance"] = new[] { "get_performance" },
        ["AdvancedAnalyticsController.GetEquityCurve"] = new[] { "get_equity_curve" },
        ["AdvancedAnalyticsController.GetMonthlyReturns"] = new[] { "get_monthly_returns" },
        ["AdvancedAnalyticsController.GetVsSavings"] = new[] { "get_savings_comparison" },
        ["AlertsController.GetAlertRules"] = new[] { "list_alert_rules" },
        ["AlertsController.GetAlertHistory"] = new[] { "get_alert_history" },
        ["CapitalFlowsController.GetFlowHistory"] = new[] { "get_flow_history" },
        ["CapitalFlowsController.GetFlowSummary"] = new[] { "get_flow_history" },
        ["CapitalFlowsController.GetTimeWeightedReturn"] = new[] { "get_adjusted_return" },
        ["CapitalFlowsController.GetMoneyWeightedReturn"] = new[] { "get_adjusted_return" },
        ["CompanyDossiersController.List"] = new[] { "list_company_dossiers" },
        ["CompanyDossiersController.Get"] = new[] { "get_company_dossier" },
        ["CompanyDossiersController.GateStatus"] = new[] { "get_dossier_gate_status" },
        ["CompanyDossiersController.Upsert"] = new[] { "upsert_company_dossier" },
        ["CorporateActionsController.GetByPortfolio"] = new[] { "list_corporate_actions" },
        // Tool gửi GetDailyRoutineForAgentQuery (DTO riêng cho agent, không tạo routine), không phải GetTodayRoutineQuery của REST.
        ["DailyRoutinesController.GetTodayRoutine"] = new[] { "get_daily_routine" },
        ["DecisionsController.GetQueue"] = new[] { "get_decision_queue" },
        // Chỉ nửa Hold được mở cho agent (cố ý: hành động Sell vẫn là của người). Không phải tương đương đầy đủ.
        ["DecisionsController.Resolve"] = new[] { "hold_decision" },
        ["DisciplineController.GetDisciplineScore"] = new[] { "get_discipline_score" },
        ["DisciplineController.GetPendingThesisReviews"] = new[] { "get_pending_thesis_reviews" },
        ["DisciplineController.GetDisciplineStreak"] = new[] { "get_discipline_streak" },
        ["InvestmentTreeController.Get"] = new[] { "get_investment_tree" },
        ["FeesController.CalculateFees"] = new[] { "calculate_fees" },
        ["JournalEntriesController.CreateJournalEntry"] = new[] { "create_journal_entry" },
        ["JournalEntriesController.UpdateJournalEntry"] = new[] { "update_journal_entry" },
        ["JournalEntriesController.DeleteJournalEntry"] = new[] { "delete_journal_entry" },
        ["JournalEntriesController.GetPendingReview"] = new[] { "list_trades_pending_review" },
        ["JournalEntriesController.GetJournalEntries"] = new[] { "list_journal_entries_by_symbol" },
        ["JournalEntriesController.GetAllJournalEntries"] = new[] { "list_journal_entries" },
        ["JournalsController.GetJournals"] = new[] { "list_journals" },
        ["JournalsController.GetJournalByTrade"] = new[] { "get_journal_by_trade" },
        ["JournalsController.CreateJournal"] = new[] { "create_journal" },
        ["JournalsController.UpdateJournal"] = new[] { "update_journal" },
        ["JournalsController.DeleteJournal"] = new[] { "delete_journal" },
        // Tool gửi CHÍNH GetLessonsQuery của REST rồi tóm tắt (đã xong/tổng theo chủ đề, chuỗi ngày, bài tiếp theo); không trả nội dung bước và câu hỏi (đó là việc của giao diện).
        ["LessonsController.Get"] = new[] { "get_learning_progress" },
        ["MarketClosuresController.Get"] = new[] { "list_market_closures" },
        ["MarketClosuresController.Add"] = new[] { "add_market_closures" },
        ["MarketClosuresController.Remove"] = new[] { "remove_market_closure" },
        ["MarketDataController.GetCurrentPrice"] = new[] { "get_stock_price" },
        ["MarketDataController.GetPriceHistory"] = new[] { "get_price_history" },
        ["MarketDataController.GetFundamentals"] = new[] { "get_company_fundamentals" },
        ["MarketDataController.GetMarketOverview"] = new[] { "get_market_overview" },
        ["MarketDataController.GetVnIndexOverview"] = new[] { "get_vnindex_overview" },
        ["MarketDataController.GetSymbolVsMarket"] = new[] { "get_symbol_vs_market" },
        ["MarketDataController.SearchStocks"] = new[] { "search_stocks" },
        ["MarketDataController.GetTechnicalAnalysis"] = new[] { "get_technical_analysis" },
        ["MarketDataController.GetTechnicalSeries"] = new[] { "get_technical_series" },
        ["MarketDataController.GetSignalSetups"] = new[] { "get_signal_setups" },
        ["MarketDataController.GetValuationPicture"] = new[] { "get_valuation_picture" },
        ["MarketDataController.Screener"] = new[] { "screen_stocks" },
        ["MoodController.GetHistory"] = new[] { "get_mood_history" },
        ["MoodController.SetMood"] = new[] { "set_today_mood" },
        ["PersonalFinanceController.GetSummary"] = new[] { "get_net_worth_summary" },
        ["PnLController.GetPortfolioPnL"] = new[] { "get_portfolio_pnl" },
        ["PnLController.GetPositionPnL"] = new[] { "get_position_pnl" },
        ["PnLController.GetOverallPnL"] = new[] { "get_pnl_summary" },
        ["PortfoliosController.GetAllPortfolios"] = new[] { "list_portfolios" },
        ["PortfoliosController.GetPortfolio"] = new[] { "get_portfolio" },
        ["PortfoliosController.GetPortfolioTrades"] = new[] { "list_trades" },
        ["PositionsController.GetActivePositions"] = new[] { "list_positions" },
        ["RiskController.GetRiskProfile"] = new[] { "get_risk_profile" },
        ["RiskController.GetPortfolioRisk"] = new[] { "get_portfolio_risk" },
        ["RiskController.GetDrawdown"] = new[] { "get_drawdown" },
        ["RiskController.GetCorrelation"] = new[] { "get_correlation" },
        ["RiskController.GetStopLossTargets"] = new[] { "get_stop_loss_targets" },
        ["RiskController.GetPortfolioOptimization"] = new[] { "get_portfolio_optimization" },
        ["RiskController.GetSectorExposureForPlan"] = new[] { "get_sector_exposure" },
        ["RiskController.GetVolatilitySizingForPlan"] = new[] { "get_volatility_sizing" },
        ["RiskController.GetTrailingStopAlerts"] = new[] { "get_trailing_stop_alerts" },
        ["RiskController.GetRiskBudget"] = new[] { "get_risk_budget" },
        ["RiskController.CalculatePositionSizing"] = new[] { "calculate_position_size" },
        ["SymbolTimelineController.GetSymbolTimeline"] = new[] { "get_symbol_timeline" },
        ["TradePlansController.GetTradePlans"] = new[] { "list_trade_plans" },
        ["TradePlansController.GetExpectancy"] = new[] { "get_strategy_expectancy" },
        ["TradePlansController.GetScenarioSuggestion"] = new[] { "get_scenario_suggestion" },
        ["TradePlansController.GetScenarioAdvisories"] = new[] { "get_scenario_advisories" },
        ["TradePlansController.GetScenarioTemplates"] = new[] { "list_scenario_templates" },
        ["TradePlansController.GetTradePlan"] = new[] { "get_trade_plan" },
        ["TradePlansController.CreateTradePlan"] = new[] { "create_trade_plan" },
        ["TradePlansController.UpdateTradePlan"] = new[] { "update_trade_plan" },
        ["TradePlansController.UpdateTradePlanStatus"] = new[] { "set_trade_plan_status" },
        ["TradePlansController.UpdateStopLoss"] = new[] { "move_stop_loss" },
        ["TradePlansController.GetScenarioHistory"] = new[] { "get_plan_scenario_history" },
        ["TradePlansController.PreviewReview"] = new[] { "preview_plan_review" },
        ["TradePlansController.RecomputeReview"] = new[] { "recompute_plan_review" },
        ["TradePlansController.GetPendingReview"] = new[] { "list_plans_pending_review" },
        ["TradePlansController.GetCampaignAnalytics"] = new[] { "get_campaign_analytics" },
        ["TradePlansController.GetEstimateCalibration"] = new[] { "get_estimate_calibration" },
        ["TradesController.CreateTrade"] = new[] { "create_trade" },
        ["MarketDataController.GetBatchPrices"] = new[] { "get_batch_prices" },
        ["MarketDataController.GetMarketIndex"] = new[] { "get_market_index" },
        ["MarketDataController.GetStockDetail"] = new[] { "get_stock_detail" },
        ["MarketDataController.GetTopFluctuation"] = new[] { "get_top_fluctuation" },
        ["MarketDataController.GetTradingHistorySummary"] = new[] { "get_trading_history_summary" },
        ["MarketEventsController.GetMarketEvents"] = new[] { "get_market_events" },
        ["CompanyDossiersController.NeedingReview"] = new[] { "list_dossiers_needing_review" },
        ["CompanyDossiersController.SuggestedRules"] = new[] { "get_suggested_invalidation_rules" },
        ["DailyRoutinesController.GetHistory"] = new[] { "get_routine_history" },
        ["DailyRoutinesController.GetTemplates"] = new[] { "list_routine_templates" },
        ["DailyRoutinesController.GetSuggestedTemplate"] = new[] { "get_suggested_routine_template" },
        ["PersonalFinanceController.GetProfile"] = new[] { "get_financial_profile" },
        ["PersonalFinanceController.GetGoldPrices"] = new[] { "get_gold_prices" },
        ["CurrencyController.GetRates"] = new[] { "get_exchange_rates" },
        ["CurrencyController.Convert"] = new[] { "convert_currency" },
        ["RiskController.RunStressTest"] = new[] { "get_stress_test" },
        ["SnapshotsController.GetSnapshotAtDate"] = new[] { "get_snapshot_at_date" },
        ["SnapshotsController.GetSnapshotRange"] = new[] { "get_snapshot_range" },
        ["SnapshotsController.CompareSnapshots"] = new[] { "compare_snapshots" },
        ["SnapshotsController.GetTimeline"] = new[] { "get_snapshot_range" },
        ["StrategiesController.GetStrategies"] = new[] { "list_strategies" },
        ["StrategiesController.GetStrategy"] = new[] { "get_strategy" },
        ["StrategiesController.GetPerformance"] = new[] { "get_strategy_performance" },
        ["StrategiesController.CompareStrategies"] = new[] { "compare_strategies" },
        ["BacktestsController.GetAll"] = new[] { "list_backtests" },
        ["BacktestsController.GetById"] = new[] { "get_backtest" },
        ["BacktestsController.GetEquityCurve"] = new[] { "get_backtest_equity_curve" },
        ["BacktestsController.GetTrades"] = new[] { "get_backtest_trades" },
        ["TradesController.GetLastActivity"] = new[] { "get_last_trade_activity" },
        ["FeesController.CalculateCustodyFees"] = new[] { "calculate_custody_fees" },
        ["FeesController.CalculateTransferFees"] = new[] { "calculate_transfer_fees" },
        ["AdvancedAnalyticsController.GetHouseholdPerformance"] = new[] { "get_household_performance" },
        ["AdvancedAnalyticsController.GetBankRates"] = new[] { "get_bank_rates" },
        ["WatchlistsController.GetAll"] = new[] { "list_watchlists" },
        ["WatchlistsController.GetDetail"] = new[] { "get_watchlist" },
        ["WatchlistsController.Create"] = new[] { "create_watchlist" },
        ["WatchlistsController.Update"] = new[] { "update_watchlist" },
        ["WatchlistsController.Delete"] = new[] { "delete_watchlist" },
        ["WatchlistsController.AddItem"] = new[] { "add_watchlist_item" },
        ["WatchlistsController.AddItemsBulk"] = new[] { "add_watchlist_items" },
        ["WatchlistsController.UpdateItem"] = new[] { "update_watchlist_item" },
        ["WatchlistsController.RemoveItem"] = new[] { "remove_watchlist_item" },
        ["WatchlistsController.ImportVn30"] = new[] { "import_vn30" },
        ["AiDigestController.DailyDigest"] = new[] { "get_daily_digest" },
    };

    private static readonly Dictionary<string, string> Excluded = new()
    {
        ["CompanyDossiersController.Confirm"] = "human attestation: the user's own act",
        ["DailyRoutinesController.GetOrCreateTodayRoutine"] = "read via get_daily_routine; creating the routine is a UI action",
        ["DailyRoutinesController.CompleteRoutineItem"] = "human attestation: the user's own act",
        ["DailyRoutinesController.SetRoutineItemNote"] = "human attestation: the user's own act",
        ["DailyRoutinesController.SwitchTemplate"] = "UI preference; low value for an agent",
        ["DailyRoutinesController.CreateCustomTemplate"] = "template authoring is UI-only",
        ["DailyRoutinesController.UpdateCustomTemplate"] = "template authoring is UI-only",
        ["DailyRoutinesController.DeleteCustomTemplate"] = "irreversible: human-only",
        ["MarketEventsController.CrawlVietstockEvents"] = "triggers an upstream crawl: cost and WAF risk, mutates shared data",
        ["LessonsController.Complete"] = "human attestation: a lesson is completed only by answering its questions in the UI",
        ["MoodController.GetToday"] = "duplicate: get_mood_history with no params ends today and carries today's value",
        ["MoodController.MarkOverride"] = "human attestation: the user's own act",
        ["PersonalFinanceController.UpsertProfile"] = "owner decision 2026-12-05: agent reads only",
        ["PersonalFinanceController.UpsertAccount"] = "owner decision 2026-12-05: agent reads only",
        ["PersonalFinanceController.RemoveAccount"] = "owner decision 2026-12-05: agent reads only",
        ["PersonalFinanceController.UpsertDebt"] = "owner decision 2026-12-05: agent reads only",
        ["PersonalFinanceController.RemoveDebt"] = "owner decision 2026-12-05: agent reads only",
        ["PortfoliosController.DeletePortfolio"] = "irreversible: human-only",
        ["TradePlansController.GetOpenForExit"] = "UI picker for the SELL form. No agent tool lists open plans by (portfolio, symbol): list_trade_plans exposes OpenQuantity only for reviewed plans. For an InProgress or Executed plan the agent reads open quantity through preview_plan_review(planId), or calls create_trade(planId, exitLevel) and gets the server's rejection with its reason (same open-quantity gate)",
        ["TemplatesController.GetStrategyTemplates"] = "static system catalog, dropped from the agent surface by the #21 design (root ruling)",
        ["TemplatesController.GetStrategyTemplate"] = "static system catalog, dropped from the agent surface by the #21 design (root ruling)",
        ["TemplatesController.GetRiskProfileTemplates"] = "static system catalog, dropped from the agent surface by the #21 design (root ruling)",
        ["TemplatesController.GetRiskProfileTemplate"] = "static system catalog, dropped from the agent surface by the #21 design (root ruling)",
        ["FeesController.GetFeeConfig"] = "static reference text in the controller; fees are computed by calculate_fees / calculate_custody_fees / calculate_transfer_fees",
        ["TemplatesController.GetTradePlanTemplates"] = "trade-plan template authoring is UI-only (read half of the create/delete flow)",
        ["TemplatesController.CreateTradePlanTemplate"] = "template authoring is UI-only",
        ["TemplatesController.DeleteTradePlanTemplate"] = "irreversible: human-only",
        ["TradePlansController.DeleteTradePlan"] = "irreversible: human-only",
        ["TradePlansController.ReviewTradePlan"] = "human attestation: the user's own act",
        ["TradesController.BulkCreateTrades"] = "CSV-import UI; duplicates create_trade at scale",
        ["TradesController.DeleteTrade"] = "irreversible: human-only",
        ["TradesController.GetTrade"] = "REST stub: returns only the id, no query",
        ["AlertsController.DeleteAlertRule"] = "irreversible: human-only",
        ["CapitalFlowsController.DeleteCapitalFlow"] = "irreversible: human-only",
        ["CorporateActionsController.Delete"] = "irreversible: human-only",
        ["StrategiesController.DeleteStrategy"] = "irreversible: human-only",
        ["TradePlansController.DeleteScenarioTemplate"] = "irreversible: human-only",
        ["TradePlansController.UpdateReviewLessons"] = "human attestation: the user's own act",
    };

    // Lát cắt: R1 trades, R3 utilities (R3 đã xong); W1..W6 ghi (backlog, chưa xây).
    private static readonly Dictionary<string, string> Pending = new()
    {
        ["AlertsController.CreateAlertRule"] = "W1-alerts",
        ["AlertsController.UpdateAlertRule"] = "W1-alerts",
        ["AlertsController.MarkAsRead"] = "W1-alerts",
        ["BacktestsController.RunBacktest"] = "W5-backtest-run",
        ["CapitalFlowsController.RecordCapitalFlow"] = "W2-ledger",
        ["CorporateActionsController.Create"] = "W2-ledger",
        ["CorporateActionsController.Settle"] = "W2-ledger",
        ["MarketEventsController.CreateMarketEvent"] = "W4-plan-leftovers",
        ["PortfoliosController.CreatePortfolio"] = "W6-misc-writes",
        ["PortfoliosController.UpdatePortfolio"] = "W6-misc-writes",
        ["RiskController.SetRiskProfile"] = "W6-misc-writes",
        ["RiskController.SetStopLossTarget"] = "W6-misc-writes",
        ["SnapshotsController.TakeSnapshot"] = "W6-misc-writes",
        ["StrategiesController.CreateStrategy"] = "W3-strategies-links",
        ["StrategiesController.UpdateStrategy"] = "W3-strategies-links",
        ["StrategiesController.LinkTrade"] = "W3-strategies-links",
        ["TradePlansController.SaveScenarioTemplate"] = "W4-plan-leftovers",
        ["TradePlansController.AbortTradePlan"] = "W4-plan-leftovers",
        ["TradePlansController.ExecuteLot"] = "W4-plan-leftovers",
        ["TradePlansController.TriggerExitTarget"] = "W4-plan-leftovers",
        ["TradePlansController.TriggerScenarioNode"] = "W4-plan-leftovers",
        ["TradesController.LinkTradeToPlan"] = "W3-strategies-links",
    };

    private static IEnumerable<Type> UserFacingControllers() =>
        typeof(PortfolioTools).Assembly.GetTypes()
            .Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract)
            .Where(t => !SkippedControllers.ContainsKey(t.Name) && !IsAgentTwin(t));

    private static IEnumerable<string> ActionKeys(IEnumerable<Type> controllers) =>
        controllers.SelectMany(t => t
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m => m.GetCustomAttributes<HttpMethodAttribute>(true).Any())
            .Select(m => $"{t.Name}.{m.Name}"));

    private static IEnumerable<string> AllActionKeys() => ActionKeys(UserFacingControllers());

    [Fact]
    public void Every_user_facing_action_is_covered_excluded_or_pending()
    {
        var listed = Covered.Keys.Concat(Excluded.Keys).Concat(Pending.Keys).ToHashSet();

        AllActionKeys().Where(k => !listed.Contains(k)).Should().BeEmpty(
            "action mới phải có tool MCP (thêm vào Covered), hoặc nằm trong Excluded kèm lý do, hoặc Pending kèm lát cắt PR; " +
            "controller mới cũng vào đây vì action của nó chưa được khai");
    }

    [Fact]
    public void Action_keys_are_unique()
    {
        // Khoá là TênController.TênPhươngThức: hai overload cùng tên sẽ gộp làm một và che mất một action.
        var keys = AllActionKeys().ToList();
        keys.GroupBy(k => k).Where(g => g.Count() > 1).Select(g => g.Key).Should().BeEmpty();
    }

    [Fact]
    public void An_action_sits_in_exactly_one_list()
    {
        var all = Covered.Keys.Concat(Excluded.Keys).Concat(Pending.Keys);
        all.GroupBy(k => k).Where(g => g.Count() > 1).Select(g => g.Key).Should().BeEmpty();
    }

    [Fact]
    public void No_list_names_an_action_that_no_longer_exists()
    {
        var real = AllActionKeys().ToHashSet();
        var stale = Covered.Keys.Concat(Excluded.Keys).Concat(Pending.Keys).Where(k => !real.Contains(k)).ToList();

        stale.Should().BeEmpty("khoá thừa: action đã đổi tên hoặc bị xoá, sửa danh sách cho khớp");
    }

    [Fact]
    public void Skipped_controllers_still_exist_and_agent_twins_are_matched()
    {
        var names = typeof(PortfolioTools).Assembly.GetTypes().Select(t => t.Name).ToHashSet();

        SkippedControllers.Keys.Where(k => !names.Contains(k)).Should().BeEmpty();
        typeof(PortfolioTools).Assembly.GetTypes().Count(t => !t.IsAbstract && typeof(ControllerBase).IsAssignableFrom(t) && IsAgentTwin(t))
            .Should().BeGreaterThan(0, "quy tắc nhận diện bản REST song hành phải còn khớp controller nào đó");
        SkippedControllers.Values.Concat(ToolsWithoutRestTwin.Values)
            .Where(r => string.IsNullOrWhiteSpace(r) || r.Length < 15).Should().BeEmpty("mỗi mục bỏ qua cần lý do thật");
    }

    [Fact]
    public void Covered_tools_are_registered()
    {
        var registered = McpToolDiscoveryTests.Tools().Select(t => t.ProtocolTool.Name).ToHashSet();

        Covered.SelectMany(kv => kv.Value.Select(tool => (kv.Key, tool)))
            .Where(x => !registered.Contains(x.tool)).Should().BeEmpty("tool trong Covered phải được đăng ký thật");
    }

    [Fact]
    public void Every_registered_tool_targets_an_action_or_is_declared_without_a_twin()
    {
        var registered = McpToolDiscoveryTests.Tools().Select(t => t.ProtocolTool.Name).ToHashSet();
        var targeted = Covered.Values.SelectMany(v => v).Concat(ToolsWithoutRestTwin.Keys).ToHashSet();

        registered.Except(targeted).Should().BeEmpty(
            "tool mới phải là đích của một dòng Covered (action REST tương ứng) hoặc khai trong ToolsWithoutRestTwin kèm lý do");
        ToolsWithoutRestTwin.Keys.Where(k => !registered.Contains(k)).Should().BeEmpty();
    }

    [Fact]
    public void Exclusions_and_pending_slices_carry_a_reason()
    {
        Excluded.Where(kv => string.IsNullOrWhiteSpace(kv.Value) || kv.Value.Length < 15).Select(kv => kv.Key).Should().BeEmpty();
        Pending.Where(kv => !System.Text.RegularExpressions.Regex.IsMatch(kv.Value, "^(R[1-3]|W[1-6])-")).Select(kv => kv.Key)
            .Should().BeEmpty("Pending phải ghi lát cắt PR (R1..R3 đọc, W1..W6 ghi)");
    }

    [Fact]
    public void Pending_count_is_pinned_so_closing_a_gap_is_deliberate()
    {
        // Mỗi PR thêm tool phải chuyển dòng Pending sang Covered VÀ hạ con số này; thêm dòng Pending mới cũng phải sửa nó.
        Pending.Count.Should().Be(22, "22 ghi (W1..W6) tại thời điểm kiểm kê 2026-12-06; mọi mục đọc đã có tool hoặc nằm trong Excluded");
    }

    [Fact]
    public void Human_attestations_and_irreversible_deletes_stay_excluded()
    {
        // Phán quyết chủ sở hữu 2026-12-05: hành vi tự xác nhận của người dùng và MỌI xoá không hoàn tác (đã mở rộng cùng ngày) không bao giờ thành tool.
        var mustStay = new[]
        {
            "CompanyDossiersController.Confirm", "TradePlansController.ReviewTradePlan",
            "PortfoliosController.DeletePortfolio", "TradesController.DeleteTrade", "TradePlansController.DeleteTradePlan",
            "TradePlansController.UpdateReviewLessons", "AlertsController.DeleteAlertRule", "CapitalFlowsController.DeleteCapitalFlow",
            "CorporateActionsController.Delete", "StrategiesController.DeleteStrategy",
    };
        var real = AllActionKeys().ToHashSet();
        foreach (var k in mustStay)
        {
            real.Should().Contain(k, "khoá phải là action thật, nếu không test này đang kiểm chuỗi rỗng");
            Excluded.Should().ContainKey(k);
        }
    }
}
