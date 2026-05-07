using ApprovalSystem.Application.Applications.Errors;
using ApprovalSystem.Application.Masters.Dtos;
using ApprovalSystem.Application.Masters.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApprovalSystem.Api.Controllers;

[ApiController]
[Route("api/system-settings")]
[Authorize]
public class SystemSettingsController : ControllerBase
{
    private readonly ISystemSettingsService _service;

    public SystemSettingsController(ISystemSettingsService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        try
        {
            var settings = await _service.GetAsync(ct);
            return Ok(new { data = settings });
        }
        catch (ApplicationServiceException ex)
        {
            return ToErrorResult(ex);
        }
    }

    [HttpPut]
    public async Task<IActionResult> Update([FromBody] SystemSettingsDto request, CancellationToken ct)
    {
        try
        {
            await _service.UpdateAsync(request, ct);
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
