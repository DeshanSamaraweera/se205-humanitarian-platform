using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Application.Audit;
using HumanitarianPlatform.Domain.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HumanitarianPlatform.Api.Controllers;

/// <summary>Newest audit events first. Needs the audit.read permission.</summary>
[ApiController]
[Route("api/audit")]
[Authorize(Policy = Permissions.AuditRead)]
public class AuditController : ControllerBase
{
    private readonly AuditService _audit;

    public AuditController(AuditService audit) => _audit = audit;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AuditEventDto>>> Get(
        [FromQuery] string? entityType, [FromQuery] string? entityId,
        [FromQuery] int take = 50, CancellationToken ct = default)
        => Ok(await _audit.QueryAsync(entityType, entityId, take, ct));
}
