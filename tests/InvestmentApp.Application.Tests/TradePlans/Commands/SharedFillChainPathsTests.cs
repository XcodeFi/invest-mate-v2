using FluentAssertions;
using Moq;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.TradePlans.Commands.ExecuteLot;
using InvestmentApp.Application.Trades.Commands.LinkTradeToPlan;
using InvestmentApp.Domain.Entities;

namespace InvestmentApp.Application.Tests.TradePlans.Commands;

/// <summary>E1: LinkTradeToPlan và ExecuteLot dùng cùng chuỗi + cùng kiểm tra với CreateTrade(PlanId); không còn trạng thái dở.</summary>
public class SharedFillChainPathsTests
{
    private readonly Mock<ITradeRepository> _tradeRepo = new();
    private readonly Mock<IPortfolioRepository> _portfolioRepo = new();
    private readonly Mock<ITradePlanRepository> _planRepo = new();
    private readonly Portfolio _portfolio = new("user1", "P", 1_000_000_000m);

    public SharedFillChainPathsTests()
        => _portfolioRepo.Setup(r => r.GetByIdAsync(_portfolio.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_portfolio);

    private TradePlan Plan(string direction = "Buy", string? thesis = "Luận điểm đủ dài để qua cổng kỷ luật", string symbol = "VNM")
    {
        var plan = new TradePlan("user1", symbol, direction, 80_000m, 75_000m, 90_000m, 100, _portfolio.Id, thesis: thesis);
        _planRepo.Setup(r => r.GetByIdAsync(plan.Id, It.IsAny<CancellationToken>())).ReturnsAsync(plan);
        return plan;
    }

    private Trade Trade(TradeType type = TradeType.BUY, string symbol = "VNM")
    {
        var t = new Trade(_portfolio.Id, symbol, type, 100, 80_000m);
        _tradeRepo.Setup(r => r.GetByIdAsync(t.Id, It.IsAny<CancellationToken>())).ReturnsAsync(t);
        return t;
    }

    private LinkTradeToPlanCommandHandler Link() => new(_tradeRepo.Object, _planRepo.Object, _portfolioRepo.Object);
    private ExecuteLotCommandHandler Lot() => new(_planRepo.Object, _tradeRepo.Object, _portfolioRepo.Object);

    [Fact]
    public async Task Link_draft_plan_runs_the_full_chain_and_links_both_ways()
    {
        var plan = Plan(); var trade = Trade();
        var ok = await Link().Handle(new LinkTradeToPlanCommand { TradeId = trade.Id, PlanId = plan.Id, UserId = "user1" }, CancellationToken.None);
        ok.Should().BeTrue();
        plan.Status.Should().Be(TradePlanStatus.Executed);
        trade.TradePlanId.Should().Be(plan.Id);
    }

    [Fact]
    public async Task Link_rejected_by_plan_gate_leaves_the_trade_unlinked_and_writes_nothing()
    {
        var plan = Plan(thesis: null); var trade = Trade();
        var act = async () => await Link().Handle(new LinkTradeToPlanCommand { TradeId = trade.Id, PlanId = plan.Id, UserId = "user1" }, CancellationToken.None);
        await act.Should().ThrowAsync<InvalidOperationException>();
        trade.TradePlanId.Should().BeNull();
        _tradeRepo.Verify(r => r.UpdateAsync(It.IsAny<Trade>(), It.IsAny<CancellationToken>()), Times.Never);
        _planRepo.Verify(r => r.UpdateAsync(It.IsAny<TradePlan>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ─── Bù trừ khi lưu kế hoạch lỗi: lệnh không được nằm lại ở trạng thái "đã gắn kế hoạch chưa ghi nhận lệnh này" ───

    private List<string?> TradeWrites()
    {
        var seen = new List<string?>();
        _tradeRepo.Setup(r => r.UpdateAsync(It.IsAny<Trade>(), It.IsAny<CancellationToken>()))
            .Callback<Trade, CancellationToken>((t, _) => seen.Add(t.TradePlanId))
            .Returns(Task.CompletedTask);
        return seen;
    }

    [Fact]
    public async Task Link_plan_update_throws_restores_the_trade_to_unlinked_and_rethrows_the_original()
    {
        var plan = Plan(); var trade = Trade();
        var writes = TradeWrites();
        var boom = new InvalidOperationException("mongo down");
        _planRepo.Setup(r => r.UpdateAsync(plan, It.IsAny<CancellationToken>())).ThrowsAsync(boom);

        var act = async () => await Link().Handle(new LinkTradeToPlanCommand { TradeId = trade.Id, PlanId = plan.Id, UserId = "user1" }, CancellationToken.None);

        (await act.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(boom);
        trade.TradePlanId.Should().BeNull();
        writes.Should().Equal(plan.Id, null);   // ghi gắn, rồi ghi lại giá trị cũ (null)
    }

    [Fact]
    public async Task Link_plan_update_throws_restores_the_previous_plan_id_when_there_was_one()
    {
        var plan = Plan(); var trade = Trade();
        trade.LinkTradePlan("old-plan");
        var writes = TradeWrites();
        _planRepo.Setup(r => r.UpdateAsync(plan, It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("mongo down"));

        var act = async () => await Link().Handle(new LinkTradeToPlanCommand { TradeId = trade.Id, PlanId = plan.Id, UserId = "user1" }, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        trade.TradePlanId.Should().Be("old-plan");
        writes.Should().Equal(plan.Id, "old-plan");
    }

    [Fact]
    public async Task Link_restore_failure_does_not_mask_the_original_exception()
    {
        var plan = Plan(); var trade = Trade();
        var calls = 0;
        _tradeRepo.Setup(r => r.UpdateAsync(It.IsAny<Trade>(), It.IsAny<CancellationToken>()))
            .Returns(() => ++calls == 1 ? Task.CompletedTask : throw new TimeoutException("restore failed"));
        var boom = new InvalidOperationException("plan write failed");
        _planRepo.Setup(r => r.UpdateAsync(plan, It.IsAny<CancellationToken>())).ThrowsAsync(boom);

        var act = async () => await Link().Handle(new LinkTradeToPlanCommand { TradeId = trade.Id, PlanId = plan.Id, UserId = "user1" }, CancellationToken.None);

        (await act.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(boom);
        calls.Should().Be(2);
    }

    [Fact]
    public async Task Link_happy_path_writes_trade_once_then_plan_once_and_never_compensates()
    {
        var plan = Plan(); var trade = Trade();
        var writes = TradeWrites();

        var ok = await Link().Handle(new LinkTradeToPlanCommand { TradeId = trade.Id, PlanId = plan.Id, UserId = "user1" }, CancellationToken.None);

        ok.Should().BeTrue();
        writes.Should().Equal(plan.Id);
        trade.TradePlanId.Should().Be(plan.Id);
        _planRepo.Verify(r => r.UpdateAsync(plan, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Link_plan_already_holding_the_trade_writes_no_plan_and_does_no_compensation()
    {
        var plan = Plan(); var trade = Trade();
        var cmd = new LinkTradeToPlanCommand { TradeId = trade.Id, PlanId = plan.Id, UserId = "user1" };
        await Link().Handle(cmd, CancellationToken.None);   // lần đầu: kế hoạch ghi nhận lệnh
        var writes = TradeWrites();
        _planRepo.Invocations.Clear();

        var ok = await Link().Handle(cmd, CancellationToken.None);

        ok.Should().BeTrue();
        _planRepo.Verify(r => r.UpdateAsync(It.IsAny<TradePlan>(), It.IsAny<CancellationToken>()), Times.Never);
        writes.Should().Equal(plan.Id);   // đúng một lần ghi lệnh, không có lần ghi bù
    }

    [Fact]
    public async Task Link_sell_trade_to_buy_plan_is_rejected_with_the_clear_message()
    {
        var plan = Plan("Buy"); var trade = Trade(TradeType.SELL);
        var act = async () => await Link().Handle(new LinkTradeToPlanCommand { TradeId = trade.Id, PlanId = plan.Id, UserId = "user1" }, CancellationToken.None);
        (await act.Should().ThrowAsync<ArgumentException>()).Which.Message.Should().Contain("là lần thoát của kế hoạch");
        _tradeRepo.Verify(r => r.UpdateAsync(It.IsAny<Trade>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Link_symbol_mismatch_is_rejected()
    {
        var plan = Plan(symbol: "VNM"); var trade = Trade(symbol: "FPT");
        var act = async () => await Link().Handle(new LinkTradeToPlanCommand { TradeId = trade.Id, PlanId = plan.Id, UserId = "user1" }, CancellationToken.None);
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task ExecuteLot_symbol_or_direction_mismatch_is_rejected_before_the_plan_changes()
    {
        var plan = Plan();
        plan.SetLots(EntryMode.ScalingIn, new List<PlanLot> { new() { LotNumber = 1, PlannedPrice = 80_000m, PlannedQuantity = 100 } });
        var wrongSymbol = Trade(symbol: "FPT");
        var sell = Trade(TradeType.SELL);

        var a = async () => await Lot().Handle(new ExecuteLotCommand { PlanId = plan.Id, UserId = "user1", LotNumber = 1, TradeId = wrongSymbol.Id, ActualPrice = 80_000m }, CancellationToken.None);
        var b = async () => await Lot().Handle(new ExecuteLotCommand { PlanId = plan.Id, UserId = "user1", LotNumber = 1, TradeId = sell.Id, ActualPrice = 80_000m }, CancellationToken.None);

        await a.Should().ThrowAsync<ArgumentException>();
        await b.Should().ThrowAsync<ArgumentException>();
        plan.Lots!.Single().Status.Should().Be(PlanLotStatus.Pending);
        plan.Status.Should().Be(TradePlanStatus.Draft);
    }
}
