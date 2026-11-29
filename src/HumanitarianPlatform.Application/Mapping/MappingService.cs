using System.Collections.Concurrent;
using System.Globalization;
using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Application.Requests;
using Microsoft.Extensions.Logging;

namespace HumanitarianPlatform.Application.Mapping;

/// <summary>
/// Shared by all requests: remembers answers for a while (the public map services ask for a light touch) and
/// remembers that the provider just failed, so the next calls skip it instead of waiting for another timeout.
/// </summary>
public class MappingState
{
    private readonly ConcurrentDictionary<string, (DateTime ExpiresUtc, object Value)> _cache = new();
    private long _unavailableUntilTicks;

    public bool IsCoolingDown => DateTime.UtcNow.Ticks < Interlocked.Read(ref _unavailableUntilTicks);

    public void MarkFailed(TimeSpan cooldown)
        => Interlocked.Exchange(ref _unavailableUntilTicks, DateTime.UtcNow.Add(cooldown).Ticks);

    public bool TryGet<T>(string key, out T value)
    {
        if (_cache.TryGetValue(key, out var entry) && entry.ExpiresUtc > DateTime.UtcNow && entry.Value is T typed)
        {
            value = typed;
            return true;
        }

        value = default!;
        return false;
    }

    public void Set(string key, object value, TimeSpan lifetime)
    {
        if (_cache.Count > 2000) _cache.Clear(); // a small, simple bound; this is a prototype
        _cache[key] = (DateTime.UtcNow.Add(lifetime), value);
    }
}

/// <summary>
/// Calls the map provider and degrades gracefully. A failed geocode says "service unavailable"; a failed route
/// becomes a straight-line estimate, marked as such. Nothing here throws because a third party is down.
/// </summary>
public class MappingService : IMappingService
{
    private static readonly TimeSpan Cooldown = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan GeocodeLifetime = TimeSpan.FromHours(24);
    private static readonly TimeSpan RouteLifetime = TimeSpan.FromHours(6);
    private const double FallbackSpeedKmh = 40;

    private readonly IMappingProvider _provider;
    private readonly MappingState _state;
    private readonly ILogger<MappingService> _logger;

    public MappingService(IMappingProvider provider, MappingState state, ILogger<MappingService> logger)
    {
        _provider = provider;
        _state = state;
        _logger = logger;
    }

    public async Task<GeocodeOutcome> GeocodeAsync(string address, CancellationToken ct = default)
    {
        var key = "geo:" + address.Trim().ToLowerInvariant();
        if (_state.TryGet<GeocodeResult>(key, out var cached)) return new GeocodeOutcome(cached, true);
        if (_state.IsCoolingDown) return new GeocodeOutcome(null, false);

        try
        {
            var result = await _provider.GeocodeAsync(address.Trim(), ct);
            if (result is not null) _state.Set(key, result, GeocodeLifetime);
            return new GeocodeOutcome(result, true);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            _state.MarkFailed(Cooldown);
            _logger.LogWarning(ex, "The map service could not geocode an address. Skipping it for a minute.");
            return new GeocodeOutcome(null, false);
        }
    }

    public async Task<RouteResult> RouteAsync(GeoPoint from, GeoPoint to, CancellationToken ct = default)
    {
        var key = string.Create(CultureInfo.InvariantCulture,
            $"route:{from.Latitude:F4},{from.Longitude:F4}>{to.Latitude:F4},{to.Longitude:F4}");
        if (_state.TryGet<RouteResult>(key, out var cached)) return cached;
        if (_state.IsCoolingDown) return StraightLine(from, to);

        try
        {
            var route = await _provider.RouteAsync(from, to, ct);
            if (route is null) return StraightLine(from, to); // no road route found: not an outage, so no cooldown

            _state.Set(key, route, RouteLifetime);
            return route;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            _state.MarkFailed(Cooldown);
            _logger.LogWarning(ex, "The map service could not find a route. Using straight-line distances for a minute.");
            return StraightLine(from, to);
        }
    }

    private static RouteResult StraightLine(GeoPoint from, GeoPoint to)
    {
        var km = GeoMath.DistanceKm(from.Latitude, from.Longitude, to.Latitude, to.Longitude);
        return new RouteResult(km, km / FallbackSpeedKmh * 60, IsRoadRoute: false);
    }
}
