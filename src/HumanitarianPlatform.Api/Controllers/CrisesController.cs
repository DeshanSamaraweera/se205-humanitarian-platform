using HumanitarianPlatform.Application.Crises;
using HumanitarianPlatform.Domain.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HumanitarianPlatform.Api.Controllers;

[ApiController]
[Route("api/crises")]
[Authorize(Policy = Permissions.CrisesManage)]
public class CrisesController : ControllerBase
{
    private readonly CrisisService _crises;

    public CrisesController(CrisisService crises) => _crises = crises;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CrisisDto>>> List(CancellationToken ct) => Ok(await _crises.ListAsync(ct));

    /// <summary>Creates a crisis response, Planned unless Activate is true.</summary>
    [HttpPost]
    public async Task<ActionResult<CrisisDto>> Create([FromBody] CreateCrisisDto dto, CancellationToken ct)
    {
        var created = await _crises.CreateAsync(dto, ct);
        return Created($"/api/crises/{created.Id}", created);
    }

    /// <summary>Planned, Active, Stabilising or Closed. Closed is final. New requests go to the newest Active crisis.</summary>
    [HttpPut("{id:guid}/status")]
    public async Task<ActionResult<CrisisDto>> ChangeStatus(Guid id, [FromBody] ChangeCrisisStatusDto dto, CancellationToken ct)
        => Ok(await _crises.ChangeStatusAsync(id, dto, ct));

    [HttpPost("{id:guid}/areas")]
    public async Task<ActionResult<CrisisDto>> AddArea(Guid id, [FromBody] AddAreaDto dto, CancellationToken ct)
        => Ok(await _crises.AddAreaAsync(id, dto, ct));
}
