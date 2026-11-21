using System.Net.Mail;
using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Application.Common;
using HumanitarianPlatform.Domain;
using HumanitarianPlatform.Domain.Common;
using HumanitarianPlatform.Domain.Security;

namespace HumanitarianPlatform.Application.Auth;

public record LoginRequest(string Email, string Password);

public record RegisterRequest(string Email, string Password, string FullName,
    string? Phone = null, string PreferredLanguage = "en");

public record UserProfile(Guid Id, string Email, string FullName,
    IReadOnlyList<string> Roles, IReadOnlyList<string> Permissions);

public record AuthResponse(string AccessToken, DateTime ExpiresAtUtc, UserProfile User);

/// <summary>Sign-in and self-registration. Every attempt, successful or not, leaves an audit record.</summary>
public class AuthService
{
    private readonly IUserRepository _users;
    private readonly IRepository<Role> _roles;
    private readonly IPasswordHasher _hasher;
    private readonly IJwtTokenService _tokens;
    private readonly IAuditLogger _audit;
    private readonly IUnitOfWork _uow;

    public AuthService(IUserRepository users, IRepository<Role> roles, IPasswordHasher hasher,
        IJwtTokenService tokens, IAuditLogger audit, IUnitOfWork uow)
    {
        _users = users;
        _roles = roles;
        _hasher = hasher;
        _tokens = tokens;
        _audit = audit;
        _uow = uow;
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var email = NormalizeEmail(request.Email);
        var user = await _users.FindByEmailWithAccessAsync(email, ct);

        // Always verify a hash, so the response time does not reveal whether the email exists.
        var passwordOk = _hasher.Verify(request.Password, user?.PasswordHash ?? _hasher.DummyHash);

        if (user is null || !user.IsActive || !passwordOk)
        {
            await _audit.LogAsync("auth.login.failed", nameof(User), user?.Id.ToString() ?? "unknown",
                new { email }, user?.Id, ct);
            await _uow.SaveChangesAsync(ct);
            throw new AuthenticationFailedException("Invalid email or password.");
        }

        var roles = user.Roles.Select(ur => ur.Role!.Name).Distinct().OrderBy(n => n).ToList();
        var permissions = user.Roles
            .SelectMany(ur => ur.Role!.Permissions)
            .Select(rp => rp.Permission!.Name)
            .Distinct()
            .OrderBy(n => n)
            .ToList();

        var token = _tokens.Create(user.Id, user.Email, user.FullName, roles, permissions);

        await _audit.LogAsync("auth.login.succeeded", nameof(User), user.Id.ToString(), null, user.Id, ct);
        await _uow.SaveChangesAsync(ct);

        return new AuthResponse(token.Token, token.ExpiresAtUtc,
            new UserProfile(user.Id, user.Email, user.FullName, roles, permissions));
    }

    public async Task<UserProfile> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        var email = NormalizeEmail(request.Email);
        ValidateRegistration(email, request);

        if (await _users.EmailExistsAsync(email, ct))
            throw new DomainException("An account with this email already exists.");

        var role = (await _roles.ListAsync(r => r.Name == RoleNames.AffectedPerson, ct)).FirstOrDefault()
            ?? throw new DomainException("Roles have not been set up yet. Start the API once in Development to seed them.");

        var user = new User
        {
            Email = email,
            FullName = request.FullName.Trim(),
            Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim(),
            PreferredLanguage = string.IsNullOrWhiteSpace(request.PreferredLanguage)
                ? "en"
                : request.PreferredLanguage.Trim().ToLowerInvariant(),
            PasswordHash = _hasher.Hash(request.Password)
        };
        user.Roles.Add(new UserRole { UserId = user.Id, RoleId = role.Id });

        await _users.AddAsync(user, ct);
        await _audit.LogAsync("auth.registered", nameof(User), user.Id.ToString(), new { email }, user.Id, ct);
        await _uow.SaveChangesAsync(ct);

        // Self-registered accounts are always plain affected persons: other roles are granted by an administrator.
        return new UserProfile(user.Id, user.Email, user.FullName,
            new[] { role.Name }, Permissions.ByRole[RoleNames.AffectedPerson]);
    }

    private static string NormalizeEmail(string? email) => (email ?? string.Empty).Trim().ToLowerInvariant();

    private static void ValidateRegistration(string email, RegisterRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (!MailAddress.TryCreate(email, out var parsed) || parsed.Address != email)
            errors["email"] = new[] { "Enter a valid email address." };

        if (string.IsNullOrWhiteSpace(request.FullName) || request.FullName.Trim().Length > 200)
            errors["fullName"] = new[] { "Full name is required (up to 200 characters)." };

        var password = request.Password ?? string.Empty;
        var problems = new List<string>();
        if (password.Length < 8) problems.Add("Use at least 8 characters.");
        if (password.Length > 128) problems.Add("Use at most 128 characters.");
        if (!password.Any(char.IsUpper)) problems.Add("Include an uppercase letter.");
        if (!password.Any(char.IsLower)) problems.Add("Include a lowercase letter.");
        if (!password.Any(char.IsDigit)) problems.Add("Include a digit.");
        if (problems.Count > 0) errors["password"] = problems.ToArray();

        if (errors.Count > 0) throw new ValidationFailedException(errors);
    }
}
