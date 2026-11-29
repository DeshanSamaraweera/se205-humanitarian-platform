namespace HumanitarianPlatform.Application.Abstractions;

public record AdminUserRow(Guid Id, string Email, string FullName, string? OrganisationName, IReadOnlyList<string> Roles,
    bool IsActive, DateTime CreatedAtUtc);

/// <summary>Read and write helpers for user administration that a plain repository cannot offer (role links).</summary>
public interface IAdminStore
{
    Task<IReadOnlyList<AdminUserRow>> ListUsersAsync(CancellationToken ct = default);
    Task<IReadOnlyList<string>> GetRoleNamesAsync(Guid userId, CancellationToken ct = default);
    Task<int> CountActiveInRoleAsync(string roleName, CancellationToken ct = default);

    /// <summary>Gives the user exactly one role. Does not save: the unit of work does.</summary>
    Task ReplaceRoleAsync(Guid userId, Guid roleId, CancellationToken ct = default);
}
