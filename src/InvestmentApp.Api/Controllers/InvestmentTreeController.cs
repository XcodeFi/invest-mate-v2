using InvestmentApp.Application.InvestmentTree;
using MediatR;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace InvestmentApp.Api.Controllers;

[ApiController]
[Route("api/v1/me")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public class InvestmentTreeController : ControllerBase
{
    private readonly IMediator _mediator;

    public InvestmentTreeController(IMediator mediator)
    {
        _mediator = mediator;
    }

    private string GetUserId() =>
        User.FindFirst("sub")?.Value ?? throw new UnauthorizedAccessException();

    /// <summary>
    /// Cây đầu tư của người dùng (mọi danh mục gộp lại): kích thước theo TWR 12 tháng đã loại nạp/rút, cành, rễ, lá, trái,
    /// thời tiết và một gợi ý. Chỉ đọc; cache 5 phút theo người dùng.
    /// </summary>
    [HttpGet("investment-tree")]
    [ProducesResponseType(typeof(InvestmentTreeDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get()
    {
        var result = await _mediator.Send(new GetInvestmentTreeQuery { UserId = GetUserId() });
        return Ok(result);
    }
}
