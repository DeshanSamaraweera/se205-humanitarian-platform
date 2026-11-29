namespace HumanitarianPlatform.Application.Abstractions;

public record GeoPoint(double Latitude, double Longitude);

public record GeocodeResult(double Latitude, double Longitude, string DisplayName);

/// <summary>A route between two points. IsRoadRoute is false when the figure is a straight-line estimate.</summary>
public record RouteResult(double DistanceKm, double DurationMinutes, bool IsRoadRoute);

/// <summary>ServiceAvailable is false when the map service could not be reached, as opposed to "address not found".</summary>
public record GeocodeOutcome(GeocodeResult? Result, bool ServiceAvailable);

/// <summary>
/// Strategy: one external map provider (OpenStreetMap services today). Implementations may throw when the
/// service is down; IMappingService handles that.
/// </summary>
public interface IMappingProvider
{
    Task<GeocodeResult?> GeocodeAsync(string address, CancellationToken ct = default);
    Task<RouteResult?> RouteAsync(GeoPoint from, GeoPoint to, CancellationToken ct = default);
}

/// <summary>What the rest of the application uses. It never throws because a map service is down.</summary>
public interface IMappingService
{
    Task<GeocodeOutcome> GeocodeAsync(string address, CancellationToken ct = default);
    Task<RouteResult> RouteAsync(GeoPoint from, GeoPoint to, CancellationToken ct = default);
}
