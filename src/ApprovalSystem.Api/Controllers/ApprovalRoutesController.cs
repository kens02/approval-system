using ApprovalSystem.Application.Applications.Errors;
using ApprovalSystem.Application.Masters.Dtos;
using ApprovalSystem.Application.Masters.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApprovalSystem.Api.Controllers;

[ApiController]
[Route("api/approval-routes")]
[Authorize]
public class ApprovalRoutesController : ControllerBase
{
    private readonly IApprovalRouteAdminService _service;

    public ApprovalRoutesController(IApprovalRouteAdminService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery(Name = "applicantId")] Guid? applicantUserId,
        CancellationToken ct)
    {
        try
        {
            var items = await _service.ListAsync(applicantUserId, ct);
            return Ok(new { data = items });
        }
        catch (ApplicationServiceException ex)
        {
            return ToErrorResult(ex);
        }
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        try
        {
            var detail = await _service.GetAsync(id, ct);
            return Ok(new { data = detail });
        }
        catch (ApplicationServiceException ex)
        {
            return ToErrorResult(ex);
        }
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateRouteRequest request, CancellationToken ct)
    {
        try
        {
            var id = await _service.CreateAsync(request, ct);
            return Created($"/api/approval-routes/{id}", new { data = new { id } });
        }
        catch (ApplicationServiceException ex)
        {
            return ToErrorResult(ex);
        }
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateRouteRequest request, CancellationToken ct)
    {
        try
        {
            await _service.UpdateAsync(id, request, ct);
            return NoContent();
        }
        catch (ApplicationServiceException ex)
        {
            return ToErrorResult(ex);
        }
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        try
        {
            await _service.DeleteAsync(id, ct);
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
