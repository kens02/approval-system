using ApprovalSystem.Application.Applications.Dtos;
using ApprovalSystem.Application.Applications.Errors;
using ApprovalSystem.Application.Applications.Services;
using ApprovalSystem.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApprovalSystem.Api.Controllers;

[ApiController]
[Route("api/applications")]
[Authorize]
public class ApplicationsController : ControllerBase
{
    private readonly IApplicationService _applications;
    private readonly ISubmitService _submit;

    public ApplicationsController(IApplicationService applications, ISubmitService submit)
    {
        _applications = applications;
        _submit = submit;
    }

    [HttpPost("leave")]
    public async Task<IActionResult> CreateLeave([FromBody] CreateLeaveApplicationRequest request, CancellationToken ct)
    {
        try
        {
            var id = await _applications.CreateLeaveAsync(request, ct);
            return Created($"/api/applications/{id}", new { data = new { id } });
        }
        catch (ApplicationServiceException ex)
        {
            return ToErrorResult(ex);
        }
    }

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] ApplicationStatus? status,
        [FromQuery(Name = "applicantId")] Guid? applicantUserId,
        [FromQuery] DateOnly? dateFrom,
        [FromQuery] DateOnly? dateTo,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        try
        {
            var result = await _applications.ListAsync(
                new ApplicationListQuery(status, applicantUserId, dateFrom, dateTo, page, pageSize), ct);
            return Ok(new
            {
                data = result.Items,
                pagination = new { result.Page, result.PageSize, result.TotalCount },
            });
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
            var detail = await _applications.GetAsync(id, ct);
            return Ok(new { data = detail });
        }
        catch (ApplicationServiceException ex)
        {
            return ToErrorResult(ex);
        }
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateLeaveApplicationRequest request, CancellationToken ct)
    {
        try
        {
            await _applications.UpdateLeaveAsync(id, request, ct);
            return NoContent();
        }
        catch (ApplicationServiceException ex)
        {
            return ToErrorResult(ex);
        }
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken ct)
    {
        try
        {
            await _applications.CancelAsync(id, ct);
            return NoContent();
        }
        catch (ApplicationServiceException ex)
        {
            return ToErrorResult(ex);
        }
    }

    [HttpPost("{id:guid}/submit")]
    public async Task<IActionResult> Submit(Guid id, CancellationToken ct)
    {
        try
        {
            var number = await _submit.SubmitAsync(id, ct);
            return Ok(new { data = new { applicationNumber = number, status = "in_progress" } });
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
