using System.Text;
using HumanitarianPlatform.Api.Services;
using HumanitarianPlatform.Infrastructure.Security;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace HumanitarianPlatform.Tests.Auth;

public class PasswordHasherTests
{
    private readonly BcryptPasswordHasher _hasher = new();

    [Fact]
    public void Hash_is_not_the_password_and_verifies_it()
    {
        var hash = _hasher.Hash("Demo@2026!");

        Assert.NotEqual("Demo@2026!", hash);
        Assert.True(_hasher.Verify("Demo@2026!", hash));
    }

    [Fact]
    public void A_wrong_password_does_not_verify()
    {
        var hash = _hasher.Hash("Demo@2026!");

        Assert.False(_hasher.Verify("demo@2026!", hash));
    }

    [Fact]
    public void The_same_password_hashes_differently_each_time_because_of_the_salt()
    {
        Assert.NotEqual(_hasher.Hash("Demo@2026!"), _hasher.Hash("Demo@2026!"));
    }
}

public class JwtTokenServiceTests
{
    private const string Key = "unit-test-key-that-is-at-least-32-characters-long!";
    private const string OtherKey = "a-different-key-that-is-also-32-characters-long!!";

    private static JwtTokenService NewService() => new(new JwtSettings(Key, "test-issuer", "test-audience", 30));

    [Fact]
    public void Token_carries_the_subject_roles_and_permissions()
    {
        var id = Guid.NewGuid();

        var token = NewService().Create(id, "a@demo.local", "A Person",
            new[] { "CaseManager" }, new[] { "ai.decide", "requests.review" });

        var jwt = new JsonWebTokenHandler().ReadJsonWebToken(token.Token);
        Assert.Equal(id.ToString(), jwt.Subject);
        Assert.Contains(jwt.Claims, c => c.Type == "role" && c.Value == "CaseManager");
        Assert.Equal(2, jwt.Claims.Count(c => c.Type == "permission"));
        Assert.True(token.ExpiresAtUtc > DateTime.UtcNow.AddMinutes(25));
    }

    [Fact]
    public async Task Token_is_valid_with_the_signing_key_and_invalid_with_any_other_key()
    {
        var token = NewService().Create(Guid.NewGuid(), "a@demo.local", "A Person",
            new[] { "CaseManager" }, Array.Empty<string>());
        var handler = new JsonWebTokenHandler();

        TokenValidationParameters Parameters(string key) => new()
        {
            ValidIssuer = "test-issuer",
            ValidAudience = "test-audience",
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key))
        };

        Assert.True((await handler.ValidateTokenAsync(token.Token, Parameters(Key))).IsValid);
        Assert.False((await handler.ValidateTokenAsync(token.Token, Parameters(OtherKey))).IsValid);
    }
}
