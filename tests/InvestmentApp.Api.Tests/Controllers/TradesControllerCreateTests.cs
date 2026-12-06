using System.Security.Claims;
using FluentAssertions;
using InvestmentApp.Api.Controllers;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.Trades.Commands.CreateTrade;
using InvestmentApp.Domain.Entities;
using InvestmentApp.Domain.ValueObjects;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace InvestmentApp.Api.Tests.Controllers;

/// <summary>E1: REST create-trade tự tính phí/thuế khi bỏ trống (cùng cách với MCP/agent); giá trị gửi lên (kể cả 0) giữ nguyên.</summary>
public class TradesControllerCreateTests
{
    private readonly Mock<IMediator> _mediator = new();
    private readonly Mock<IFeeCalculationService> _fees = new();
    private CreateTradeCommand? _sent;

    private TradesController Sut()
    {
        _mediator.Setup(m => m.Send(It.IsAny<CreateTradeCommand>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<string>, CancellationToken>((c, _) => _sent = (CreateTradeCommand)c).ReturnsAsync("t-1");
        var controller = new TradesController(_mediator.Object, _fees.Object);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("sub", "user-1") }, "Jwt")) }
        };
        return controller;
    }

    private void SetupFees()
    {
        _fees.Setup(f => f.GetFeesSummary(It.IsAny<Money>(), It.IsAny<SecurityType>(), It.IsAny<bool>(), It.IsAny<bool>()))
            .Returns(new TradingFeesSummary { TransactionFee = new Money(150000, "VND") });
        _fees.Setup(f => f.CalculateVAT(It.IsAny<Money>(), It.IsAny<string>())).Returns(new Money(15000, "VND"));
        _fees.Setup(f => f.CalculateSecuritiesTax(It.IsAny<Money>(), It.IsAny<SecurityType>(), It.IsAny<bool>()))
            .Returns((Money amt, SecurityType _, bool isBuy) => new Money(isBuy ? 0m : amt.Amount * 0.001m, "VND"));
    }

    [Fact]
    public async Task Null_fee_and_tax_are_auto_computed_broker_cost_only_tax_separate()
    {
        SetupFees();
        await Sut().CreateTrade(new CreateTradeCommand { PortfolioId = "p", Symbol = "HHV", TradeType = "SELL", Quantity = 100, Price = 1_000_000m });
        _sent!.Fee.Should().Be(165000m);
        _sent.Tax.Should().Be(100000m);
        _sent.UserId.Should().Be("user-1");
    }

    [Fact]
    public async Task Explicit_fee_and_tax_including_zero_are_kept_and_the_calculator_is_not_called()
    {
        await Sut().CreateTrade(new CreateTradeCommand { PortfolioId = "p", Symbol = "VNM", TradeType = "BUY", Quantity = 100, Price = 50_000m, Fee = 0m, Tax = 0m });
        _sent!.Fee.Should().Be(0m);
        _sent.Tax.Should().Be(0m);
        _fees.Verify(f => f.GetFeesSummary(It.IsAny<Money>(), It.IsAny<SecurityType>(), It.IsAny<bool>(), It.IsAny<bool>()), Times.Never);
    }

    [Fact]
    public async Task Plan_id_and_lot_number_pass_through_to_the_command()
    {
        SetupFees();
        await Sut().CreateTrade(new CreateTradeCommand { PortfolioId = "p", Symbol = "VNM", TradeType = "BUY", Quantity = 100, Price = 50_000m, PlanId = "plan-1", LotNumber = 2 });
        _sent!.PlanId.Should().Be("plan-1");
        _sent.LotNumber.Should().Be(2);
    }
}
