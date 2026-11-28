using HumanitarianPlatform.Application.Requests;
using HumanitarianPlatform.Domain.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HumanitarianPlatform.Api.Controllers;

[ApiController]
[Route("api/requests")]
public class RequestsController : ControllerBase
{
    private readonly RequestService _requests;

    public RequestsController(RequestService requests) => _requests = requests;

    /// <summary>Ask for help. The request is saved straight away and assessed in the background.</summary>
    [HttpPost]
    [Authorize(Policy = Permissions.RequestsCreate)]
    public async Task<ActionResult<RequestSummaryDto>> Submit(SubmitRequestDto dto, CancellationToken ct)
    {
        var created = await _requests.SubmitAsync(dto, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    /// <summary>The signed-in person's own requests, newest first.</summary>
    [HttpGet("mine")]
    [Authorize(Policy = Permissions.RequestsCreate)]
    public async Task<ActionResult<IReadOnlyList<RequestSummaryDto>>> Mine(CancellationToken ct)
        => Ok(await _requests.ListMineAsync(ct));

    /// <summary>Requests waiting for a decision, most urgent first.</summary>
    [HttpGet("review-queue")]
    [Authorize(Policy = Permissions.RequestsReview)]
    public async Task<ActionResult<IReadOnlyList<ReviewQueueItemDto>>> ReviewQueue(
        [FromQuery] int take = 50, CancellationToken ct = default)
        => Ok(await _requests.GetReviewQueueAsync(take, ct));

    /// <summary>Approved requests still being worked on, most urgent first. For reviewers and allocators.</summary>
    [HttpGet("active")]
    [Authorize]
    public async Task<ActionResult<IReadOnlyList<StaffRequestDto>>> Active(
        [FromQuery] int take = 100, CancellationToken ct = default)
        => Ok(await _requests.ListActiveAsync(take, ct));

    /// <summary>One request with its history. Reviewers also get the assessment.</summary>
    [HttpGet("{id:guid}")]
    [Authorize]
    public async Task<ActionResult<RequestDetailDto>> Get(Guid id, CancellationToken ct)
        => Ok(await _requests.GetAsync(id, ct));
}
