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
    private readonly IWorkflowService _workflow;

    public ApplicationsController(
        IApplicationService applications,
        ISubmitService submit,
        IWorkflowService workflow)
    {
        _applications = applications;
        _submit = submit;
        _workflow = workflow;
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

    [HttpPost("{id:guid}/approve")]
    public async Task<IActionResult> Approve(Guid id, [FromBody] DecisionCommentRequest? request, CancellationToken ct)
    {
        try
        {
            await _workflow.ApproveAsync(id, request?.Comment, ct);
            return NoContent();
        }
        catch (ApplicationServiceException ex)
        {
            return ToErrorResult(ex);
        }
    }

    [HttpPost("{id:guid}/reject")]
    public async Task<IActionResult> Reject(Guid id, [FromBody] DecisionCommentRequest request, CancellationToken ct)
    {
        try
        {
            var result = await _workflow.RejectAsync(id, request?.Comment ?? string.Empty, ct);
            return Ok(new { data = new { newApplicationId = result.NewApplicationId, newApplicationNumber = result.NewApplicationNumber } });
        }
        catch (ApplicationServiceException ex)
        {
            return ToErrorResult(ex);
        }
    }

    [HttpPost("{id:guid}/decide")]
    public async Task<IActionResult> Decide(Guid id, [FromBody] DecisionCommentRequest? request, CancellationToken ct)
    {
        try
        {
            await _workflow.DecideAsync(id, request?.Comment, ct);
            return NoContent();
        }
        catch (ApplicationServiceException ex)
        {
            return ToErrorResult(ex);
        }
    }

    [HttpPost("{id:guid}/close")]
    public async Task<IActionResult> Close(Guid id, CancellationToken ct)
    {
        try
        {
            var result = await _workflow.CloseAsync(id, ct);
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
