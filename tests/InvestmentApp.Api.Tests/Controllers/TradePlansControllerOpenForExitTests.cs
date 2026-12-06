using System.Security.Claims;
using FluentAssertions;
using InvestmentApp.Api.Controllers;
using InvestmentApp.Application.TradePlans.Queries.GetOpenExitPlans;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace InvestmentApp.Api.Tests.Controllers;

public class TradePlansControllerOpenForExitTests
{
    private readonly Mock<IMediator> _mediator = new();

    private TradePlansController CreateController(string userId)
    {
        var controller = new TradePlansController(_mediator.Object);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("sub", userId) }, "test"))
            }
        };
        return controller;
    }

    [Fact]
    public async Task GetOpenForExit_takes_the_user_id_from_the_token_and_passes_portfolio_and_symbol()
    {
        GetOpenExitPlansQuery? sent = null;
        var expected = new List<OpenExitPlanDto>();
        _mediator.Setup(m => m.Send(It.IsAny<GetOpenExitPlansQuery>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<List<OpenExitPlanDto>>, CancellationToken>((q, _) => sent = (GetOpenExitPlansQuery)q)
            .ReturnsAsync(expected);

        var result = await CreateController("user-42").GetOpenForExit("p1", "VNM", CancellationToken.None);

        sent!.UserId.Should().Be("user-42");
        sent.PortfolioId.Should().Be("p1");
        sent.Symbol.Should().Be("VNM");
        result.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeSameAs(expected);
    }

    [Fact]
    public void The_user_id_is_not_a_request_parameter()
    {
        var parameters = typeof(TradePlansController).GetMethod(nameof(TradePlansController.GetOpenForExit))!
            .GetParameters().Select(p => p.Name).ToArray();

        parameters.Should().NotContain(n => n!.Contains("user", StringComparison.OrdinalIgnoreCase));
    }
}
