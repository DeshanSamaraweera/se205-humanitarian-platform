using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Domain;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianPlatform.Infrastructure.Persistence;

public class AllocationQueries : IAllocationQueries
{
    private readonly AppDbContext _db;

    public AllocationQueries(AppDbContext db) => _db = db;

    /// <summary>Locations that hold this kind of resource and still have some free.</summary>
    public async Task<IReadOnlyList<StockLevel>> GetStockAsync(ResourceCategory category, CancellationToken ct = default)
    {
        return await (
                from inventory in _db.ResourceInventories.AsNoTracking()
                join type in _db.ResourceTypes.AsNoTracking() on inventory.ResourceTypeId equals type.Id
                join organisation in _db.Organisations.AsNoTracking() on inventory.OrganisationId equals organisation.Id
                where type.Category == category && inventory.QuantityOnHand - inventory.QuantityReserved > 0
                select new StockLevel(inventory.Id, organisation.Id, type.Name, type.Unit, inventory.LocationName,
                    organisation.Name, inventory.Latitude, inventory.Longitude,
                    inventory.QuantityOnHand - inventory.QuantityReserved))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ShelterOption>> GetShelterOptionsAsync(CancellationToken ct = default)
    {
        var shelters = await _db.Shelters.AsNoTracking()
            .Where(s => s.IsActive && s.Capacity > s.Occupancy)
            .ToListAsync(ct);

        return shelters
            .Select(s => new ShelterOption(s.Id, s.Name, s.Latitude, s.Longitude, s.Capacity, s.Available, FacilityNames(s.Facilities)))
            .ToList();
    }

    /// <summary>Approved requests that are still waiting for resources, with what they already hold.</summary>
    public async Task<IReadOnlyList<CompetingRequest>> GetCompetingRequestsAsync(Guid excludeRequestId, CancellationToken ct = default)
    {
        var waiting = await _db.AssistanceRequests.AsNoTracking()
            .Where(r => r.Status == RequestStatus.Approved && r.Id != excludeRequestId)
            .Select(r => new { r.Id, r.Category, r.PeopleAffected, r.DeclaredUrgency, r.FinalUrgency })
            .ToListAsync(ct);

        var ids = waiting.Select(r => r.Id).ToList();
        var held = await _db.ResourceAllocations.AsNoTracking()
            .Where(a => ids.Contains(a.RequestId) && a.Status != AllocationStatus.Cancelled)
            .GroupBy(a => a.RequestId)
            .Select(group => new { RequestId = group.Key, Quantity = group.Sum(a => a.Quantity) })
            .ToListAsync(ct);

        return waiting
            .Select(r => new CompetingRequest(r.Id, r.Category, r.PeopleAffected, r.FinalUrgency ?? r.DeclaredUrgency,
                held.Where(h => h.RequestId == r.Id).Sum(h => h.Quantity)))
            .ToList();
    }

    public async Task<IReadOnlyList<ExistingAllocation>> GetExistingAsync(Guid requestId, CancellationToken ct = default)
    {
        var stock = await (
                from allocation in _db.ResourceAllocations.AsNoTracking()
                join inventory in _db.ResourceInventories.AsNoTracking() on allocation.InventoryId equals inventory.Id
                join type in _db.ResourceTypes.AsNoTracking() on inventory.ResourceTypeId equals type.Id
                where allocation.RequestId == requestId
                orderby allocation.CreatedAtUtc
                select new { allocation.Id, type.Name, type.Unit, inventory.LocationName, allocation.Quantity, allocation.Status })
            .ToListAsync(ct);

        var placements = await (
                from placement in _db.ShelterAllocations.AsNoTracking()
                join shelter in _db.Shelters.AsNoTracking() on placement.ShelterId equals shelter.Id
                where placement.RequestId == requestId
                orderby placement.CreatedAtUtc
                select new { placement.Id, shelter.Name, placement.HouseholdSize, placement.ReleasedAtUtc })
            .ToListAsync(ct);

        return stock
            .Select(x => new ExistingAllocation(x.Id, "Stock", $"{x.Name} from {x.LocationName}", x.Quantity, x.Unit, x.Status.ToString()))
            .Concat(placements.Select(x => new ExistingAllocation(x.Id, "Shelter", $"Place at {x.Name}", x.HouseholdSize,
                "people", x.ReleasedAtUtc is null ? "Placed" : "Released")))
            .ToList();
    }

    public async Task<int> GetAllocatedQuantityAsync(Guid requestId, CancellationToken ct = default)
    {
        var total = await _db.ResourceAllocations.AsNoTracking()
            .Where(a => a.RequestId == requestId && a.Status != AllocationStatus.Cancelled)
            .SumAsync(a => (int?)a.Quantity, ct);
        return total ?? 0;
    }

    private static IReadOnlyList<string> FacilityNames(ShelterFacilities facilities)
        => facilities == ShelterFacilities.None
            ? Array.Empty<string>()
            : facilities.ToString().Split(", ", StringSplitOptions.RemoveEmptyEntries);
}
