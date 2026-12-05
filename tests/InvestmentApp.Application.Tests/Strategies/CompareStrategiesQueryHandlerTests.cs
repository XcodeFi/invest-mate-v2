using FluentAssertions;
using InvestmentApp.Application.Common.Interfaces;
using InvestmentApp.Application.Strategies.Queries.CompareStrategies;
using Moq;

namespace InvestmentApp.Application.Tests.Strategies;

public class CompareStrategiesQueryHandlerTests
{
    [Fact]
    public async Task Handle_DelegatesToServiceWithCallerUserId_SoOwnershipIsCheckedPerStrategy()
    {
        var service = new Mock<IStrategyPerformanceService>();
        var expected = new List<StrategyComparisonItem> { new() { StrategyId = "s1", StrategyName = "A" } };
        service.Setup(s => s.CompareStrategiesAsync(It.IsAny<IEnumerable<string>>(), "u-1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);
        var handler = new CompareStrategiesQueryHandler(service.Object);

        using var cts = new CancellationTokenSource();
        var result = await handler.Handle(
            new CompareStrategiesQuery { UserId = "u-1", StrategyIds = new List<string> { "s1", "s2" } },
            cts.Token);

        result.Should().BeSameAs(expected);
        service.Verify(s => s.CompareStrategiesAsync(
            It.Is<IEnumerable<string>>(ids => ids.SequenceEqual(new[] { "s1", "s2" })), "u-1", cts.Token), Times.Once);
    }

    [Fact]
    public async Task Handle_ForeignStrategy_PropagatesTheServiceRefusal()
    {
        var service = new Mock<IStrategyPerformanceService>();
        service.Setup(s => s.CompareStrategiesAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new UnauthorizedAccessException());
        var handler = new CompareStrategiesQueryHandler(service.Object);

        var act = () => handler.Handle(new CompareStrategiesQuery { UserId = "u-2", StrategyIds = new List<string> { "foreign" } }, CancellationToken.None);

        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }
}
