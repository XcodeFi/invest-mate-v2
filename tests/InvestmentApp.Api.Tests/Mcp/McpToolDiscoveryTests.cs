using FluentAssertions;
using InvestmentApp.Api.Mcp;
using InvestmentApp.Application.Common.Interfaces;
using InvestmentApp.Application.Interfaces;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Server;
using Moq;

namespace InvestmentApp.Api.Tests.Mcp;

/// <summary>
/// Discovery-level check: the SDK registers all tools with correct read/destructive
/// annotations. Resolves tools straight from DI (no app boot → no Mongo/secret dependency).
/// </summary>
public class McpToolDiscoveryTests
{
    private static readonly string[] ReadTools =
    {
        "list_trade_plans", "get_trade_plan", "list_portfolios", "list_positions",
        // Đọc sổ lệnh và danh mục (FIFO #27 R1): sao chép truy vấn REST, chủ khóa lấy từ khóa API
        "get_portfolio", "list_trades", "get_last_trade_activity",
        "calculate_fees", "get_symbol_timeline", "list_watchlists", "get_watchlist",
        "list_journals", "get_journal_by_trade", "list_trades_pending_review",
        "list_journal_entries_by_symbol",
        "list_journal_entries",
        // P0 — Decision & Risk Intelligence
        "get_decision_queue", "get_discipline_score", "get_discipline_streak", "get_investment_tree",
        "get_pending_thesis_reviews", "get_portfolio_risk", "get_stop_loss_targets",
        "get_trailing_stop_alerts", "get_scenario_advisories", "get_volatility_sizing",
        // Phase B — daily digest
        "get_daily_digest",
        // P1 — Performance & Wealth Analytics
        "get_performance", "get_equity_curve", "get_monthly_returns",
        "get_savings_comparison", "get_campaign_analytics", "get_net_worth_summary",
        "get_flow_history", "get_adjusted_return",
        // Hồ sơ công ty — agent đọc được và soạn được, KHÔNG ký được (ADR-0011 D2)
        "list_company_dossiers", "get_company_dossier", "get_dossier_gate_status",
        "get_company_fundamentals",
        // Lịch nghỉ giao dịch — nền tính T+2
        "list_market_closures",
        // Dữ liệu thị trường công khai và phân tích kỹ thuật (đợt 1 MCP cho các tính năng)
        "get_stock_price", "get_price_history", "get_market_overview", "search_stocks",
        // VN-Index và so sánh mã với thị trường (FIFO #30 PR-A)
        "get_vnindex_overview", "get_symbol_vs_market",
        "get_technical_analysis", "get_technical_series",
        // Rủi ro mở rộng + kỳ vọng theo R (đợt 2 MCP cho các tính năng)
        "get_risk_profile", "get_drawdown", "get_correlation", "get_portfolio_optimization",
        "get_sector_exposure", "get_risk_budget", "get_strategy_expectancy",
        // Kế hoạch, lãi/lỗ, cảnh báo (đợt 3 MCP)
        "get_scenario_suggestion", "list_scenario_templates", "get_plan_scenario_history", "preview_plan_review",
        "list_plans_pending_review", "get_portfolio_pnl", "get_position_pnl", "get_pnl_summary",
        "list_alert_rules", "get_alert_history",
        // Độ khớp ước lượng (kỳ vọng theo R, đợt 3)
        "get_estimate_calibration",
        // Định cỡ vị thế (dùng chung query với REST) và sự kiện quyền
        "calculate_position_size", "list_corporate_actions",
        // Tiện ích đọc (FIFO #27 R3a)
        "get_batch_prices", "get_market_index", "get_stock_detail", "get_trading_history_summary", "get_top_fluctuation", "get_market_events",
        "list_dossiers_needing_review", "get_suggested_invalidation_rules",
        "get_routine_history", "list_routine_templates", "get_suggested_routine_template",
        "get_financial_profile", "get_gold_prices", "get_exchange_rates", "convert_currency", "get_stress_test",
        // Phí và hiệu suất hộ gia đình (FIFO #27 R3b)
        "calculate_custody_fees", "calculate_transfer_fees", "get_household_performance", "get_bank_rates",
        // Ảnh chụp danh mục, chiến lược, back-test (FIFO #27 R2)
        "get_snapshot_at_date", "get_snapshot_range", "compare_snapshots",
        "list_strategies", "get_strategy", "get_strategy_performance", "compare_strategies",
        "list_backtests", "get_backtest", "get_backtest_equity_curve", "get_backtest_trades",
        // Lịch sử setup Pullback trên một mã (S1)
        "get_signal_setups",
        // Sàng lọc cổ phiếu toàn thị trường (ADR-0020)
        "screen_stocks",
        // Bức tranh đắt/rẻ một mã (ADR-0024)
        "get_valuation_picture",
        // Tâm trạng tự chấm (ADR-0013): chỉ đọc lịch sử
        "get_mood_history",
        // Bài học: chỉ đọc (hoàn thành bài cần người dùng trả lời trong giao diện, ADR-0030)
        "get_learning_progress",
        // Routine hàng ngày: chỉ đọc, không tạo ngày
        "get_daily_routine"
    };

