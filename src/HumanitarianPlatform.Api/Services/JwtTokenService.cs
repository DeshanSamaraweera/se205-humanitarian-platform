using System.Text;
using HumanitarianPlatform.Application.Abstractions;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace HumanitarianPlatform.Api.Services;

public record JwtSettings(string Key, string Issuer, string Audience, int ExpiryMinutes);

/// <summary>
/// Issues the access token. Roles and permissions travel inside it as claims, so the API can authorise
/// a request without a database call. Tokens are short-lived; there are no refresh tokens yet.
/// </summary>
public class JwtTokenService : IJwtTokenService
{
    private readonly JwtSettings _settings;

    public JwtTokenService(JwtSettings settings) => _settings = settings;

    public AccessToken Create(Guid userId, string email, string fullName,
        IReadOnlyCollection<string> roles, IReadOnlyCollection<string> permissions)
    {
        var expires = DateTime.UtcNow.AddMinutes(_settings.ExpiryMinutes);

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _settings.Issuer,
            Audience = _settings.Audience,
            Expires = expires,
            Claims = new Dictionary<string, object>
            {
                [JwtRegisteredClaimNames.Sub] = userId.ToString(),
                [JwtRegisteredClaimNames.Email] = email,
                [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString(),
                ["name"] = fullName,
                ["role"] = roles.ToArray(),
                ["permission"] = permissions.ToArray()
            },
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_settings.Key)),
                SecurityAlgorithms.HmacSha256)
        };

        return new AccessToken(new JsonWebTokenHandler().CreateToken(descriptor), expires);
    }
}
