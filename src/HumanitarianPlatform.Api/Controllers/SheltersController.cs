using HumanitarianPlatform.Application.Shelters;
using HumanitarianPlatform.Domain.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HumanitarianPlatform.Api.Controllers;

[ApiController]
[Route("api/shelters")]
public class SheltersController : ControllerBase
{
    private readonly ShelterService _shelters;

    public SheltersController(ShelterService shelters) => _shelters = shelters;

    /// <summary>Every shelter, open or closed. Needs shelters.manage.</summary>
    [HttpGet]
    [Authorize(Policy = Permissions.SheltersManage)]
    public async Task<ActionResult<IReadOnlyList<ShelterDto>>> List(CancellationToken ct)
        => Ok(await _shelters.ListAsync(ct));

    /// <summary>Open shelters and their free places, for any signed-in person.</summary>
    [HttpGet("public")]
    [Authorize]
    public async Task<ActionResult<IReadOnlyList<ShelterDto>>> ListPublic(CancellationToken ct)
        => Ok(await _shelters.ListPublicAsync(ct));

    [HttpPost]
    [Authorize(Policy = Permissions.SheltersManage)]
    public async Task<ActionResult<ShelterDto>> Create([FromBody] SaveShelterDto dto, CancellationToken ct)
    {
        var created = await _shelters.CreateAsync(dto, ct);
        return Created($"/api/shelters/{created.Id}", created);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Permissions.SheltersManage)]
    public async Task<ActionResult<ShelterDto>> Update(Guid id, [FromBody] SaveShelterDto dto, CancellationToken ct)
        => Ok(await _shelters.UpdateAsync(id, dto, ct));
}