    private static readonly string[] WriteTools =
    {
        "create_trade_plan", "update_trade_plan", "set_trade_plan_status", "move_stop_loss", "create_trade",
        "create_watchlist", "update_watchlist", "delete_watchlist", "add_watchlist_item", "add_watchlist_items",
        "update_watchlist_item", "remove_watchlist_item", "import_vn30",
        "create_journal", "update_journal", "delete_journal",
        "create_journal_entry", "update_journal_entry", "delete_journal_entry",
        "upsert_company_dossier",
        "add_market_closures", "remove_market_closure",
        // Hàng đợi quyết định: agent GIỮ được (có lý do), KHÔNG bán được — xem DecisionTools
        "hold_decision",
        // Tâm trạng: ghi đè một giá trị của hôm nay (không xoá gì) nên Destructive = false tường minh, xem NonDestructiveWriteTools
        "set_today_mood",
        // Tính lại review của kế hoạch đã review (cùng command với nút trên web)
        "recompute_plan_review"
    };

    /// <summary>
    /// Tên tool có dáng "ký/xác nhận": chứa "confirm", hoặc "sign" mà không đi liền "al" (tức không phải "signal": get_signal_setups là
    /// tín hiệu giao dịch, không liên quan việc ký hồ sơ). Tách thành hàm có tên và có test riêng để một lần sửa regex sau này không
    /// âm thầm mở lỗ cho tên kiểu <c>sign_dossier</c>.
    /// </summary>
    internal static bool IsSigningName(string name)
        => name.Contains("confirm", StringComparison.OrdinalIgnoreCase)
           || System.Text.RegularExpressions.Regex.IsMatch(name, "sign(?!al)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    [Theory]
    [InlineData("sign_dossier")]
    [InlineData("confirm_plan")]
    [InlineData("design_x")]
    [InlineData("assign_x")]
    [InlineData("signature")]
    [InlineData("sign_alerts")]
    [InlineData("co_sign")]
    [InlineData("SIGN_DOSSIER")]
    [InlineData("confirm_company_dossier")]
    public void Signing_names_are_flagged(string name) => IsSigningName(name).Should().BeTrue(name);

    [Theory]
    [InlineData("get_signal_setups")]
    [InlineData("list_signals")]
    [InlineData("get_daily_digest")]
    public void Ordinary_names_are_not_flagged(string name) => IsSigningName(name).Should().BeFalse(name);

    internal static IReadOnlyList<McpServerTool> Tools()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        // Register the same services the tools inject — the SDK excludes DI-registered
        // service params from the generated tool schema. Missing a registration would
        // silently leak that param (+ its whole object graph) into the tool's input schema.
        services.AddSingleton(Mock.Of<IMediator>());
        services.AddSingleton(Mock.Of<IFeeCalculationService>());
        services.AddSingleton(Mock.Of<IAiAssistantService>());
        services.AddHttpContextAccessor();
        services.AddMcpServer().WithToolsFromAssembly(typeof(PortfolioTools).Assembly);
        return services.BuildServiceProvider().GetServices<McpServerTool>().ToList();
    }

