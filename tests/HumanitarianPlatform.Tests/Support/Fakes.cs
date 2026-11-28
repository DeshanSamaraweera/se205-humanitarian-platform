using System.Linq.Expressions;
using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Application.Auth;
using HumanitarianPlatform.Domain;
using HumanitarianPlatform.Infrastructure.Security;

namespace HumanitarianPlatform.Tests.Support;

/// <summary>Simple in-memory stand-ins so the application logic can be tested without a database.</summary>
public class InMemoryRepository<T> : IRepository<T> where T : class
{
    public List<T> Items { get; } = new();

    public virtual Task<T?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var idProperty = typeof(T).GetProperty("Id");
        return Task.FromResult(Items.FirstOrDefault(item => idProperty is not null && Equals(idProperty.GetValue(item), id)));
    }

    public virtual Task<IReadOnlyList<T>> ListAsync(Expression<Func<T, bool>>? filter = null, CancellationToken ct = default)
    {
        var matches = filter is null ? Items.ToList() : Items.Where(filter.Compile()).ToList();
        return Task.FromResult<IReadOnlyList<T>>(matches);
    }

    public virtual Task AddAsync(T entity, CancellationToken ct = default)
    {
        Items.Add(entity);
        return Task.CompletedTask;
    }
}

public class FakeUserRepository : InMemoryRepository<User>, IUserRepository
{
    public Task<User?> FindByEmailWithAccessAsync(string email, CancellationToken ct = default)
        => Task.FromResult(Items.FirstOrDefault(u => u.Email == email));

    public Task<bool> EmailExistsAsync(string email, CancellationToken ct = default)
        => Task.FromResult(Items.Any(u => u.Email == email));
}

public class FakeUnitOfWork : IUnitOfWork
{
    public int SaveCount { get; private set; }

    public Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        SaveCount++;
        return Task.FromResult(0);
    }

    public Task ExecuteInTransactionAsync(Func<CancellationToken, Task> work, CancellationToken ct = default) => work(ct);
}

public record RecordedAudit(string Action, string EntityType, string EntityId, Guid? UserId);

public class FakeAuditLogger : IAuditLogger
{
    public List<RecordedAudit> Events { get; } = new();

    public Task LogAsync(string action, string entityType, string entityId, object? details = null,
        Guid? userId = null, CancellationToken ct = default)
    {
        Events.Add(new RecordedAudit(action, entityType, entityId, userId));
        return Task.CompletedTask;
    }
}

public class FakeTokenService : IJwtTokenService
{
    public AccessToken Create(Guid userId, string email, string fullName,
        IReadOnlyCollection<string> roles, IReadOnlyCollection<string> permissions)
        => new($"token-for-{email}|{string.Join(',', permissions)}", DateTime.UtcNow.AddMinutes(60));
}

public class FakeCurrentUser : ICurrentUser
{
    private readonly HashSet<string> _permissions;

    public FakeCurrentUser(params string[] permissions) => _permissions = new HashSet<string>(permissions);

    public Guid? UserId { get; init; }

    public bool IsAuthenticated => UserId is not null;

    public bool HasPermission(string permission) => _permissions.Contains(permission);
}

/// <summary>An AuthService wired to fakes, with a helper to add users that already have roles and permissions.</summary>
internal class AuthFixture
{
    public FakeUserRepository Users { get; } = new();
    public InMemoryRepository<Role> Roles { get; } = new();
    public BcryptPasswordHasher Hasher { get; } = new();
    public FakeAuditLogger Audit { get; } = new();
    public FakeUnitOfWork Uow { get; } = new();
    public AuthService Service { get; }

    public AuthFixture()
    {
        Service = new AuthService(Users, Roles, Hasher, new FakeTokenService(), Audit, Uow);
    }

    public User AddUser(string email, string password, string roleName, string[] permissions, bool active = true)
    {
        var role = new Role { Name = roleName };
        foreach (var name in permissions)
        {
            var permission = new Permission { Name = name };
            role.Permissions.Add(new RolePermission
            {
                RoleId = role.Id, Role = role, PermissionId = permission.Id, Permission = permission
            });
        }

        var user = new User { Email = email, FullName = "Test User", PasswordHash = Hasher.Hash(password), IsActive = active };
        user.Roles.Add(new UserRole { UserId = user.Id, User = user, RoleId = role.Id, Role = role });
        Users.Items.Add(user);
        return user;
    }
}
