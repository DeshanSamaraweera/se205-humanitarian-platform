using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Application.Admin;
using HumanitarianPlatform.Domain.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HumanitarianPlatform.Api.Controllers;

/// <summary>System administration: staff accounts, roles and organisations. Needs users.manage.</summary>
[ApiController]
[Route("api/admin")]
[Authorize(Policy = Permissions.UsersManage)]
public class AdminController : ControllerBase
{
    private readonly AdminService _admin;

    public AdminController(AdminService admin) => _admin = admin;

    [HttpGet("users")]
    public async Task<ActionResult<IReadOnlyList<AdminUserRow>>> Users(CancellationToken ct)
        => Ok(await _admin.ListUsersAsync(ct));

    /// <summary>Creates a staff account with the chosen role.</summary>
    [HttpPost("users")]
    public async Task<ActionResult<AdminUserRow>> CreateUser([FromBody] CreateUserDto dto, CancellationToken ct)
    {
        var created = await _admin.CreateUserAsync(dto, ct);
        return Created($"/api/admin/users/{created.Id}", created);
    }

    /// <summary>Takes effect the next time the person signs in. You cannot change your own role.</summary>
    [HttpPut("users/{id:guid}/role")]
    public async Task<ActionResult<AdminUserRow>> ChangeRole(Guid id, [FromBody] ChangeRoleDto dto, CancellationToken ct)
        => Ok(await _admin.ChangeRoleAsync(id, dto, ct));

    /// <summary>A deactivated account cannot sign in. The last active administrator cannot be deactivated.</summary>
    [HttpPut("users/{id:guid}/active")]
    public async Task<ActionResult<AdminUserRow>> SetActive(Guid id, [FromBody] SetActiveDto dto, CancellationToken ct)
        => Ok(await _admin.SetActiveAsync(id, dto, ct));

    /// <summary>Each role and the permissions it holds.</summary>
    [HttpGet("roles")]
    public ActionResult<IReadOnlyList<RoleDto>> Roles() => Ok(_admin.ListRoles());

    [HttpGet("organisations")]
    public async Task<ActionResult<IReadOnlyList<OrganisationDto>>> Organisations(CancellationToken ct)
        => Ok(await _admin.ListOrganisationsAsync(ct));

    [HttpPost("organisations")]
    public async Task<ActionResult<OrganisationDto>> CreateOrganisation([FromBody] CreateOrganisationDto dto, CancellationToken ct)
    {
        var created = await _admin.CreateOrganisationAsync(dto, ct);
        return Created($"/api/admin/organisations/{created.Id}", created);
    }
}