    [Fact]
    public void Registers_All_129_Tools()
    {
        var names = Tools().Select(t => t.ProtocolTool.Name).ToHashSet();
        foreach (var name in ReadTools.Concat(WriteTools))
            names.Should().Contain(name);
        (ReadTools.Length + WriteTools.Length).Should().Be(130);
    }

    [Fact]
    public void No_Tool_Escapes_The_Guard_Lists()
    {
        // Mọi guard khác trong file này chỉ chạy trên tên nằm trong ReadTools/WriteTools. Thiếu
        // chiều ngược lại thì một tool mới được đăng ký nhưng không có trong danh sách sẽ đi qua
        // TOÀN BỘ guard mà không test nào đỏ: không kiểm ReadOnly, không kiểm schema phẳng, không
        // kiểm rò rỉ service tiêm vào. Chính là hình dạng "luật có nhưng không có đường bắn".
        var registered = Tools().Select(t => t.ProtocolTool.Name).ToHashSet();
        var listed = ReadTools.Concat(WriteTools).ToHashSet();

        registered.Except(listed).Should().BeEmpty(
            "tool mới phải được khai vào ReadTools hoặc WriteTools, nếu không nó thoát mọi guard");
    }

    [Fact]
    public void No_Mcp_Tool_Can_Sign_A_Company_Dossier()
    {
        // Điểm tựa của toàn bộ tính năng hồ sơ công ty: agent soạn được nội dung, chỉ CON NGƯỜI ký.
        // `ConfirmedAt` chỉ đặt được qua endpoint JWT. Một cổng mà agent tự thoả mãn được thì không
        // đo hiểu biết của người bỏ tiền, nó chỉ đo "agent đã điền gì đó" (ADR-0011 D2).
        // Test này tồn tại để lần sau có người thêm tool `confirm_company_dossier` cho tiện thì đỏ
        // ngay, thay vì âm thầm phá bỏ lý do tính năng ra đời.
        var tools = Tools();

        var signingNames = tools.Select(t => t.ProtocolTool.Name)
            .Where(IsSigningName)
            .ToList();
        signingNames.Should().BeEmpty("không tool MCP nào được ký/xác nhận hồ sơ công ty");

        var schemasExposingConfirmedAt = tools
            .Where(t => t.ProtocolTool.InputSchema.ToString()
                .Contains("confirmedAt", StringComparison.OrdinalIgnoreCase))
            .Select(t => t.ProtocolTool.Name)
            .ToList();
        schemasExposingConfirmedAt.Should().BeEmpty("không tool nào được nhận ConfirmedAt làm tham số");
    }

    [Fact]
    public void Read_Tools_Are_ReadOnly()
    {
        var byName = Tools().ToDictionary(t => t.ProtocolTool.Name, t => t.ProtocolTool.Annotations);
        foreach (var name in ReadTools)
            byName[name]!.ReadOnlyHint.Should().BeTrue($"{name} should be read-only");
    }

    /// <summary>Công cụ ghi KHÔNG phá huỷ: ghi đè đúng một giá trị của hôm nay, không xoá gì. Phải khai Destructive = false TƯỜNG MINH.</summary>
    private static readonly string[] NonDestructiveWriteTools = { "set_today_mood" };

    [Fact]
    public void Write_Tools_Are_Destructive()
    {
        var byName = Tools().ToDictionary(t => t.ProtocolTool.Name, t => t.ProtocolTool.Annotations);
        foreach (var name in WriteTools.Except(NonDestructiveWriteTools))
            byName[name]!.DestructiveHint.Should().BeTrue($"{name} should be destructive");
    }

    [Fact]
    public void NonDestructive_Write_Tools_Declare_It_Explicitly_And_Are_Not_ReadOnly()
    {
        var byName = Tools().ToDictionary(t => t.ProtocolTool.Name, t => t.ProtocolTool.Annotations);
        foreach (var name in NonDestructiveWriteTools)
        {
            byName[name]!.DestructiveHint.Should().BeFalse($"{name} khai Destructive = false tường minh");
            byName[name]!.ReadOnlyHint.Should().NotBe(true, $"{name} có ghi dữ liệu nên không được khai ReadOnly");
        }
    }

