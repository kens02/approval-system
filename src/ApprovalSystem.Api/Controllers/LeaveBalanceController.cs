using ApprovalSystem.Application.Applications.Errors;
using ApprovalSystem.Application.LeaveBalances.Dtos;
using ApprovalSystem.Application.LeaveBalances.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApprovalSystem.Api.Controllers;

[ApiController]
[Route("api/leave-balance")]
[Authorize]
public class LeaveBalanceController : ControllerBase
{
    private readonly ILeaveBalanceService _service;

    public LeaveBalanceController(ILeaveBalanceService service)
    {
        _service = service;
    }

    [HttpGet("{userId:guid}")]
    public async Task<IActionResult> Get(Guid userId, [FromQuery] DateOnly? asOf, CancellationToken ct)
    {
        try
        {
            var date = asOf ?? DateOnly.FromDateTime(DateTime.UtcNow);
            var summary = await _service.GetAsync(userId, date, ct);
            return Ok(new { data = summary });
        }
        catch (ApplicationServiceException ex)
        {
            return ToErrorResult(ex);
        }
    }

    [HttpPut("{userId:guid}")]
    public async Task<IActionResult> Update(Guid userId, [FromBody] UpdateLeaveBalanceRequest request, CancellationToken ct)
    {
        try
        {
            await _service.UpdateAsync(userId, request, ct);
            return NoContent();
        }
        catch (ApplicationServiceException ex)
        {
            return ToErrorResult(ex);
        }
    }

    private IActionResult ToErrorResult(ApplicationServiceException ex)
    {
        var payload = new { error = new { code = ex.Code, message = ex.Message } };
        return ex.Kind switch
        {
            ApplicationErrorKind.NotFound => NotFound(payload),
            ApplicationErrorKind.Forbidden => StatusCode(StatusCodes.Status403Forbidden, payload),
            ApplicationErrorKind.Conflict => Conflict(payload),
            ApplicationErrorKind.Validation => BadRequest(payload),
            _ => BadRequest(payload),
        };
    }
}
