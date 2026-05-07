using ApprovalSystem.Application.Applications.Errors;
using ApprovalSystem.Application.Tenants.Dtos;
using ApprovalSystem.Application.Tenants.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApprovalSystem.Api.Controllers.Admin;

[ApiController]
[Route("api/admin/tenants")]
[Authorize]
public class TenantsController : ControllerBase
{
    private readonly ITenantAdminService _service;

    public TenantsController(ITenantAdminService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] bool? isActive,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken ct = default)
    {
        try
        {
            var result = await _service.ListAsync(new TenantListQuery(isActive, page, pageSize), ct);
            return Ok(new
            {
                data = result.Items,
                pagination = new { result.Page, result.PageSize, result.TotalCount },
            });
        }
        catch (ApplicationServiceException ex) { return ToErrorResult(ex); }
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        try { return Ok(new { data = await _service.GetAsync(id, ct) }); }
        catch (ApplicationServiceException ex) { return ToErrorResult(ex); }
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateTenantRequest request, CancellationToken ct)
    {
        try
        {
            var id = await _service.CreateAsync(request, ct);
            return Created($"/api/admin/tenants/{id}", new { data = new { id } });
        }
        catch (ApplicationServiceException ex) { return ToErrorResult(ex); }
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateTenantRequest request, CancellationToken ct)
    {
        try
        {
            await _service.UpdateAsync(id, request, ct);
            return NoContent();
        }
        catch (ApplicationServiceException ex) { return ToErrorResult(ex); }
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken ct)
    {
        try
        {
            await _service.DeactivateAsync(id, ct);
            return NoContent();
        }
        catch (ApplicationServiceException ex) { return ToErrorResult(ex); }
    }

    [HttpGet("{id:guid}/stats")]
    public async Task<IActionResult> Stats(Guid id, CancellationToken ct)
    {
        try { return Ok(new { data = await _service.GetStatsAsync(id, ct) }); }
        catch (ApplicationServiceException ex) { return ToErrorResult(ex); }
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