    [Fact]
    public void Tool_Schemas_Exclude_Injected_Services_And_Include_Real_Args()
    {
        var schema = Tools().ToDictionary(t => t.ProtocolTool.Name, t => t.ProtocolTool.InputSchema.GetRawText());

        // DI-only tool → no injected services surface as tool inputs.
        schema["list_portfolios"].Should().NotContain("mediator").And.NotContain("http");

        // Sync tool injecting IFeeCalculationService → real args present, service absent.
        schema["calculate_fees"].Should().Contain("tradeType").And.Contain("quantity");
        schema["calculate_fees"].Should().NotContain("feeService");

        // create_trade → real args present; mediator/feeService/http/ct excluded.
        schema["create_trade"].Should().Contain("symbol").And.Contain("planId").And.Contain("lotNumber").And.Contain("exitLevel");   // E1: ghi lệnh + chuyển kế hoạch trong một lời gọi
        schema["create_trade"].Should().NotContain("feeService").And.NotContain("mediator");

        // move_stop_loss → dời SL cho kế hoạch đang giữ vị thế; không đi qua update_trade_plan
        // (bản đó chặn cứng plan Executed), nên schema phải tự mang newStopLoss + reason.
        schema["move_stop_loss"].Should().Contain("newStopLoss").And.Contain("reason");
        schema["move_stop_loss"].Should().NotContain("mediator").And.NotContain("http");

        // hold_decision — KHÔNG được phơi tham số action ra schema: mở action là mở lại ExecuteSell,
        // đường vừa bị bỏ khỏi giao diện vì nó ghi lệnh không cho sửa số lượng.
        schema["hold_decision"].Should().Contain("note").And.Contain("decisionId");
        schema["hold_decision"].Should().NotContain("action").And.NotContain("mediator");

        // P0 risk tools → portfolioId arg present; injected services absent.
        schema["get_portfolio_risk"].Should().Contain("portfolioId").And.NotContain("mediator");
        schema["get_stop_loss_targets"].Should().Contain("portfolioId").And.NotContain("mediator");
        schema["get_trailing_stop_alerts"].Should().Contain("portfolioId").And.NotContain("mediator");

        // get_daily_digest — no-args tool; injected services must not leak.
        schema["get_daily_digest"].Should().NotContain("aiAssistant").And.NotContain("http");

        // P1 analytics tools → real args present; injected services absent.
        schema["get_performance"].Should().Contain("portfolioId").And.NotContain("mediator");
        schema["get_savings_comparison"].Should().Contain("annualRate").And.NotContain("mediator");
        schema["get_flow_history"].Should().Contain("from").And.Contain("to").And.NotContain("mediator");

        // Market data tools → real args present; injected services absent.
        schema["get_stock_price"].Should().Contain("symbol").And.NotContain("mediator");
        schema["get_price_history"].Should().Contain("from").And.Contain("to").And.NotContain("mediator");
        schema["get_technical_series"].Should().Contain("lastN").And.NotContain("mediator");
    }

    [Fact]
    public void No_Tool_Takes_A_UserId_Parameter()
    {
        // Người gọi chỉ được là người gọi: UserId lấy từ claim `sub` của khoá API, không bao giờ từ tham số mà agent gửi lên.
        // Một tham số userId (hay owner/ownerId/user) trong schema là lỗ ghi/đọc chéo người dùng.
        foreach (var tool in Tools())
        {
            var schema = tool.ProtocolTool.InputSchema;
            if (!schema.TryGetProperty("properties", out var props)) continue;
            props.EnumerateObject().Select(p => p.Name).Should()
                .NotContain(n => n.Contains("userid", StringComparison.OrdinalIgnoreCase)
                              || n.Equals("user", StringComparison.OrdinalIgnoreCase)
                              || n.Contains("owner", StringComparison.OrdinalIgnoreCase),
                    $"{tool.ProtocolTool.Name} không được nhận định danh người dùng từ tham số");
        }
    }

