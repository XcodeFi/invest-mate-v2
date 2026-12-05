using System.Reflection;
using System.Security.Claims;
using FluentAssertions;
using InvestmentApp.Api.Controllers;
using InvestmentApp.Application.Lessons;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace InvestmentApp.Api.Tests.Controllers;

public class LessonsControllerTests
{
    private readonly Mock<IMediator> _mediator = new();

    private LessonsController Sut(string userId = "user-1")
    {
        var controller = new LessonsController(_mediator.Object);
        var identity = new ClaimsIdentity(new[] { new Claim("sub", userId) }, "Bearer");
        controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) } };
        return controller;
    }

    [Fact]
    public void The_controller_requires_authorization_and_lives_under_api_v1_lessons()
    {
        typeof(LessonsController).GetCustomAttribute<AuthorizeAttribute>().Should().NotBeNull();
        typeof(LessonsController).GetCustomAttribute<RouteAttribute>()!.Template.Should().Be("api/v1/lessons");
    }

    [Fact]
    public async Task Get_takes_the_user_id_from_the_token_only()
    {
        GetLessonsQuery? sent = null;
        _mediator.Setup(m => m.Send(It.IsAny<GetLessonsQuery>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<LessonsOverviewDto>, CancellationToken>((q, _) => sent = (GetLessonsQuery)q)
            .ReturnsAsync(new LessonsOverviewDto());

        var result = await Sut("token-user").Get(default);

        result.Should().BeOfType<OkObjectResult>();
        sent!.UserId.Should().Be("token-user");
    }

    [Fact]
    public async Task Complete_takes_user_from_the_token_and_lesson_from_the_route_never_from_the_body()
    {
        CompleteLessonCommand? sent = null;
        _mediator.Setup(m => m.Send(It.IsAny<CompleteLessonCommand>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<LessonCompletionDto>, CancellationToken>((c, _) => sent = (CompleteLessonCommand)c)
            .ReturnsAsync(new LessonCompletionDto());

        // Body cố tình mang UserId/LessonId của người khác: bị ghi đè.
        var body = new CompleteLessonCommand { UserId = "attacker", LessonId = "other", FirstTryCorrect = 2 };
        var result = await Sut("token-user").Complete("r-va-1r", body, default);

        result.Should().BeOfType<OkObjectResult>();
        sent!.UserId.Should().Be("token-user");
        sent.LessonId.Should().Be("r-va-1r");
        sent.FirstTryCorrect.Should().Be(2);
    }

    [Fact]
    public void The_command_cannot_be_bound_with_user_or_lesson_id_from_the_request_body()
    {
        typeof(CompleteLessonCommand).GetProperty(nameof(CompleteLessonCommand.UserId))!
            .GetCustomAttribute<System.Text.Json.Serialization.JsonIgnoreAttribute>().Should().NotBeNull();
        typeof(CompleteLessonCommand).GetProperty(nameof(CompleteLessonCommand.LessonId))!
            .GetCustomAttribute<System.Text.Json.Serialization.JsonIgnoreAttribute>().Should().NotBeNull();
        typeof(GetLessonsQuery).GetProperty(nameof(GetLessonsQuery.UserId))!
            .GetCustomAttribute<System.Text.Json.Serialization.JsonIgnoreAttribute>().Should().NotBeNull();
    }

    [Fact]
    public void The_complete_request_body_carries_only_first_try_correct()
    {
        var bodyProps = System.Text.Json.JsonSerializer.Serialize(new CompleteLessonCommand { UserId = "x", LessonId = "y", FirstTryCorrect = 1 });
        bodyProps.Should().Be("{\"FirstTryCorrect\":1}");
    }
}
