using ApprovalSystem.Application.Applications.Errors;
using ApprovalSystem.Application.Statistics.Dtos;
using ApprovalSystem.Application.Statistics.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApprovalSystem.Api.Controllers;

[ApiController]
[Route("api/statistics")]
[Authorize]
public class StatisticsController : ControllerBase
{
    private readonly IStatisticsService _service;

    public StatisticsController(IStatisticsService service)
    {
        _service = service;
    }

    [HttpGet("leave")]
    public async Task<IActionResult> GetLeaveStatistics(
        [FromQuery] string period = "fiscal",
        [FromQuery] int? year = null,
        [FromQuery] Guid? userId = null,
        [FromQuery] string? department = null,
        CancellationToken ct = default)
    {
        try
        {
            var kind = period.Equals("calendar", StringComparison.OrdinalIgnoreCase)
                ? StatisticsPeriodKind.Calendar
                : StatisticsPeriodKind.Fiscal;
            var result = await _service.GetLeaveStatisticsAsync(
                new LeaveStatisticsQuery(kind, year, userId, department), ct);
            return Ok(new { data = result });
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
