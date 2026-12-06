using FluentAssertions;
using Moq;
using InvestmentApp.Application.Common.Interfaces;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.TradePlans.Queries.GetOpenExitPlans;
using InvestmentApp.Domain.Entities;

namespace InvestmentApp.Application.Tests.TradePlans.Queries;

/// <summary>E1b: danh sách kế hoạch Mua còn vị thế (số đang giữ &gt; 0) của một danh mục + mã, để chọn khi ghi lệnh BÁN.</summary>
public class GetOpenExitPlansQueryHandlerTests
{
    private readonly Mock<IPortfolioRepository> _portfolioRepo = new();
    private readonly Mock<ITradePlanRepository> _planRepo = new();
    private readonly Mock<ITradeRepository> _tradeRepo = new();
    private readonly Mock<ICorporateActionRepository> _corp = new();
    private readonly Mock<ICampaignReviewService> _review = new();
    private readonly Portfolio _portfolio = new("user1", "P", 1_000_000_000m);
    private readonly List<TradePlan> _plans = new();
    private readonly GetOpenExitPlansQueryHandler _handler;

    public GetOpenExitPlansQueryHandlerTests()
    {
        _portfolioRepo.Setup(r => r.GetByIdAsync(_portfolio.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_portfolio);
        _portfolioRepo.Setup(r => r.GetByUserIdAsync("user1", It.IsAny<CancellationToken>())).ReturnsAsync(new[] { _portfolio });
        _planRepo.Setup(r => r.GetOpenByPortfolioIdAsync(_portfolio.Id, It.IsAny<CancellationToken>())).ReturnsAsync(() => _plans);
        _tradeRepo.Setup(r => r.GetByTradePlanIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<Trade>());
        _tradeRepo.Setup(r => r.GetByPortfolioIdAndSymbolAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<Trade>());
        _corp.Setup(r => r.GetByPortfolioIdAndSymbolAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<CorporateAction>());
        Open(100);
        _handler = new GetOpenExitPlansQueryHandler(_portfolioRepo.Object, _planRepo.Object, _tradeRepo.Object, _corp.Object, _review.Object);
    }

    private void Open(decimal? qty) =>
        _review.Setup(r => r.CalculateMetrics(It.IsAny<TradePlan>(), It.IsAny<IEnumerable<Trade>>(), It.IsAny<IEnumerable<CorporateAction>>()))
            .Returns(new CampaignReviewData { OpenQuantity = qty });

    private TradePlan Add(string direction = "Buy", string symbol = "VNM", string status = "inprogress", string userId = "user1")
    {
        var plan = new TradePlan(userId, symbol, direction, 80_000m, 75_000m, 90_000m, 100, _portfolio.Id, thesis: "Luận điểm đủ dài để qua cổng kỷ luật");
        if (status != "draft") plan.MarkReady();
        if (status is "inprogress" or "executed") plan.MarkInProgress();
        if (status == "executed") plan.Execute("buy-1");
        _plans.Add(plan);
        return plan;
    }

    private Task<List<OpenExitPlanDto>> Run(string symbol = "vnm", string userId = "user1") =>
        _handler.Handle(new GetOpenExitPlansQuery { UserId = userId, PortfolioId = _portfolio.Id, Symbol = symbol }, CancellationToken.None);

    [Fact]
    public async Task Returns_in_progress_and_executed_buy_plans_with_open_quantity_for_the_symbol()
    {
        var a = Add(status: "inprogress"); var b = Add(status: "executed");
        var r = await Run();
        r.Select(x => x.PlanId).Should().BeEquivalentTo(new[] { a.Id, b.Id });
        r.Should().OnlyContain(x => x.OpenQuantity == 100m);
    }

    [Fact]
    public async Task Skips_other_symbols_sell_plans_and_plans_without_a_position()
    {
        Add(symbol: "FPT"); Add(direction: "Sell"); Add(status: "ready");
        var keep = Add();
        (await Run()).Select(x => x.PlanId).Should().Equal(keep.Id);
    }

    [Fact]
    public async Task Skips_plans_whose_open_quantity_is_zero()
    {
        Add(); Open(0m);
        (await Run()).Should().BeEmpty();
    }

    [Fact]
    public async Task Exposes_exit_targets_with_triggered_flag()
    {
        var plan = Add();
        plan.SetExitTargets(new List<ExitTarget>
        {
            new() { Level = 1, ActionType = ExitActionType.TakeProfit, Price = 90_000m, Label = "TP1" },
            new() { Level = 2, ActionType = ExitActionType.TakeProfit, Price = 95_000m, IsTriggered = true }
        });
        var dto = (await Run()).Single();
        dto.ExitTargets.Select(t => (t.Level, t.Price, t.IsTriggered)).Should().Equal((1, 90_000m, false), (2, 95_000m, true));
        dto.ExitTargets[0].Label.Should().Be("TP1");
    }

    [Fact]
    public async Task Foreign_portfolio_is_refused()
    {
        var act = async () => await Run(userId: "user2");
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("buy")]
    public async Task Legacy_plan_without_a_direction_counts_as_buy_and_is_listed(string? direction)
    {
        var plan = Add(status: "inprogress");
        typeof(TradePlan).GetProperty(nameof(TradePlan.Direction))!.SetValue(plan, direction);

        (await Run()).Select(x => x.PlanId).Should().Equal(plan.Id);
    }

    [Theory]
    [InlineData("Sell")]
    [InlineData("sell")]
    [InlineData("SELL")]
    public async Task Sell_plan_is_never_listed_whatever_the_casing(string direction)
    {
        var plan = Add(status: "inprogress");
        typeof(TradePlan).GetProperty(nameof(TradePlan.Direction))!.SetValue(plan, direction);

        (await Run()).Should().BeEmpty();
    }

    [Fact]
    public async Task Missing_portfolio_is_refused_with_ArgumentException()
    {
        _portfolioRepo.Setup(r => r.GetByIdAsync("ghost", It.IsAny<CancellationToken>())).ReturnsAsync((Portfolio?)null);

        var act = async () => await _handler.Handle(
            new GetOpenExitPlansQuery { UserId = "user1", PortfolioId = "ghost", Symbol = "VNM" }, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task Result_is_ordered_by_CreatedAt_ascending_whatever_the_repository_order()
    {
        var first = Add(); var second = Add(); var third = Add();
        typeof(TradePlan).GetProperty(nameof(TradePlan.CreatedAt))!.SetValue(first, new DateTime(2026, 1, 1));
        typeof(TradePlan).GetProperty(nameof(TradePlan.CreatedAt))!.SetValue(second, new DateTime(2026, 6, 1));
        typeof(TradePlan).GetProperty(nameof(TradePlan.CreatedAt))!.SetValue(third, new DateTime(2026, 11, 1));
        _plans.Clear(); _plans.AddRange(new[] { third, first, second });   // kho trả lộn xộn

        (await Run()).Select(x => x.PlanId).Should().Equal(first.Id, second.Id, third.Id);
    }

    [Theory]
    [InlineData(" vnm ")]
    [InlineData("VNM")]
    [InlineData("vNm")]
    public async Task Symbol_is_trimmed_and_upper_cased_before_matching(string typed)
    {
        var plan = Add(symbol: "VNM");

        (await Run(symbol: typed)).Select(x => x.PlanId).Should().Equal(plan.Id);
    }

    [Fact]
    public async Task Foreign_users_plan_in_the_list_is_not_returned()
    {
        Add(userId: "user2");
        (await Run()).Should().BeEmpty();
    }
}
