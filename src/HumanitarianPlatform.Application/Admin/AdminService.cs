using System.Net.Mail;
using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Application.Common;
using HumanitarianPlatform.Domain;
using HumanitarianPlatform.Domain.Common;
using HumanitarianPlatform.Domain.Security;

namespace HumanitarianPlatform.Application.Admin;

public record RoleDto(string Name, IReadOnlyList<string> Permissions);
public record OrganisationDto(Guid Id, string Name, OrganisationType Type, string CountryCode, bool IsActive);
public record CreateOrganisationDto(string Name, OrganisationType Type, string CountryCode);
public record CreateUserDto(string Email, string FullName, string Password, string Role, Guid? OrganisationId);
public record ChangeRoleDto(string Role);
public record SetActiveDto(bool IsActive);

/// <summary>
/// Staff accounts, roles and organisations. Self-registered people are always plain affected persons; every
/// other role is granted here, by a system administrator. Two guards keep the system from locking itself out.
/// </summary>
public class AdminService
{
    private readonly IUserRepository _users;
    private readonly IRepository<Role> _roles;
    private readonly IRepository<Organisation> _organisations;
    private readonly IAdminStore _store;
    private readonly IPasswordHasher _hasher;
    private readonly ICurrentUser _currentUser;
    private readonly IAuditLogger _audit;
    private readonly IUnitOfWork _uow;

    public AdminService(IUserRepository users, IRepository<Role> roles, IRepository<Organisation> organisations,
        IAdminStore store, IPasswordHasher hasher, ICurrentUser currentUser, IAuditLogger audit, IUnitOfWork uow)
    {
        _users = users;
        _roles = roles;
        _organisations = organisations;
        _store = store;
        _hasher = hasher;
        _currentUser = currentUser;
        _audit = audit;
        _uow = uow;
    }

    public async Task<IReadOnlyList<AdminUserRow>> ListUsersAsync(CancellationToken ct = default)
    {
        RequireManage();
        return await _store.ListUsersAsync(ct);
    }

    /// <summary>What each role may do. Comes straight from the permission table the API enforces.</summary>
    public IReadOnlyList<RoleDto> ListRoles()
    {
        RequireManage();
        return RoleNames.All.Select(name => new RoleDto(name, Permissions.ByRole[name])).ToList();
    }

    public async Task<AdminUserRow> CreateUserAsync(CreateUserDto dto, CancellationToken ct = default)
    {
        RequireManage();
        var adminId = RequireUser();

        var email = (dto.Email ?? "").Trim().ToLowerInvariant();
        var errors = new Dictionary<string, string[]>();
        if (!MailAddress.TryCreate(email, out var parsed) || parsed.Address != email)
            errors["email"] = new[] { "Enter a valid email address." };
        if (string.IsNullOrWhiteSpace(dto.FullName) || dto.FullName.Trim().Length > 200)
            errors["fullname"] = new[] { "Full name is required (up to 200 characters)." };

        var password = dto.Password ?? "";
        var problems = new List<string>();
        if (password.Length < 8) problems.Add("Use at least 8 characters.");
        if (password.Length > 128) problems.Add("Use at most 128 characters.");
        if (!password.Any(char.IsUpper)) problems.Add("Include an uppercase letter.");
        if (!password.Any(char.IsLower)) problems.Add("Include a lowercase letter.");
        if (!password.Any(char.IsDigit)) problems.Add("Include a digit.");
        if (problems.Count > 0) errors["password"] = problems.ToArray();

        if (!RoleNames.All.Contains(dto.Role)) errors["role"] = new[] { "Choose one of the listed roles." };
        if (dto.OrganisationId is { } orgId && await _organisations.GetByIdAsync(orgId, ct) is null)
            errors["organisationid"] = new[] { "Choose an organisation from the list." };
        if (errors.Count > 0) throw new ValidationFailedException(errors);

        if (await _users.EmailExistsAsync(email, ct))
            throw new DomainException("An account with this email already exists.");

        var role = (await _roles.ListAsync(r => r.Name == dto.Role, ct)).FirstOrDefault()
            ?? throw new DomainException("That role has not been set up yet. Start the API once to seed the roles.");

        var user = new User
        {
            Email = email,
            FullName = dto.FullName.Trim(),
            OrganisationId = dto.OrganisationId,
            PasswordHash = _hasher.Hash(password)
        };
        user.Roles.Add(new UserRole { UserId = user.Id, RoleId = role.Id });

        await _users.AddAsync(user, ct);
        await _audit.LogAsync("admin.user.created", nameof(User), user.Id.ToString(), new { email, role = role.Name }, adminId, ct);
        await _uow.SaveChangesAsync(ct);

        return (await _store.ListUsersAsync(ct)).First(u => u.Id == user.Id);
    }

