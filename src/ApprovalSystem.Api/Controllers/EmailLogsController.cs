using ApprovalSystem.Application.Applications.Errors;
using ApprovalSystem.Application.Notifications.Dtos;
using ApprovalSystem.Application.Notifications.Services;
using ApprovalSystem.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApprovalSystem.Api.Controllers;

[ApiController]
[Route("api/email-logs")]
[Authorize]
public class EmailLogsController : ControllerBase
{
    private readonly IEmailLogService _service;

    public EmailLogsController(IEmailLogService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] EmailSendStatus? status,
        [FromQuery] DateTime? dateFrom,
        [FromQuery] DateTime? dateTo,
        [FromQuery] Guid? applicationId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken ct = default)
    {
        try
        {
            var result = await _service.ListAsync(
                new EmailLogQuery(status, dateFrom, dateTo, applicationId, page, pageSize), ct);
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
            var detail = await _service.GetAsync(id, ct);
            return Ok(new { data = detail });
        }
        catch (ApplicationServiceException ex)
        {
            return ToErrorResult(ex);
        }
    }

    [HttpPost("{id:guid}/resend")]
    public async Task<IActionResult> Resend(Guid id, CancellationToken ct)
    {
        try
        {
            await _service.ResendAsync(id, ct);
            return Accepted();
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
