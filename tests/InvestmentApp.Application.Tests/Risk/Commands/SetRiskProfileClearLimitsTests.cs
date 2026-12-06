using FluentAssertions;
using FluentValidation.TestHelper;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.Risk.Commands.SetRiskProfile;
using InvestmentApp.Domain.Entities;
using Moq;

namespace InvestmentApp.Application.Tests.Risk.Commands;

public class SetRiskProfileClearLimitsTests
{
    private readonly Mock<IRiskProfileRepository> _profiles = new();
    private readonly Mock<IPortfolioRepository> _portfolios = new();
    private readonly SetRiskProfileCommandValidator _validator = new();

    private SetRiskProfileCommandHandler Handler() => new(_profiles.Object, _portfolios.Object);

    private RiskProfile Existing()
    {
        var p = new RiskProfile("port-1", "user-1", maxDailyTrades: 5, dailyLossLimitPercent: 3m);
        _portfolios.Setup(r => r.GetByIdAsync("port-1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Portfolio("user-1", "P", 1000m));
        _profiles.Setup(r => r.GetByPortfolioIdAsync("port-1", It.IsAny<CancellationToken>())).ReturnsAsync(p);
        return p;
    }

    [Fact]
    public async Task Handle_ClearFlags_NullTheLimits()
    {
        var p = Existing();
        await Handler().Handle(new SetRiskProfileCommand
        {
            UserId = "user-1", PortfolioId = "port-1", ClearMaxDailyTrades = true, ClearDailyLossLimit = true
        }, default);

        p.MaxDailyTrades.Should().BeNull();
        p.DailyLossLimitPercent.Should().BeNull();
    }

    [Fact]
    public async Task Handle_ClearOne_KeepsTheOther()
    {
        var p = Existing();
        await Handler().Handle(new SetRiskProfileCommand
        {
            UserId = "user-1", PortfolioId = "port-1", ClearMaxDailyTrades = true
        }, default);

        p.MaxDailyTrades.Should().BeNull();
        p.DailyLossLimitPercent.Should().Be(3m);
    }

    [Fact]
    public void Validator_ValueWithItsClearFlag_IsRejected()
    {
        _validator.TestValidate(new SetRiskProfileCommand { MaxDailyTrades = 4, ClearMaxDailyTrades = true })
            .ShouldHaveValidationErrorFor(x => x.ClearMaxDailyTrades);
        _validator.TestValidate(new SetRiskProfileCommand { DailyLossLimitPercent = 2m, ClearDailyLossLimit = true })
            .ShouldHaveValidationErrorFor(x => x.ClearDailyLossLimit);
    }

    [Fact]
    public void Validator_ValueWithOtherFlag_Passes()
    {
        var r = _validator.TestValidate(new SetRiskProfileCommand
            { MaxDailyTrades = 4, ClearDailyLossLimit = true });
        r.ShouldNotHaveAnyValidationErrors();
    }
}