    public async Task<AdminUserRow> ChangeRoleAsync(Guid userId, ChangeRoleDto dto, CancellationToken ct = default)
    {
        RequireManage();
        var adminId = RequireUser();
        if (userId == adminId) throw new DomainException("You cannot change your own role.");

        var user = await _users.GetByIdAsync(userId, ct) ?? throw new KeyNotFoundException("User not found.");
        if (!RoleNames.All.Contains(dto.Role))
            throw new ValidationFailedException(new Dictionary<string, string[]> { ["role"] = new[] { "Choose one of the listed roles." } });

        var role = (await _roles.ListAsync(r => r.Name == dto.Role, ct)).FirstOrDefault()
            ?? throw new DomainException("That role has not been set up yet.");

        var current = await _store.GetRoleNamesAsync(userId, ct);
        if (current.Contains(RoleNames.SystemAdministrator) && dto.Role != RoleNames.SystemAdministrator && user.IsActive)
            await RequireAnotherAdministratorAsync(ct);

        await _store.ReplaceRoleAsync(userId, role.Id, ct);
        await _audit.LogAsync("admin.user.role_changed", nameof(User), userId.ToString(),
            new { from = current, to = role.Name }, adminId, ct);
        await _uow.SaveChangesAsync(ct);

        return (await _store.ListUsersAsync(ct)).First(u => u.Id == userId);
    }

    public async Task<AdminUserRow> SetActiveAsync(Guid userId, SetActiveDto dto, CancellationToken ct = default)
    {
        RequireManage();
        var adminId = RequireUser();
        if (userId == adminId && !dto.IsActive) throw new DomainException("You cannot deactivate your own account.");

        var user = await _users.GetByIdAsync(userId, ct) ?? throw new KeyNotFoundException("User not found.");
        if (!dto.IsActive && user.IsActive && (await _store.GetRoleNamesAsync(userId, ct)).Contains(RoleNames.SystemAdministrator))
            await RequireAnotherAdministratorAsync(ct);

        user.IsActive = dto.IsActive;
        await _audit.LogAsync("admin.user.active_changed", nameof(User), userId.ToString(), new { dto.IsActive }, adminId, ct);
        await _uow.SaveChangesAsync(ct);

        return (await _store.ListUsersAsync(ct)).First(u => u.Id == userId);
    }

    public async Task<IReadOnlyList<OrganisationDto>> ListOrganisationsAsync(CancellationToken ct = default)
    {
        RequireManage();
        return (await _organisations.ListAsync(null, ct)).OrderBy(o => o.Name)
            .Select(o => new OrganisationDto(o.Id, o.Name, o.Type, o.CountryCode, o.IsActive)).ToList();
    }

    public async Task<OrganisationDto> CreateOrganisationAsync(CreateOrganisationDto dto, CancellationToken ct = default)
    {
        RequireManage();
        var adminId = RequireUser();

        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(dto.Name)) errors["name"] = new[] { "Enter a name." };
        else if (dto.Name.Trim().Length > 200) errors["name"] = new[] { "Keep the name under 200 characters." };
        var country = (dto.CountryCode ?? "").Trim().ToUpperInvariant();
        if (country.Length != 2 || !country.All(char.IsLetter)) errors["countrycode"] = new[] { "Use a two-letter country code, such as LK." };
        if (!Enum.IsDefined(dto.Type)) errors["type"] = new[] { "Choose an organisation type." };
        if (errors.Count > 0) throw new ValidationFailedException(errors);

        var organisation = new Organisation { Name = dto.Name.Trim(), Type = dto.Type, CountryCode = country };
        await _organisations.AddAsync(organisation, ct);
        await _audit.LogAsync("admin.organisation.created", nameof(Organisation), organisation.Id.ToString(),
            new { organisation.Name }, adminId, ct);
        await _uow.SaveChangesAsync(ct);
        return new OrganisationDto(organisation.Id, organisation.Name, organisation.Type, organisation.CountryCode, organisation.IsActive);
    }

    private async Task RequireAnotherAdministratorAsync(CancellationToken ct)
    {
        if (await _store.CountActiveInRoleAsync(RoleNames.SystemAdministrator, ct) <= 1)
            throw new DomainException("There must always be at least one active system administrator.");
    }

    private void RequireManage()
    {
        if (!_currentUser.HasPermission(Permissions.UsersManage))
            throw new UnauthorizedAccessException("You do not have permission to manage users.");
    }

    private Guid RequireUser() => _currentUser.UserId ?? throw new UnauthorizedAccessException("Sign in first.");
}
