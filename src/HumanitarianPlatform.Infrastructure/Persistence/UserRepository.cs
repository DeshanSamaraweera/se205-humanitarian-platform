using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Domain;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianPlatform.Infrastructure.Persistence;

public class UserRepository : EfRepository<User>, IUserRepository
{
    public UserRepository(AppDbContext db) : base(db) { }

    public Task<User?> FindByEmailWithAccessAsync(string email, CancellationToken ct = default) =>
        Db.Users
            .Include(u => u.Roles)
                .ThenInclude(ur => ur.Role)
                .ThenInclude(r => r!.Permissions)
                .ThenInclude(rp => rp.Permission)
            .AsSplitQuery()
            .FirstOrDefaultAsync(u => u.Email == email, ct);

    public Task<bool> EmailExistsAsync(string email, CancellationToken ct = default) =>
        Db.Users.AnyAsync(u => u.Email == email, ct);
}
