using InvestmentApp.Application.Lessons;
using MediatR;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace InvestmentApp.Api.Controllers;

/// <summary>
/// Bài học trong ứng dụng (ADR-0030): danh mục nhúng trong bản dựng, tiến độ lưu trên máy chủ theo tài khoản.
/// UserId chỉ lấy từ token; số câu hỏi của bài lấy từ danh mục, không từ client.
/// </summary>
[ApiController]
[Route("api/v1/lessons")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public class LessonsController : ControllerBase
{
    private readonly IMediator _mediator;

    public LessonsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    private string GetUserId() =>
        User.FindFirst("sub")?.Value ?? throw new UnauthorizedAccessException();

    /// <summary>Danh mục bài học kèm tiến độ của người gọi, chuỗi ngày học (giờ VN) và bài tiếp theo.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(LessonsOverviewDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetLessonsQuery { UserId = GetUserId() }, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Đánh dấu bài đã xong. <c>firstTryCorrect</c> phải từ 0 đến số câu hỏi của bài (400); mã bài lạ là 404.
    /// Hoàn thành lại chỉ tăng số lần, giữ kết quả lần đầu.
    /// </summary>
    [HttpPost("{id}/complete")]
    [ProducesResponseType(typeof(LessonCompletionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Complete(string id, [FromBody] CompleteLessonCommand command, CancellationToken cancellationToken)
    {
        command.UserId = GetUserId();
        command.LessonId = id;
        var result = await _mediator.Send(command, cancellationToken);
        return Ok(result);
    }
}
