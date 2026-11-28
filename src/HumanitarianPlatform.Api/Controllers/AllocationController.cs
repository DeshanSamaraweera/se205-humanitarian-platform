using HumanitarianPlatform.Application.Allocation;
using HumanitarianPlatform.Domain.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HumanitarianPlatform.Api.Controllers;

/// <summary>Reserving stock or a shelter place for an approved request, and following it to the end.</summary>
[ApiController]
[Route("api/requests/{id:guid}")]
[Authorize(Policy = Permissions.ResourcesAllocate)]
public class AllocationController : ControllerBase
{
    private readonly AllocationService _allocation;

    public AllocationController(AllocationService allocation) => _allocation = allocation;

    /// <summary>What is needed, what is proposed, what is short, what is already promised.</summary>
    [HttpGet("allocation")]
    public async Task<ActionResult<AllocationPlanDto>> GetPlan(Guid id, CancellationToken ct)
        => Ok(await _allocation.GetPlanAsync(id, ct));

    /// <summary>Confirm the allocation: stock lines, or a shelter for a shelter request.</summary>
    [HttpPost("allocation")]
    public async Task<ActionResult<AllocationPlanDto>> Allocate(Guid id, AllocateDto dto, CancellationToken ct)
        => Ok(await _allocation.AllocateAsync(id, dto, ct));

    /// <summary>Move an assigned request on: Dispatch, then Deliver, then Close.</summary>
    [HttpPost("advance")]
    public async Task<ActionResult<AllocationPlanDto>> Advance(Guid id, AdvanceDto dto, CancellationToken ct)
        => Ok(await _allocation.AdvanceAsync(id, dto.Step, ct));
}