    [Fact]
    public void No_Tool_Wraps_Its_Args_In_A_Command_Object()
    {
        // Taking a MediatR command as the tool parameter generates a nested {"command":{...}}
        // schema — callers sending flat args fail with "missing ... required parameter 'command'".
        // Every tool must expose its arguments flat, like create_trade does.
        foreach (var tool in Tools())
        {
            var schema = tool.ProtocolTool.InputSchema;
            if (!schema.TryGetProperty("properties", out var props)) continue;
            props.EnumerateObject().Select(p => p.Name).Should()
                .NotContain("command", $"{tool.ProtocolTool.Name} must take flat args, not a command wrapper");
        }
    }

    [Fact]
    public void List_Trades_Description_Pins_The_Paged_Response_Shape()
    {
        // Agent đọc mô tả để biết hình dạng trả về; đổi tên trường trả về mà quên mô tả thì agent đọc sai.
        var tool = Tools().Single(t => t.ProtocolTool.Name == "list_trades");

        tool.ProtocolTool.Description.Should()
            .Contain("có phân trang (items, totalCount, page, pageSize, totalPages)");
    }

    [Fact]
    public void Optional_Params_Are_Not_Required_In_Schema()
    {
        // Params with C# defaults must drop out of the schema's "required" array —
        // otherwise spec-compliant hosts can't omit them despite "bỏ trống = ..." descriptions.
        var schema = Tools().ToDictionary(t => t.ProtocolTool.Name, t => t.ProtocolTool.InputSchema);

        static string[] Required(System.Text.Json.JsonElement el) =>
            el.TryGetProperty("required", out var req)
                ? req.EnumerateArray().Select(e => e.GetString()!).ToArray()
                : Array.Empty<string>();

        // Write tools: only genuinely mandatory fields are required; the rest are omittable.
        Required(schema["create_journal_entry"]).Should()
            .BeEquivalentTo(new[] { "symbol", "entryType", "title", "content" });
        Required(schema["update_journal_entry"]).Should().BeEquivalentTo(new[] { "id" });
        Required(schema["create_journal"]).Should().BeEquivalentTo(new[] { "tradeId", "portfolioId" });
        Required(schema["create_trade_plan"]).Should()
            .BeEquivalentTo(new[] { "symbol", "entryPrice", "stopLoss", "target", "quantity" });
        Required(schema["create_watchlist"]).Should().BeEquivalentTo(new[] { "name" });
        Required(schema["import_vn30"]).Should().BeEmpty();
        Required(schema["update_journal"]).Should().BeEquivalentTo(new[] { "id" });
        Required(schema["update_trade_plan"]).Should().BeEquivalentTo(new[] { "id" });
        Required(schema["set_trade_plan_status"]).Should().BeEquivalentTo(new[] { "id", "status" }, "purpose/hypothesis là tuỳ chọn (FIFO #23 P1a)");
        // reason là tuỳ chọn ở tầng schema — bắt buộc hay không do entity quyết theo chiều dời SL,
        // nên đánh dấu required ở đây sẽ chặn cả trường hợp siết SL vốn không cần lý do.
        Required(schema["move_stop_loss"]).Should().BeEquivalentTo(new[] { "id", "newStopLoss" });
        // decisionId + note bắt buộc; phạm vi dập cảnh báo (tradePlanId/symbol/portfolioId) tuỳ chọn
        // ở schema vì item nào có gì thì truyền cái đó — handler đòi ít nhất một trong hai.
        Required(schema["hold_decision"]).Should().BeEquivalentTo(new[] { "decisionId", "note" });
        Required(schema["update_watchlist"]).Should().BeEquivalentTo(new[] { "id", "name" });
        Required(schema["add_watchlist_item"]).Should().BeEquivalentTo(new[] { "id", "symbol" });
        Required(schema["add_watchlist_items"]).Should().BeEquivalentTo(new[] { "id", "symbols" });   // note tuỳ chọn
        Required(schema["update_watchlist_item"]).Should().BeEquivalentTo(new[] { "id", "symbol" });

        Required(schema["get_savings_comparison"]).Should().BeEquivalentTo(new[] { "portfolioId" });
        Required(schema["get_flow_history"]).Should().BeEquivalentTo(new[] { "portfolioId" });
        Required(schema["get_campaign_analytics"]).Should().BeEmpty();

        // Tool đọc có bộ lọc tùy chọn: agent bỏ trống thì phải gọi được.
        Required(schema["list_positions"]).Should().BeEmpty();
        Required(schema["get_portfolio"]).Should().BeEquivalentTo(new[] { "id" });
        Required(schema["list_trades"]).Should().BeEquivalentTo(new[] { "portfolioId" }, "symbol, tradeType, page, pageSize đều tuỳ chọn (thiếu `= null` thì SDK đẩy vào required)");
        schema["list_trades"].GetProperty("properties").EnumerateObject().Select(p => p.Name).Should().Contain(new[] { "portfolioId", "symbol", "tradeType", "page", "pageSize" });
        Required(schema["get_last_trade_activity"]).Should().BeEmpty();
        Required(schema["list_trade_plans"]).Should().BeEmpty();
        Required(schema["list_journals"]).Should().BeEmpty();
        Required(schema["list_trades_pending_review"]).Should().BeEmpty();
        Required(schema["get_discipline_score"]).Should().BeEmpty();
        Required(schema["get_investment_tree"]).Should().BeEmpty();
        Required(schema["get_symbol_timeline"]).Should().BeEquivalentTo(new[] { "symbol" });

        // Kịch bản kết quả: tham số tuỳ chọn, không được đẩy vào required (agent bỏ trống vẫn gọi được).
        schema["create_trade_plan"].GetProperty("properties").TryGetProperty("scenarios", out _).Should().BeTrue();
        schema["update_trade_plan"].GetProperty("properties").TryGetProperty("scenarios", out _).Should().BeTrue();
        schema["set_trade_plan_status"].GetProperty("properties").TryGetProperty("evGateReason", out _).Should().BeTrue();
        Required(schema["create_trade_plan"]).Should().NotContain("scenarios");
        Required(schema["update_trade_plan"]).Should().NotContain("scenarios");
        Required(schema["set_trade_plan_status"]).Should().NotContain("evGateReason");

        // Rủi ro mở rộng: danh mục bắt buộc; sector exposure cần thêm mã và giá trị dự kiến; kỳ vọng theo R không có tham số.
        foreach (var name in new[] { "get_risk_profile", "get_drawdown", "get_correlation", "get_portfolio_optimization", "get_risk_budget" })
            Required(schema[name]).Should().BeEquivalentTo(new[] { "portfolioId" }, name);
        Required(schema["get_sector_exposure"]).Should().BeEquivalentTo(new[] { "portfolioId", "symbol", "addValue" });
        Required(schema["get_strategy_expectancy"]).Should().BeEmpty();
        Required(schema["get_estimate_calibration"]).Should().BeEmpty("strategyId là tuỳ chọn");

        // Định cỡ vị thế: chỉ ba số bắt buộc; useHistory/strategyId và mọi đầu vào Kelly/ATR là tuỳ chọn (thiếu "= null" thì SDK đẩy vào required)
        Required(schema["calculate_position_size"]).Should()
            .BeEquivalentTo(new[] { "accountBalance", "entryPrice", "stopLoss" });
        schema["calculate_position_size"].GetProperty("properties").EnumerateObject().Select(p => p.Name).Should()
            .Contain(new[] { "useHistory", "strategyId", "riskPercent", "maxPositionPercent", "atr", "winRate" });
        Required(schema["list_corporate_actions"]).Should().BeEmpty("symbol và portfolioId đều tuỳ chọn");
        // FIFO #27 R3a: tham số tuỳ chọn không được vào required (thiếu "= null" thì SDK đẩy vào)
        Required(schema["get_batch_prices"]).Should().BeEquivalentTo(new[] { "symbols" });
        Required(schema["get_market_index"]).Should().BeEquivalentTo(new[] { "indexSymbol" });
        Required(schema["get_stock_detail"]).Should().BeEquivalentTo(new[] { "symbol" });
        Required(schema["get_trading_history_summary"]).Should().BeEquivalentTo(new[] { "symbol" });
        Required(schema["get_top_fluctuation"]).Should().BeEmpty("floor là tuỳ chọn");
        Required(schema["get_market_events"]).Should().BeEquivalentTo(new[] { "symbol" });
        Required(schema["list_dossiers_needing_review"]).Should().BeEmpty();
        Required(schema["get_suggested_invalidation_rules"]).Should().BeEquivalentTo(new[] { "symbol" });
        Required(schema["get_routine_history"]).Should().BeEmpty("days là tuỳ chọn");
        Required(schema["list_routine_templates"]).Should().BeEmpty();
        Required(schema["get_suggested_routine_template"]).Should().BeEmpty("localDate là tuỳ chọn");
        Required(schema["get_financial_profile"]).Should().BeEmpty();
        Required(schema["get_gold_prices"]).Should().BeEmpty();
        Required(schema["get_exchange_rates"]).Should().BeEmpty("baseCurrency là tuỳ chọn");
        Required(schema["convert_currency"]).Should().BeEquivalentTo(new[] { "amount", "from", "to" });
        Required(schema["get_stress_test"]).Should().BeEquivalentTo(new[] { "portfolioId", "marketChangePercent" });
        // FIFO #27 R3b
        Required(schema["calculate_custody_fees"]).Should().BeEquivalentTo(new[] { "stockCount", "bondCount" });
        Required(schema["calculate_transfer_fees"]).Should().BeEquivalentTo(new[] { "transferAmount" });
        Required(schema["get_household_performance"]).Should().BeEmpty();
        Required(schema["get_bank_rates"]).Should().BeEmpty();
        // FIFO #27 R2: ảnh chụp / chiến lược / back-test; from, to, lastN, limit là tuỳ chọn (thiếu "= null" thì vào required)
        Required(schema["get_snapshot_at_date"]).Should().BeEquivalentTo(new[] { "portfolioId", "date" });
        Required(schema["get_snapshot_range"]).Should().BeEquivalentTo(new[] { "portfolioId" });
        Required(schema["compare_snapshots"]).Should().BeEquivalentTo(new[] { "portfolioId", "date1", "date2" });
        Required(schema["list_strategies"]).Should().BeEmpty();
        Required(schema["get_strategy"]).Should().BeEquivalentTo(new[] { "strategyId" });
        Required(schema["get_strategy_performance"]).Should().BeEquivalentTo(new[] { "strategyId" });
        Required(schema["compare_strategies"]).Should().BeEquivalentTo(new[] { "strategyIds" });
        Required(schema["list_backtests"]).Should().BeEmpty();
        Required(schema["get_backtest"]).Should().BeEquivalentTo(new[] { "backtestId" });
        Required(schema["get_backtest_equity_curve"]).Should().BeEquivalentTo(new[] { "backtestId" });
        Required(schema["get_backtest_trades"]).Should().BeEquivalentTo(new[] { "backtestId" });

        Required(schema["recompute_plan_review"]).Should().BeEquivalentTo(new[] { "planId" });
        Required(schema["get_signal_setups"]).Should().BeEquivalentTo(new[] { "symbol" });
        Required(schema["get_mood_history"]).Should().BeEmpty("from và to đều tuỳ chọn (thiếu `= null` thì SDK đẩy vào required)");
        Required(schema["set_today_mood"]).Should().BeEquivalentTo(new[] { "mood" });
        Required(schema["get_learning_progress"]).Should().BeEmpty("topicId là tuỳ chọn (thiếu `= null` thì SDK đẩy vào required)");
        schema["get_learning_progress"].GetProperty("properties").EnumerateObject().Select(p => p.Name).Should().Contain("topicId");
        Required(schema["screen_stocks"]).Should().BeEmpty("mọi tham số của screen_stocks đều tuỳ chọn (thiếu `= null` thì SDK đẩy vào required)");
        schema["screen_stocks"].GetProperty("properties").EnumerateObject().Select(p => p.Name).Should()
            .Contain(new[] { "floors", "includeUpcom", "minAdtv", "minPrice", "minCap", "minRoe", "maxPe", "minRs3m", "skipQualityLayer", "includeExcluded", "excludedSkip", "excludedTake", "lookupSymbol", "characterTags", "preset" });

        // Đợt 3: kế hoạch / lãi-lỗ / cảnh báo
        Required(schema["get_scenario_suggestion"]).Should().BeEquivalentTo(new[] { "symbol", "entryPrice" });
        foreach (var name in new[] { "list_scenario_templates", "list_plans_pending_review", "get_pnl_summary", "list_alert_rules", "get_alert_history" })
            Required(schema[name]).Should().BeEmpty(name);
        foreach (var name in new[] { "get_plan_scenario_history", "preview_plan_review" })
            Required(schema[name]).Should().BeEquivalentTo(new[] { "planId" }, name);
        Required(schema["get_portfolio_pnl"]).Should().BeEquivalentTo(new[] { "portfolioId" });
        Required(schema["get_position_pnl"]).Should().BeEquivalentTo(new[] { "portfolioId", "symbol" });

        // Dữ liệu thị trường: chỉ mã/từ khoá là bắt buộc; from/to/lastN bỏ trống phải gọi được.
        Required(schema["get_stock_price"]).Should().BeEquivalentTo(new[] { "symbol" });
        Required(schema["get_price_history"]).Should().BeEquivalentTo(new[] { "symbol" });
        Required(schema["get_market_overview"]).Should().BeEmpty();
        Required(schema["get_vnindex_overview"]).Should().BeEmpty();
        Required(schema["get_symbol_vs_market"]).Should().BeEquivalentTo(new[] { "symbol" });
        Required(schema["search_stocks"]).Should().BeEquivalentTo(new[] { "keyword" });
        Required(schema["get_technical_analysis"]).Should().BeEquivalentTo(new[] { "symbol" });
        Required(schema["get_technical_series"]).Should().BeEquivalentTo(new[] { "symbol" });
        Required(schema["list_journal_entries_by_symbol"]).Should().BeEquivalentTo(new[] { "symbol" });
        Required(schema["list_journal_entries"]).Should().BeEmpty();   // from/to tuỳ chọn, phải rơi khỏi required
        Required(schema["set_trade_plan_status"]).Should().BeEquivalentTo(new[] { "id", "status" });   // evGateReason tuỳ chọn
        Required(schema["create_trade"]).Should()
            .BeEquivalentTo(new[] { "symbol", "tradeType", "quantity", "price" });
    }

