using System.Globalization;
using System.Text.Json;
using HumanitarianPlatform.Application.Abstractions;

namespace HumanitarianPlatform.Infrastructure.Mapping;

public record MappingSettings(string GeocodeUrl, string RouteUrl, string UserAgent);

/// <summary>
/// OpenStreetMap services: Nominatim for geocoding and the public OSRM server for driving routes. Only an
/// address the person typed, or two coordinate pairs, is sent. No names or request details leave the system.
/// Timeouts, one retry and the circuit breaker come from the resilience handler it is registered with.
/// Both services are free, shared and rate-limited, so results are cached by MappingService.
/// </summary>
public class OsmMappingProvider : IMappingProvider
{
    private readonly HttpClient _http;
    private readonly MappingSettings _settings;

    public OsmMappingProvider(HttpClient http, MappingSettings settings)
    {
        _http = http;
        _settings = settings;
    }

    public async Task<GeocodeResult?> GeocodeAsync(string address, CancellationToken ct = default)
    {
        var url = $"{_settings.GeocodeUrl.TrimEnd('/')}/search?format=jsonv2&limit=1&q={Uri.EscapeDataString(address)}";
        using var response = await SendAsync(url, ct);
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);

        if (json.RootElement.ValueKind != JsonValueKind.Array || json.RootElement.GetArrayLength() == 0) return null;

        var first = json.RootElement[0];
        if (!double.TryParse(first.GetProperty("lat").GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var lat) ||
            !double.TryParse(first.GetProperty("lon").GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var lon))
            return null;

        var name = first.TryGetProperty("display_name", out var display) ? display.GetString() ?? address : address;
        return new GeocodeResult(lat, lon, name);
    }

    public async Task<RouteResult?> RouteAsync(GeoPoint from, GeoPoint to, CancellationToken ct = default)
    {
        var coordinates = string.Create(CultureInfo.InvariantCulture,
            $"{from.Longitude},{from.Latitude};{to.Longitude},{to.Latitude}");
        var url = $"{_settings.RouteUrl.TrimEnd('/')}/route/v1/driving/{coordinates}?overview=false";

        using var response = await SendAsync(url, ct);
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);

        var root = json.RootElement;
        if (!root.TryGetProperty("routes", out var routes) || routes.ValueKind != JsonValueKind.Array ||
            routes.GetArrayLength() == 0)
            return null;

        var route = routes[0];
        return new RouteResult(route.GetProperty("distance").GetDouble() / 1000.0,
            route.GetProperty("duration").GetDouble() / 60.0, IsRoadRoute: true);
    }

    private async Task<HttpResponseMessage> SendAsync(string url, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.UserAgent.ParseAdd(_settings.UserAgent); // the OpenStreetMap usage policy asks for one
        var response = await _http.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        return response;
    }
}

/// <summary>Used when Mapping:Provider is "None": every call fails, so the straight-line fallback is what you see.</summary>
public class UnavailableMappingProvider : IMappingProvider
{
    public Task<GeocodeResult?> GeocodeAsync(string address, CancellationToken ct = default)
        => throw new InvalidOperationException("The map provider is switched off.");

    public Task<RouteResult?> RouteAsync(GeoPoint from, GeoPoint to, CancellationToken ct = default)
        => throw new InvalidOperationException("The map provider is switched off.");
}
