using FluentAssertions;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.Analytics.Queries.GetBankRates;
using InvestmentApp.Application.Analytics.Queries.GetHouseholdPerformance;
using InvestmentApp.Application.Common.Interfaces;
using InvestmentApp.Application.Fees.Queries.CalculateCustodyFees;
using InvestmentApp.Application.Fees.Queries.CalculateTransferFees;
using InvestmentApp.Domain.Entities;
using InvestmentApp.Domain.ValueObjects;
using Moq;

namespace InvestmentApp.Application.Tests.Fees;

/// <summary>FIFO #27 R3b: mỗi query chỉ chuyển 1:1 sang đúng lời gọi dịch vụ mà controller REST đang gọi (controller không đổi).</summary>
public class FeeQueryHandlerTests
{
    [Fact]
    public async Task CustodyFees_ComposesBaseVatAndTotalLikeTheController()
    {
        var svc = new Mock<IFeeCalculationService>();
        var custody = new Money(5000, "VND"); var vat = new Money(500, "VND");
        svc.Setup(s => s.CalculateCustodyFee(100, 20, 3)).Returns(custody);
        svc.Setup(s => s.CalculateVAT(custody, "CustodyFee")).Returns(vat);

        var r = await new CalculateCustodyFeesQueryHandler(svc.Object)
            .Handle(new CalculateCustodyFeesQuery { StockCount = 100, BondCount = 20, Months = 3 }, default);

        r.StockCount.Should().Be(100); r.BondCount.Should().Be(20); r.Months.Should().Be(3);
        r.BaseCustodyFee.Should().Be(custody); r.VAT.Should().Be(vat);
        r.TotalFee.Should().Be(new Money(5500, "VND"));
    }

    [Fact]
    public async Task TransferFees_ComposesBaseVatAndTotalInTheTransferCurrency()
    {
        var svc = new Mock<IFeeCalculationService>();
        var amount = new Money(1_000_000, "VND");
        var fee = new Money(1500, "VND"); var vat = new Money(150, "VND");
        svc.Setup(s => s.CalculateTransferFee(amount, SecurityType.Bond)).Returns(fee);
        svc.Setup(s => s.CalculateVAT(fee, "TransferFee")).Returns(vat);

        var r = await new CalculateTransferFeesQueryHandler(svc.Object)
            .Handle(new CalculateTransferFeesQuery { TransferAmount = 1_000_000, Currency = null, SecurityType = SecurityType.Bond }, default);

        r.TransferAmount.Should().Be(amount); r.SecurityType.Should().Be(SecurityType.Bond);
        r.BaseTransferFee.Should().Be(fee); r.VAT.Should().Be(vat);
        r.TotalFee.Should().Be(new Money(1650, "VND"));
    }

    [Fact]
    public async Task TransferFees_TotalKeepsTheTransferCurrencyWhenNotVnd()
    {
        var svc = new Mock<IFeeCalculationService>();
        var amount = new Money(1000, "USD");
        var fee = new Money(2, "USD"); var vat = new Money(0.2m, "USD");
        svc.Setup(s => s.CalculateTransferFee(amount, SecurityType.Stock)).Returns(fee);
        svc.Setup(s => s.CalculateVAT(fee, "TransferFee")).Returns(vat);

        var r = await new CalculateTransferFeesQueryHandler(svc.Object)
            .Handle(new CalculateTransferFeesQuery { TransferAmount = 1000, Currency = "USD" }, default);

        r.TransferAmount.Should().Be(amount);
        r.TotalFee.Should().Be(new Money(2.2m, "USD"));
    }

    [Fact]
    public async Task HouseholdPerformance_DelegatesWithTheCallersUserId()
    {
        var svc = new Mock<ICashFlowAdjustedReturnService>();
        var expected = new HouseholdReturnSummary();
        svc.Setup(s => s.GetHouseholdReturnSummaryAsync("u-1", It.IsAny<CancellationToken>())).ReturnsAsync(expected);

        var r = await new GetHouseholdPerformanceQueryHandler(svc.Object)
            .Handle(new GetHouseholdPerformanceQuery { UserId = "u-1" }, default);

        r.Should().BeSameAs(expected);
    }

    [Fact]
    public async Task BankRates_DelegatesToTheProvider()
    {
        var provider = new Mock<IBankRateProvider>();
        var expected = new BankRateSnapshot(new Dictionary<int, BankRateEntry>(), null, DateTime.UtcNow);
        provider.Setup(p => p.GetTopRatesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(expected);

        var r = await new GetBankRatesQueryHandler(provider.Object).Handle(new GetBankRatesQuery(), default);

        r.Should().BeSameAs(expected);
    }
}
