using ApprovalSystem.Application.Applications.Errors;
using ApprovalSystem.Application.Printing.Dtos;
using ApprovalSystem.Application.Printing.Services;
using ApprovalSystem.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApprovalSystem.Api.Controllers;

[ApiController]
[Route("api/print")]
[Authorize]
public class PrintController : ControllerBase
{
    private readonly IPrintService _service;

    public PrintController(IPrintService service)
    {
        _service = service;
    }

    [HttpGet("list")]
    public async Task<IActionResult> List(
        [FromQuery] string period = "fiscal",
        [FromQuery] int? year = null,
        [FromQuery(Name = "applicantId")] Guid? applicantUserId = null,
        [FromQuery] ApplicationStatus? status = null,
        [FromQuery] string? format = null,
        CancellationToken ct = default)
    {
        try
        {
            var kind = period.Equals("calendar", StringComparison.OrdinalIgnoreCase)
                ? StatisticsPeriodKindForPrint.Calendar
                : StatisticsPeriodKindForPrint.Fiscal;
            var query = new PrintListQuery(kind, year, applicantUserId, status);

            if (string.Equals(format, "pdf", StringComparison.OrdinalIgnoreCase))
            {
                var pdf = await _service.GetListPdfAsync(query, ct);
                return File(pdf, "application/pdf",
                    $"applications-{DateTime.UtcNow:yyyyMMddHHmmss}.pdf");
            }

            var data = await _service.GetListDataAsync(query, ct);
            return Ok(new { data });
        }
        catch (ApplicationServiceException ex)
        {
            return ToErrorResult(ex);
        }
    }

    [HttpGet("form/{applicationId:guid}")]
    public async Task<IActionResult> Form(
        Guid applicationId,
        [FromQuery] string? format = null,
        CancellationToken ct = default)
    {
        try
        {
            if (string.Equals(format, "pdf", StringComparison.OrdinalIgnoreCase))
            {
                var pdf = await _service.GetFormPdfAsync(applicationId, ct);
                return File(pdf, "application/pdf",
                    $"application-{applicationId:N}.pdf");
            }

            var data = await _service.GetFormDataAsync(applicationId, ct);
            return Ok(new { data });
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
