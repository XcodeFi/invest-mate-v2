using FluentAssertions;
using InvestmentApp.Api.Mcp;
using InvestmentApp.Application.Analytics.Queries.GetBankRates;
using InvestmentApp.Application.Analytics.Queries.GetHouseholdPerformance;
using InvestmentApp.Application.Common.Interfaces;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.Fees.Queries.CalculateCustodyFees;
using InvestmentApp.Application.Fees.Queries.CalculateTransferFees;
using InvestmentApp.Domain.Entities;
using MediatR;
using Moq;

namespace InvestmentApp.Api.Tests.Mcp;

/// <summary>FIFO #27 R3b: phí lưu ký, phí chuyển nhượng, hiệu suất hộ gia đình, lãi suất ngân hàng.</summary>
public class FeesAnalyticsReadToolsTests
{
    private readonly Mock<IMediator> _mediator = new();
    private static readonly CancellationToken Ct = CancellationToken.None;

    [Theory]
    [InlineData(null, 1)]
    [InlineData(6, 6)]
    public async Task CalculateCustodyFees_DefaultsToOneMonthLikeRest(int? months, int expected)
    {
        McpTestContext.Capture<CustodyFeesResult, CalculateCustodyFeesQuery>(_mediator, out var sent, null!);
        await FeeTools.CalculateCustodyFees(100, 20, _mediator.Object, Ct, months);
        sent()!.StockCount.Should().Be(100);
        sent()!.BondCount.Should().Be(20);
        sent()!.Months.Should().Be(expected);
    }

    [Theory]
    [InlineData(null, SecurityType.Stock, "VND")]
    [InlineData("bond", SecurityType.Bond, "VND")]
    [InlineData(" bond ", SecurityType.Bond, "VND")]
    [InlineData("", SecurityType.Stock, "VND")]
    [InlineData("  ", SecurityType.Stock, "VND")]
    public async Task CalculateTransferFees_ParsesSecurityAndDefaultsCurrency(string? security, SecurityType expected, string currency)
    {
        McpTestContext.Capture<TransferFeesResult, CalculateTransferFeesQuery>(_mediator, out var sent, null!);
        await FeeTools.CalculateTransferFees(2_000_000m, _mediator.Object, Ct, security);
        sent()!.TransferAmount.Should().Be(2_000_000m);
        sent()!.SecurityType.Should().Be(expected);
        sent()!.Currency.Should().BeNull("để handler mặc định VND như controller");
        _ = currency;
    }

    [Fact]
    public async Task CalculateTransferFees_RejectsNonPositiveAmountAndUnknownSecurity()
    {
        var a = () => FeeTools.CalculateTransferFees(0m, _mediator.Object, Ct);
        await a.Should().ThrowAsync<ArgumentException>();
        var b = () => FeeTools.CalculateTransferFees(1m, _mediator.Object, Ct, "gold");
        (await b.Should().ThrowAsync<ArgumentException>()).WithMessage("*Stock*");
        var c = () => FeeTools.CalculateTransferFees(1m, _mediator.Object, Ct, "99");
        await c.Should().ThrowAsync<ArgumentException>("số nguyên không phải tên loại chứng khoán hợp lệ");
    }

    [Fact]
    public async Task GetHouseholdPerformance_UsesCallerUserId()
    {
        McpTestContext.Capture<HouseholdReturnSummary, GetHouseholdPerformanceQuery>(_mediator, out var sent, null!);
        await AnalyticsTools.GetHouseholdPerformance(_mediator.Object, McpTestContext.WithUser("u-9"), Ct);
        sent()!.UserId.Should().Be("u-9");
    }

    [Fact]
    public async Task GetBankRates_SendsQuery()
    {
        McpTestContext.Capture<BankRateSnapshot, GetBankRatesQuery>(_mediator, out var sent, null!);
        await AnalyticsTools.GetBankRates(_mediator.Object, Ct);
        sent().Should().NotBeNull();
    }
}
