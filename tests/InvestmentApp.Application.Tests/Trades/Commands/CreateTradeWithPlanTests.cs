using FluentAssertions;
using Moq;
using InvestmentApp.Application.Common.Interfaces;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.TradePlans.Services;
using InvestmentApp.Application.Trades.Commands.CreateTrade;
using InvestmentApp.Domain.Entities;

namespace InvestmentApp.Application.Tests.Trades.Commands;

/// <summary>E1: CreateTrade(PlanId) ghi lệnh và chuyển kế hoạch trong MỘT lời gọi; kiểm hết trong bộ nhớ trước khi ghi.</summary>
public class CreateTradeWithPlanTests
{
    private readonly Mock<ITradeRepository> _tradeRepo = new();
    private readonly Mock<IPortfolioRepository> _portfolioRepo = new();
    private readonly Mock<ITradePlanRepository> _planRepo = new();
    private readonly Mock<IAuditService> _audit = new();
    private readonly Mock<ICorporateActionRepository> _corp = new();
    private readonly Mock<ICampaignReviewService> _review = new();
    private readonly Portfolio _portfolio = new("user1", "P", 1_000_000_000m);
    private readonly CreateTradeCommandHandler _handler;

    public CreateTradeWithPlanTests()
    {
        _portfolioRepo.Setup(r => r.GetByIdAsync(_portfolio.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_portfolio);
        _portfolioRepo.Setup(r => r.GetByUserIdAsync("user1", It.IsAny<CancellationToken>())).ReturnsAsync(new[] { _portfolio });
        _tradeRepo.Setup(r => r.GetByTradePlanIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<Trade>());
        _corp.Setup(r => r.GetByPortfolioIdAndSymbolAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<CorporateAction>());
        SetOpenQuantity(100);
        _handler = new CreateTradeCommandHandler(_tradeRepo.Object, _portfolioRepo.Object, _audit.Object, _planRepo.Object, new PlanFillChain(), _corp.Object, _review.Object);
    }

    private void SetOpenQuantity(decimal? open) =>
        _review.Setup(r => r.CalculateMetrics(It.IsAny<TradePlan>(), It.IsAny<IEnumerable<Trade>>(), It.IsAny<IEnumerable<CorporateAction>>()))
            .Returns(new CampaignReviewData { OpenQuantity = open });

    private TradePlan OpenBuyPlan(bool executed = false)
    {
        var plan = Plan("Buy");
        plan.MarkReady(); plan.MarkInProgress();
        if (executed) plan.Execute("buy-1");
        return plan;
    }

    private TradePlan Plan(string direction = "Buy", string? userId = "user1", string? portfolioId = "own", string symbol = "VNM", string? thesis = "Luận điểm đủ dài để qua cổng kỷ luật")
    {
        var plan = new TradePlan(userId!, symbol, direction, 80_000m, 75_000m, 90_000m, 100, portfolioId == "own" ? _portfolio.Id : portfolioId, thesis: thesis);
        _planRepo.Setup(r => r.GetByIdAsync(plan.Id, It.IsAny<CancellationToken>())).ReturnsAsync(plan);
        return plan;
    }

    private CreateTradeCommand Cmd(TradePlan plan, string type = "BUY", string symbol = "VNM", int? lot = null, int qty = 100) => new()
    {
        UserId = "user1", PortfolioId = _portfolio.Id, Symbol = symbol, TradeType = type, Quantity = qty, Price = 80_000m,
        PlanId = plan.Id, LotNumber = lot
    };

    private void NothingWritten()
    {
        _tradeRepo.Verify(r => r.AddAsync(It.IsAny<Trade>(), It.IsAny<CancellationToken>()), Times.Never);
        _portfolioRepo.Verify(r => r.UpdateAsync(It.IsAny<Portfolio>(), It.IsAny<CancellationToken>()), Times.Never);
        _planRepo.Verify(r => r.UpdateAsync(It.IsAny<TradePlan>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Buy_on_draft_plan_creates_trade_and_executes_plan_in_one_call()
    {
        var plan = Plan();
        Trade? saved = null;
        _tradeRepo.Setup(r => r.AddAsync(It.IsAny<Trade>(), It.IsAny<CancellationToken>())).Callback<Trade, CancellationToken>((t, _) => saved = t);

        var id = await _handler.Handle(Cmd(plan), CancellationToken.None);

        plan.Status.Should().Be(TradePlanStatus.Executed);
        plan.TradeId.Should().Be(id);
        saved!.TradePlanId.Should().Be(plan.Id);
        _planRepo.Verify(r => r.UpdateAsync(plan, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Sell_on_sell_direction_plan_in_progress_executes_plan()
    {
        var plan = Plan("Sell");
        plan.MarkReady(); plan.MarkInProgress();

        await _handler.Handle(Cmd(plan, "SELL"), CancellationToken.None);

        plan.Status.Should().Be(TradePlanStatus.Executed);
    }

    [Fact]
    public async Task Missing_plan_and_foreign_plan_give_the_same_not_found_and_write_nothing()
    {
        var foreign = Plan(userId: "someone-else");
        var missing = new CreateTradeCommand { UserId = "user1", PortfolioId = _portfolio.Id, Symbol = "VNM", TradeType = "BUY", Quantity = 1, Price = 1, PlanId = "nope" };

        var a = async () => await _handler.Handle(Cmd(foreign), CancellationToken.None);
        var b = async () => await _handler.Handle(missing, CancellationToken.None);

        var ea = (await a.Should().ThrowAsync<KeyNotFoundException>()).Which;
        var eb = (await b.Should().ThrowAsync<KeyNotFoundException>()).Which;
        ea.Message.Should().Be("Không tìm thấy kế hoạch");
        eb.Message.Should().Be(ea.Message, "kế hoạch không có và kế hoạch của người khác phải giống hệt nhau");
        NothingWritten();
        foreign.Status.Should().Be(TradePlanStatus.Draft);
    }

    [Fact]
    public async Task Plan_of_another_portfolio_is_rejected_before_any_write()
    {
        var plan = Plan(portfolioId: "other-portfolio");
        var act = async () => await _handler.Handle(Cmd(plan), CancellationToken.None);
        await act.Should().ThrowAsync<ArgumentException>();
        NothingWritten();
    }

    [Fact]
    public async Task Symbol_mismatch_is_rejected_before_any_write()
    {
        var plan = Plan(symbol: "VNM");
        var act = async () => await _handler.Handle(Cmd(plan, symbol: "FPT"), CancellationToken.None);
        await act.Should().ThrowAsync<ArgumentException>();
        NothingWritten();
    }

    // ---- SELL vào kế hoạch Mua = ghi nhận THOÁT (không phải khớp) ----

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Sell_on_open_buy_plan_is_an_exit_links_trade_adds_trade_id_and_keeps_status(bool executed)
    {
        var plan = OpenBuyPlan(executed);
        var statusBefore = plan.Status;
        Trade? saved = null;
        _tradeRepo.Setup(r => r.AddAsync(It.IsAny<Trade>(), It.IsAny<CancellationToken>())).Callback<Trade, CancellationToken>((t, _) => saved = t);

        var id = await _handler.Handle(Cmd(plan, "SELL", qty: 50), CancellationToken.None);

        plan.Status.Should().Be(statusBefore);
        plan.TradeIds.Should().Contain(id);
        plan.TradeId.Should().NotBe(id);   // TradeId là lệnh VÀO, lệnh thoát không ghi đè
        saved!.TradePlanId.Should().Be(plan.Id);
        _planRepo.Verify(r => r.UpdateAsync(plan, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("draft")]
    [InlineData("ready")]
    [InlineData("cancelled")]
    [InlineData("reviewed")]
    public async Task Exit_is_400_with_clear_message_when_plan_holds_no_position_and_writes_nothing(string state)
    {
        var plan = Plan("Buy");
        if (state == "ready") plan.MarkReady();
        if (state == "cancelled") plan.Cancel();
        if (state == "reviewed") { plan.MarkReady(); plan.MarkInProgress(); plan.Execute("buy-1"); plan.MarkReviewed(new CampaignReviewData()); }

        var act = async () => await _handler.Handle(Cmd(plan, "SELL", qty: 50), CancellationToken.None);

        var ex = (await act.Should().ThrowAsync<ArgumentException>()).Which;
        ex.Message.Should().Contain(state == "reviewed" ? "đã review" : "chưa có vị thế");
        NothingWritten();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(40)]
    public async Task Exit_larger_than_open_quantity_or_with_no_open_quantity_is_400_and_writes_nothing(int open)
    {
        var plan = OpenBuyPlan();
        SetOpenQuantity(open);

        var act = async () => await _handler.Handle(Cmd(plan, "SELL", qty: 50), CancellationToken.None);

        (await act.Should().ThrowAsync<ArgumentException>()).Which.Message.Should().Contain("vượt");
        NothingWritten();
        plan.TradeIds.Should().BeNull();
    }

    [Fact]
    public async Task Exit_with_level_triggers_that_target_and_a_second_use_of_the_level_is_rejected_before_any_write()
    {
        var plan = OpenBuyPlan();
        plan.SetExitTargets(new List<ExitTarget> { new() { Level = 1, ActionType = ExitActionType.TakeProfit, Price = 90_000m } });
        var cmd = Cmd(plan, "SELL", qty: 50); cmd.ExitLevel = 1;

        var id = await _handler.Handle(cmd, CancellationToken.None);
        plan.ExitTargets!.Single().IsTriggered.Should().BeTrue();
        plan.ExitTargets!.Single().TradeId.Should().Be(id);

        _tradeRepo.Invocations.Clear(); _planRepo.Invocations.Clear(); _portfolioRepo.Invocations.Clear();
        var again = async () => await _handler.Handle(cmd, CancellationToken.None);
        await again.Should().ThrowAsync<InvalidOperationException>();
        NothingWritten();
    }

    [Fact]
    public async Task Exit_with_unknown_level_is_rejected_before_any_write()
    {
        var plan = OpenBuyPlan();
        var cmd = Cmd(plan, "SELL", qty: 50); cmd.ExitLevel = 7;
        var act = async () => await _handler.Handle(cmd, CancellationToken.None);
        await act.Should().ThrowAsync<ArgumentException>();
        NothingWritten();
    }

    [Fact]
    public async Task Exit_into_a_foreign_portfolio_or_with_a_foreign_plan_is_refused_and_writes_nothing()
    {
        var plan = OpenBuyPlan();
        var otherPortfolio = new Portfolio("user2", "Q", 1m);
        _portfolioRepo.Setup(r => r.GetByIdAsync(otherPortfolio.Id, It.IsAny<CancellationToken>())).ReturnsAsync(otherPortfolio);
        var cmd = Cmd(plan, "SELL", qty: 50); cmd.PortfolioId = otherPortfolio.Id;
        var foreignPortfolio = async () => await _handler.Handle(cmd, CancellationToken.None);
        await foreignPortfolio.Should().ThrowAsync<UnauthorizedAccessException>();

        var foreign = Plan("Buy", userId: "user2"); foreign.MarkReady(); foreign.MarkInProgress();
        var foreignPlan = async () => await _handler.Handle(Cmd(foreign, "SELL", qty: 50), CancellationToken.None);
        await foreignPlan.Should().ThrowAsync<KeyNotFoundException>();
        NothingWritten();
        foreign.TradeIds.Should().BeNull();
    }

    [Fact]
    public async Task Exit_plan_save_failure_compensates_like_a_fill()
    {
        var plan = OpenBuyPlan();
        string? tradeId = null;
        _tradeRepo.Setup(r => r.AddAsync(It.IsAny<Trade>(), It.IsAny<CancellationToken>())).Callback<Trade, CancellationToken>((t, _) => tradeId = t.Id);
        _planRepo.Setup(r => r.UpdateAsync(It.IsAny<TradePlan>(), It.IsAny<CancellationToken>())).ThrowsAsync(new TimeoutException("db"));

        var act = async () => await _handler.Handle(Cmd(plan, "SELL", qty: 50), CancellationToken.None);

        await act.Should().ThrowAsync<TimeoutException>();
        _tradeRepo.Verify(r => r.DeleteAsync(tradeId!, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Buy_with_sell_direction_plan_is_rejected()
    {
        var plan = Plan("Sell");
        var act = async () => await _handler.Handle(Cmd(plan, "BUY"), CancellationToken.None);
        await act.Should().ThrowAsync<ArgumentException>();
        NothingWritten();
    }

    [Fact]
    public async Task Discipline_gate_applies_on_this_path_too_plan_without_thesis_writes_nothing()
    {
        var plan = Plan(thesis: null);
        var act = async () => await _handler.Handle(Cmd(plan), CancellationToken.None);
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*Thesis*");
        NothingWritten();
    }

    [Fact]
    public async Task Cancelled_plan_is_rejected_and_nothing_is_written()
    {
        var plan = Plan();
        plan.Cancel();
        var act = async () => await _handler.Handle(Cmd(plan), CancellationToken.None);
        await act.Should().ThrowAsync<InvalidOperationException>();
        NothingWritten();
    }

    [Fact]
    public async Task Lot_fill_executes_that_lot_and_missing_or_filled_lot_writes_nothing()
    {
        var plan = Plan();
        plan.SetLots(EntryMode.ScalingIn, new List<PlanLot>
        {
            new() { LotNumber = 1, PlannedPrice = 80_000m, PlannedQuantity = 50 },
            new() { LotNumber = 2, PlannedPrice = 78_000m, PlannedQuantity = 50 },
        });

        var missing = async () => await _handler.Handle(Cmd(plan, lot: 9), CancellationToken.None);
        await missing.Should().ThrowAsync<ArgumentException>();
        NothingWritten();

        var id = await _handler.Handle(Cmd(plan, lot: 1), CancellationToken.None);
        plan.Lots!.Single(l => l.LotNumber == 1).TradeId.Should().Be(id);
        plan.Status.Should().Be(TradePlanStatus.InProgress);

        _tradeRepo.Invocations.Clear(); _planRepo.Invocations.Clear(); _portfolioRepo.Invocations.Clear();
        var again = async () => await _handler.Handle(Cmd(plan, lot: 1), CancellationToken.None);
        await again.Should().ThrowAsync<InvalidOperationException>();
        NothingWritten();
    }

    [Fact]
    public async Task Plan_save_failure_deletes_the_trade_and_removes_it_from_the_portfolio_then_rethrows()
    {
        var plan = Plan();
        string? tradeId = null;
        _tradeRepo.Setup(r => r.AddAsync(It.IsAny<Trade>(), It.IsAny<CancellationToken>())).Callback<Trade, CancellationToken>((t, _) => tradeId = t.Id);
        _planRepo.Setup(r => r.UpdateAsync(It.IsAny<TradePlan>(), It.IsAny<CancellationToken>())).ThrowsAsync(new TimeoutException("db"));

        var act = async () => await _handler.Handle(Cmd(plan), CancellationToken.None);

        await act.Should().ThrowAsync<TimeoutException>();
        _tradeRepo.Verify(r => r.DeleteAsync(tradeId!, It.IsAny<CancellationToken>()), Times.Once);
        _portfolio.Trades.Should().BeEmpty();
        _portfolioRepo.Verify(r => r.UpdateAsync(_portfolio, It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task Audit_entry_records_plan_lot_and_exit_level()
    {
        var plan = OpenBuyPlan();
        plan.SetExitTargets(new List<ExitTarget> { new() { Level = 2, ActionType = ExitActionType.TakeProfit, Price = 90_000m } });
        AuditEntry? entry = null;
        _audit.Setup(a => a.LogAsync(It.IsAny<AuditEntry>(), It.IsAny<CancellationToken>())).Callback<AuditEntry, CancellationToken>((e, _) => entry = e);
        var cmd = Cmd(plan, "SELL", qty: 50); cmd.ExitLevel = 2;

        await _handler.Handle(cmd, CancellationToken.None);

        var meta = System.Text.Json.JsonSerializer.Serialize(entry!.Metadata);
        meta.Should().Contain($"\"PlanId\":\"{plan.Id}\"").And.Contain("\"ExitLevel\":2").And.Contain("\"LotNumber\":null");
    }

    [Fact]
    public async Task Without_plan_id_behaviour_is_unchanged()
    {
        var cmd = new CreateTradeCommand { UserId = "user1", PortfolioId = _portfolio.Id, Symbol = "VNM", TradeType = "SELL", Quantity = 1, Price = 1 };
        await _handler.Handle(cmd, CancellationToken.None);
        _planRepo.Verify(r => r.GetByIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
