using HumanitarianPlatform.Application.Reports;
using HumanitarianPlatform.Domain.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HumanitarianPlatform.Api.Controllers;

[ApiController]
[Route("api/metrics")]
[Authorize(Policy = Permissions.ReportsView)]
public class MetricsController : ControllerBase
{
    private readonly MetricsService _metrics;

    public MetricsController(MetricsService metrics) => _metrics = metrics;

    /// <summary>Unresolved cases, response time, stock use, shelter occupancy and the AI override rate.</summary>
    [HttpGet]
    public async Task<ActionResult<MetricsDto>> Get(CancellationToken ct) => Ok(await _metrics.GetAsync(ct));
}
