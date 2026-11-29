using HumanitarianPlatform.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HumanitarianPlatform.Api.Controllers;

/// <summary>
/// Found is false when the address is unknown. ServiceAvailable is false when the map service itself could
/// not be reached, so the screen can say so and offer another way to give a location.
/// </summary>
public record GeocodeResponse(bool Found, bool ServiceAvailable, double? Latitude, double? Longitude, string? DisplayName);

[ApiController]
[Route("api/maps")]
[Authorize]
[EnableRateLimiting("maps")]
public class MapsController : ControllerBase
{
    private readonly IMappingService _maps;

    public MapsController(IMappingService maps) => _maps = maps;

    /// <summary>Turns an address into coordinates through the external map service.</summary>
    [HttpGet("geocode")]
    public async Task<ActionResult<GeocodeResponse>> Geocode([FromQuery] string? q, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(q) || q.Trim().Length < 3 || q.Length > 200)
            return BadRequest(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                ["q"] = new[] { "Enter between 3 and 200 characters." }
            }));

        var outcome = await _maps.GeocodeAsync(q, ct);
        return Ok(new GeocodeResponse(outcome.Result is not null, outcome.ServiceAvailable,
            outcome.Result?.Latitude, outcome.Result?.Longitude, outcome.Result?.DisplayName));
    }

    /// <summary>Road distance and time between two points. Falls back to a straight-line estimate (IsRoadRoute false).</summary>
    [HttpGet("route")]
    public async Task<ActionResult<RouteResult>> Route([FromQuery] double fromLat, [FromQuery] double fromLon,
        [FromQuery] double toLat, [FromQuery] double toLon, CancellationToken ct)
    {
        if (fromLat is < -90 or > 90 || toLat is < -90 or > 90 || fromLon is < -180 or > 180 || toLon is < -180 or > 180)
            return BadRequest(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                ["coordinates"] = new[] { "Latitude must be -90 to 90 and longitude -180 to 180." }
            }));

        return Ok(await _maps.RouteAsync(new GeoPoint(fromLat, fromLon), new GeoPoint(toLat, toLon), ct));
    }
}
