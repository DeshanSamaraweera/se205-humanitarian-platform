using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Application.Requests;

namespace HumanitarianPlatform.Application.Allocation;

/// <summary>A household is placed together: the nearest shelter that has room for everyone.</summary>
public static class ShelterPlacement
{
    public static ShelterPlanDto Plan(int people, double? latitude, double? longitude, IEnumerable<ShelterOption> options)
    {
        var ranked = options
            .Select(option => new ShelterOptionDto(option.ShelterId, option.Name, option.Capacity, option.Available,
                option.Facilities,
                latitude is null || longitude is null
                    ? null
                    : Math.Round(GeoMath.DistanceKm(latitude.Value, longitude.Value, option.Latitude, option.Longitude), 1)))
            .OrderBy(option => option.Available >= people ? 0 : 1)
            .ThenBy(option => option.DistanceKm ?? 0)
            .ThenByDescending(option => option.Available)
            .ToList();

        var recommended = ranked.FirstOrDefault(option => option.Available >= people);
        return new ShelterPlanDto(ranked, recommended, people, recommended is null ? people : 0);
    }
}
