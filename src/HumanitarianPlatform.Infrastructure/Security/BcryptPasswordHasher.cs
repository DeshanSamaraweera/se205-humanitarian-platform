using HumanitarianPlatform.Application.Abstractions;

namespace HumanitarianPlatform.Infrastructure.Security;

/// <summary>BCrypt with a per-password random salt. Work factor 11 is roughly 100 ms per hash.</summary>
public class BcryptPasswordHasher : IPasswordHasher
{
    private const int WorkFactor = 11;

    // Computed once, on first use.
    private static readonly string Dummy = BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString(), WorkFactor);

    public string Hash(string password) => BCrypt.Net.BCrypt.HashPassword(password, WorkFactor);

    public bool Verify(string password, string hash) => BCrypt.Net.BCrypt.Verify(password, hash);

    public string DummyHash => Dummy;
}
