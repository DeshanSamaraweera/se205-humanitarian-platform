using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Domain;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianPlatform.Infrastructure.Persistence;

public class AdminStore : IAdminStore
{
    private readonly AppDbContext _db;

    public AdminStore(AppDbContext db) => _db = db;

    public async Task<IReadOnlyList<AdminUserRow>> ListUsersAsync(CancellationToken ct = default)
    {
        var rows = await _db.Users.AsNoTracking()
            .Select(u => new
            {
                u.Id, u.Email, u.FullName, u.IsActive, u.CreatedAtUtc,
                Organisation = u.Organisation == null ? null : u.Organisation.Name,
                Roles = u.Roles.Select(r => r.Role!.Name).ToList()
            })
            .ToListAsync(ct);

        return rows.OrderBy(r => r.FullName)
            .Select(r => new AdminUserRow(r.Id, r.Email, r.FullName, r.Organisation, r.Roles.OrderBy(x => x).ToList(),
                r.IsActive, r.CreatedAtUtc))
            .ToList();
    }

    public async Task<IReadOnlyList<string>> GetRoleNamesAsync(Guid userId, CancellationToken ct = default)
        => await _db.Set<UserRole>().Where(x => x.UserId == userId).Select(x => x.Role!.Name).ToListAsync(ct);

    public Task<int> CountActiveInRoleAsync(string roleName, CancellationToken ct = default)
        => _db.Set<UserRole>().CountAsync(x => x.Role!.Name == roleName && x.User!.IsActive, ct);

    public async Task ReplaceRoleAsync(Guid userId, Guid roleId, CancellationToken ct = default)
    {
        // Explicit delete and insert: removing from a tracked collection would "sever" a required link, which this
        // model forbids (no implicit deletes anywhere).
        var existing = await _db.Set<UserRole>().Where(x => x.UserId == userId).ToListAsync(ct);
        _db.Set<UserRole>().RemoveRange(existing);
        _db.Set<UserRole>().Add(new UserRole { UserId = userId, RoleId = roleId });
    }
}
