using System.Security.Claims;
using HumanitarianPlatform.Application.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HumanitarianPlatform.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly AuthService _auth;

    public AuthController(AuthService auth) => _auth = auth;

    /// <summary>Exchanges email and password for a JWT. Limited to a few attempts per minute per address.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request, CancellationToken ct)
        => Ok(await _auth.LoginAsync(request, ct));

    /// <summary>Creates an affected-person account. Other roles are granted by an administrator only.</summary>
    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<UserProfile>> Register(RegisterRequest request, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, await _auth.RegisterAsync(request, ct));

    /// <summary>Who am I? Read from the token, so no database call is needed.</summary>
    [HttpGet("me")]
    [Authorize]
    public ActionResult<UserProfile> Me()
    {
        var id = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Ok(new UserProfile(
            Guid.Parse(id!),
            User.FindFirstValue("email") ?? "",
            User.FindFirstValue("name") ?? "",
            User.FindAll("role").Select(c => c.Value).OrderBy(v => v).ToList(),
            User.FindAll("permission").Select(c => c.Value).OrderBy(v => v).ToList()));
    }
}
