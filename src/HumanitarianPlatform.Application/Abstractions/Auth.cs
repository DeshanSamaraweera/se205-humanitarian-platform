using HumanitarianPlatform.Domain;

namespace HumanitarianPlatform.Application.Abstractions;

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string hash);

    /// <summary>
    /// A valid hash of a random password. Verifying against it when the email is unknown makes a failed
    /// login take the same time whether or not the account exists.
    /// </summary>
    string DummyHash { get; }
}

public record AccessToken(string Token, DateTime ExpiresAtUtc);

public interface IJwtTokenService
{
    AccessToken Create(Guid userId, string email, string fullName,
        IReadOnlyCollection<string> roles, IReadOnlyCollection<string> permissions);
}

public interface IUserRepository : IRepository<User>
{
    /// <summary>Loads the user with roles and permissions, ready to build a token from.</summary>
    Task<User?> FindByEmailWithAccessAsync(string email, CancellationToken ct = default);
    Task<bool> EmailExistsAsync(string email, CancellationToken ct = default);
}

/// <summary>Details of the current HTTP request behind an interface, so lower layers need no ASP.NET types.</summary>
public interface IRequestContext
{
    string? IpAddress { get; }
    string? CorrelationId { get; }
}
