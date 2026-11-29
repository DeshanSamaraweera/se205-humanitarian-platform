using HumanitarianPlatform.Application.Volunteers;
using HumanitarianPlatform.Domain.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HumanitarianPlatform.Api.Controllers;

[ApiController]
[Route("api/volunteers")]
[Authorize(Policy = Permissions.VolunteersManage)]
public class VolunteersController : ControllerBase
{
    private readonly VolunteerService _volunteers;

    public VolunteersController(VolunteerService volunteers) => _volunteers = volunteers;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<VolunteerDto>>> List(CancellationToken ct)
        => Ok(await _volunteers.ListVolunteersAsync(ct));

    [HttpPost]
    public async Task<ActionResult<VolunteerDto>> Register([FromBody] SaveVolunteerDto dto, CancellationToken ct)
    {
        var created = await _volunteers.RegisterAsync(dto, ct);
        return Created($"/api/volunteers/{created.Id}", created);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<VolunteerDto>> Update(Guid id, [FromBody] SaveVolunteerDto dto, CancellationToken ct)
        => Ok(await _volunteers.UpdateAsync(id, dto, ct));

    /// <summary>Only verified volunteers can be given tasks.</summary>
    [HttpPost("{id:guid}/verify")]
    public async Task<ActionResult<VolunteerDto>> Verify(Guid id, CancellationToken ct)
        => Ok(await _volunteers.VerifyAsync(id, ct));

    [HttpGet("tasks")]
    public async Task<ActionResult<IReadOnlyList<VolunteerTaskDto>>> Tasks(CancellationToken ct)
        => Ok(await _volunteers.ListTasksAsync(ct));

    [HttpPost("tasks")]
    public async Task<ActionResult<VolunteerTaskDto>> CreateTask([FromBody] CreateTaskDto dto, CancellationToken ct)
    {
        var created = await _volunteers.CreateTaskAsync(dto, ct);
        return Created($"/api/volunteers/tasks/{created.Id}", created);
    }

    /// <summary>Suggested volunteers for a task: skills, availability and distance, best first, with reasons.</summary>
    [HttpGet("tasks/{id:guid}/matches")]
    public async Task<ActionResult<IReadOnlyList<VolunteerMatchDto>>> Matches(Guid id, CancellationToken ct)
        => Ok(await _volunteers.SuggestAsync(id, ct));

    [HttpPost("tasks/{id:guid}/assign")]
    public async Task<ActionResult<VolunteerTaskDto>> Assign(Guid id, [FromBody] AssignTaskDto dto, CancellationToken ct)
        => Ok(await _volunteers.AssignAsync(id, dto, ct));

    /// <summary>Records the volunteer's answer: accepted, or declined (which reopens the task).</summary>
    [HttpPost("tasks/{id:guid}/respond")]
    public async Task<ActionResult<VolunteerTaskDto>> Respond(Guid id, [FromBody] RespondDto dto, CancellationToken ct)
        => Ok(await _volunteers.RespondAsync(id, dto, ct));

    [HttpPost("tasks/{id:guid}/complete")]
    public async Task<ActionResult<VolunteerTaskDto>> Complete(Guid id, [FromBody] CompleteTaskDto dto, CancellationToken ct)
        => Ok(await _volunteers.CompleteAsync(id, dto, ct));

    [HttpPost("tasks/{id:guid}/cancel")]
    public async Task<ActionResult<VolunteerTaskDto>> Cancel(Guid id, CancellationToken ct)
        => Ok(await _volunteers.CancelAsync(id, ct));
}
