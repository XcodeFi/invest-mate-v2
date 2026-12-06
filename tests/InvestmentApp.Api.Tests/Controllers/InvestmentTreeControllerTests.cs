using System.Security.Claims;
using FluentAssertions;
using InvestmentApp.Api.Controllers;
using InvestmentApp.Application.InvestmentTree;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace InvestmentApp.Api.Tests.Controllers;

public class InvestmentTreeControllerTests
{
    [Fact]
    public async Task Get_SendsQueryWithUserFromSubClaim_AndReturnsOk()
    {
        var mediator = new Mock<IMediator>();
        GetInvestmentTreeQuery? sent = null;
        var dto = new InvestmentTreeDto { GrowthState = TreeGrowthState.Young };
        mediator.Setup(m => m.Send(It.IsAny<GetInvestmentTreeQuery>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<InvestmentTreeDto>, CancellationToken>((q, _) => sent = (GetInvestmentTreeQuery)q)
            .ReturnsAsync(dto);
        var controller = new InvestmentTreeController(mediator.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("sub", "u-7") }, "test")) }
            }
        };

        var result = await controller.Get();

        sent!.UserId.Should().Be("u-7");
        result.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeSameAs(dto);
    }
}