    [Fact]
    public void Nullable_Params_Are_Never_Required_In_Schema()
    {
        // Nullable mà thiếu "= null" thì SDK vẫn đẩy vào required → agent bỏ trống là nổ
        // "missing a value for the required parameter". Quét mọi tool để tool mới không lặp lại.
        var nullability = new System.Reflection.NullabilityInfoContext();
        var methods = typeof(PortfolioTools).Assembly.GetTypes()
            .SelectMany(t => t.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
            .Select(m => (Method: m, Attr: m.GetCustomAttributes(typeof(McpServerToolAttribute), false)
                .Cast<McpServerToolAttribute>().FirstOrDefault()))
            .Where(x => x.Attr?.Name != null)
            .ToDictionary(x => x.Attr!.Name!, x => x.Method);

        var offenders = new List<string>();
        foreach (var tool in Tools())
        {
            var schema = tool.ProtocolTool.InputSchema;
            if (!schema.TryGetProperty("required", out var req)) continue;
            var method = methods[tool.ProtocolTool.Name];
            foreach (var name in req.EnumerateArray().Select(e => e.GetString()!))
            {
                var p = method.GetParameters().Single(x => x.Name == name);
                var isNullable = Nullable.GetUnderlyingType(p.ParameterType) != null
                    || nullability.Create(p).WriteState == System.Reflection.NullabilityState.Nullable;
                if (isNullable) offenders.Add($"{tool.ProtocolTool.Name}.{name}");
            }
        }

        offenders.Should().BeEmpty(string.Join(", ", offenders));
    }
}
