using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Application.Allocation;
using HumanitarianPlatform.Application.Mapping;
using HumanitarianPlatform.Domain;
using HumanitarianPlatform.Domain.Common;
using HumanitarianPlatform.Domain.Security;
using HumanitarianPlatform.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;

namespace HumanitarianPlatform.Tests.Mapping;

internal class FakeMappingProvider : IMappingProvider
{
    public int Calls { get; private set; }
    public bool Fail { get; set; }
    public GeocodeResult? GeocodeAnswer { get; set; } = new(6.9, 79.8, "Colombo");
    public RouteResult? RouteAnswer { get; set; } = new(12.34, 25, true);

    public Task<GeocodeResult?> GeocodeAsync(string address, CancellationToken ct = default)
    {
        Calls++;
        if (Fail) throw new HttpRequestException("down");
        return Task.FromResult(GeocodeAnswer);
    }

    public Task<RouteResult?> RouteAsync(GeoPoint from, GeoPoint to, CancellationToken ct = default)
    {
        Calls++;
        if (Fail) throw new HttpRequestException("down");
        return Task.FromResult(RouteAnswer);
    }
}

internal class FixedMappingService : IMappingService
{
    private readonly RouteResult _route;
    public FixedMappingService(RouteResult route) => _route = route;

    public Task<GeocodeOutcome> GeocodeAsync(string address, CancellationToken ct = default)
        => Task.FromResult(new GeocodeOutcome(null, true));

    public Task<RouteResult> RouteAsync(GeoPoint from, GeoPoint to, CancellationToken ct = default)
        => Task.FromResult(_route);
}

public class MappingServiceTests
{
    private static readonly GeoPoint A = new(6.90, 79.85);
    private static readonly GeoPoint B = new(6.95, 79.90);
    private static readonly GeoPoint C = new(7.00, 79.95);

    private static MappingService NewService(FakeMappingProvider provider)
        => new(provider, new MappingState(), NullLogger<MappingService>.Instance);

    [Fact]
    public async Task A_route_comes_from_the_provider_and_is_remembered()
    {
        var provider = new FakeMappingProvider();
        var service = NewService(provider);

        var first = await service.RouteAsync(A, B);
        var second = await service.RouteAsync(A, B);

        Assert.True(first.IsRoadRoute);
        Assert.Equal(12.34, second.DistanceKm);
        Assert.Equal(1, provider.Calls);
    }

    [Fact]
    public async Task When_the_provider_is_down_a_route_becomes_a_marked_straight_line_estimate()
    {
        var provider = new FakeMappingProvider { Fail = true };

        var route = await NewService(provider).RouteAsync(A, B);

        Assert.False(route.IsRoadRoute);
        Assert.InRange(route.DistanceKm, 6, 9); // about 7.4 km as the crow flies
        Assert.True(route.DurationMinutes > 0);
    }

    [Fact]
    public async Task After_a_failure_the_provider_is_skipped_instead_of_waiting_for_another_timeout()
    {
        var provider = new FakeMappingProvider { Fail = true };
        var service = NewService(provider);

        await service.RouteAsync(A, B);
        await service.RouteAsync(B, C);
        var geocode = await service.GeocodeAsync("Galle Road");

        Assert.Equal(1, provider.Calls);
        Assert.False(geocode.ServiceAvailable);
    }

    [Fact]
    public async Task An_unknown_address_is_not_found_but_the_service_is_still_available()
    {
        var provider = new FakeMappingProvider { GeocodeAnswer = null };
        var service = NewService(provider);

        var first = await service.GeocodeAsync("zzzz nowhere");
        var second = await service.GeocodeAsync("zzzz nowhere again");

        Assert.Null(first.Result);
        Assert.True(first.ServiceAvailable);
        Assert.Equal(2, provider.Calls); // "not found" is not an outage, so there is no cool-down
        Assert.True(second.ServiceAvailable);
    }

    [Fact]
    public async Task A_found_address_is_remembered_whatever_the_capital_letters()
    {
        var provider = new FakeMappingProvider();
        var service = NewService(provider);

        await service.GeocodeAsync("Galle Road, Colombo");
        var again = await service.GeocodeAsync("  galle road, colombo ");

        Assert.Equal("Colombo", again.Result!.DisplayName);
        Assert.Equal(1, provider.Calls);
    }
}

public class AllocationDistanceTests
{
    private static async Task<AllocationPlanDto> PlanWith(RouteResult route)
    {
        var f = new AllocationFixture();
        f.AddStock(ResourceCategory.Vehicle, "Fleet yard", 3, 6.95, 79.90);
        var request = new AssistanceRequest(f.CrisisId, f.UserId, RequestCategory.Transport, UrgencyLevel.High,
            "We need a vehicle to reach the clinic.", 6.90, 79.85, null, 1);
        request.ChangeStatus(RequestStatus.AwaitingReview, SystemActor.Id);
        request.SetFinalUrgency(UrgencyLevel.High);
        request.ChangeStatus(RequestStatus.Approved, f.UserId);
        f.Requests.Items.Add(request);

        return await f.NewAllocationServiceWithMapping(new FixedMappingService(route), Permissions.ResourcesAllocate)
            .GetPlanAsync(request.Id);
    }

    [Fact]
    public async Task The_plan_shows_road_distance_when_the_map_service_answers()
    {
        var plan = await PlanWith(new RouteResult(12.34, 25, true));

        Assert.Equal(12.3, plan.Lines.Single().DistanceKm);
        Assert.Contains("by road", plan.Rationale);
    }

    [Fact]
    public async Task The_plan_says_so_when_distances_are_only_straight_line()
    {
        var plan = await PlanWith(new RouteResult(7.4, 11, false));

        Assert.Equal(7.4, plan.Lines.Single().DistanceKm);
        Assert.Contains("straight-line", plan.Rationale);
    }
}
