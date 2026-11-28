using HumanitarianPlatform.Application.Requests;
using HumanitarianPlatform.Domain.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HumanitarianPlatform.Api.Controllers;

[ApiController]
[Route("api/recommendations")]
public class RecommendationsController : ControllerBase
{
    private readonly DecisionService _decisions;

    public RecommendationsController(DecisionService decisions) => _decisions = decisions;

    /// <summary>
    /// Approve, modify, reject or defer an assessment. Modify and reject need a reason. Critical requests
    /// need the ai.decide.critical permission.
    /// </summary>
    [HttpPost("{id:guid}/decision")]
    [Authorize(Policy = Permissions.AiDecide)]
    public async Task<ActionResult<RequestDetailDto>> Decide(Guid id, DecideRecommendationDto dto, CancellationToken ct)
        => Ok(await _decisions.DecideAsync(id, dto, ct));
}
