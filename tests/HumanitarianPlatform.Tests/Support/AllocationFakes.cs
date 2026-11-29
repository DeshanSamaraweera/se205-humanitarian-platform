using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Application.Allocation;
using HumanitarianPlatform.Domain;
using HumanitarianPlatform.Domain.Common;

namespace HumanitarianPlatform.Tests.Support;

/// <summary>Stock, shelters and allocations held in memory, with the same read side the database version offers.</summary>
internal class FakeAllocationQueries : IAllocationQueries
{
    private readonly AllocationFixture _f;

    public FakeAllocationQueries(AllocationFixture f) => _f = f;

    public Task<IReadOnlyList<StockLevel>> GetStockAsync(ResourceCategory category, CancellationToken ct = default)
    {
        IReadOnlyList<StockLevel> stock = _f.Stock
            .Where(s => s.Category == category && s.Inventory.Available > 0)
            .Select(s => new StockLevel(s.Inventory.Id, s.Inventory.OrganisationId, s.Category.ToString(), "unit",
                s.Inventory.LocationName, "Test organisation", s.Lat, s.Lng, s.Inventory.Available))
            .ToList();
        return Task.FromResult(stock);
    }

    public Task<IReadOnlyList<ShelterOption>> GetShelterOptionsAsync(CancellationToken ct = default)
    {
        IReadOnlyList<ShelterOption> options = _f.Shelters.Items
            .Where(s => s.IsActive && s.Available > 0)
            .Select(s => new ShelterOption(s.Id, s.Name, s.Latitude, s.Longitude, s.Capacity, s.Available, new[] { "Water" }))
            .ToList();
        return Task.FromResult(options);
    }

    public Task<IReadOnlyList<CompetingRequest>> GetCompetingRequestsAsync(Guid excludeRequestId, CancellationToken ct = default)
    {
        IReadOnlyList<CompetingRequest> waiting = _f.Requests.Items
            .Where(r => r.Status == RequestStatus.Approved && r.Id != excludeRequestId)
            .Select(r => new CompetingRequest(r.Id, r.Category, r.PeopleAffected, r.FinalUrgency ?? r.DeclaredUrgency, Held(r.Id)))
            .ToList();
        return Task.FromResult(waiting);
    }

    public Task<IReadOnlyList<ExistingAllocation>> GetExistingAsync(Guid requestId, CancellationToken ct = default)
    {
        IReadOnlyList<ExistingAllocation> existing = _f.Allocations.Items
            .Where(a => a.RequestId == requestId)
            .Select(a => new ExistingAllocation(a.Id, "Stock", "Stock", a.Quantity, "unit", a.Status.ToString()))
            .Concat(_f.Placements.Items
                .Where(p => p.RequestId == requestId)
                .Select(p => new ExistingAllocation(p.Id, "Shelter", "Shelter place", p.HouseholdSize, "people",
                    p.ReleasedAtUtc is null ? "Placed" : "Released")))
            .ToList();
        return Task.FromResult(existing);
    }

    public Task<int> GetAllocatedQuantityAsync(Guid requestId, CancellationToken ct = default) => Task.FromResult(Held(requestId));

    private int Held(Guid requestId)
        => _f.Allocations.Items.Where(a => a.RequestId == requestId && a.Status != AllocationStatus.Cancelled).Sum(a => a.Quantity);
}

internal class AllocationFixture : RequestFlowFixture
{
    public InMemoryRepository<ResourceInventory> Inventories { get; } = new();
    public InMemoryRepository<ResourceAllocation> Allocations { get; } = new();
    public InMemoryRepository<Shelter> Shelters { get; } = new();
    public InMemoryRepository<ShelterAllocation> Placements { get; } = new();
    public List<(ResourceInventory Inventory, ResourceCategory Category, double Lat, double Lng)> Stock { get; } = new();
    public FakeAllocationQueries AllocationQueries { get; }

    public AllocationFixture()
    {
        AllocationQueries = new FakeAllocationQueries(this);
    }

    public ResourceInventory AddStock(ResourceCategory category, string location, int onHand, double lat = 0, double lng = 0)
    {
        var inventory = new ResourceInventory(Guid.NewGuid(), Guid.NewGuid(), location, lat, lng, onHand, 0);
        Inventories.Items.Add(inventory);
        Stock.Add((inventory, category, lat, lng));
        return inventory;
    }

    public Shelter AddShelter(string name, int capacity)
    {
        var shelter = new Shelter(Guid.NewGuid(), name, capacity, 0, 0, ShelterFacilities.Water);
        Shelters.Items.Add(shelter);
        return shelter;
    }

    /// <summary>A request that has been reviewed and approved, ready to be allocated.</summary>
    public AssistanceRequest AddApproved(RequestCategory category, UrgencyLevel urgency, int people)
    {
        var request = new AssistanceRequest(CrisisId, UserId, category, urgency, "Someone needs help urgently.", null, null, null, people);
        request.ChangeStatus(RequestStatus.AwaitingReview, SystemActor.Id);
        request.SetFinalUrgency(urgency);
        request.ChangeStatus(RequestStatus.Approved, UserId);
        Requests.Items.Add(request);
        return request;
    }

    public AllocationService NewAllocationService(params string[] permissions)
        => NewAllocationServiceWith(new MultiConstraintAllocationStrategy(), permissions);

    public AllocationService NewAllocationServiceWithMapping(IMappingService mapping, params string[] permissions)
        => new(Requests, Inventories, Allocations, Shelters, Placements, Outbox, AllocationQueries,
            new MultiConstraintAllocationStrategy(), new FakeCurrentUser(permissions) { UserId = UserId }, Audit, Uow,
            mapping);

    public AllocationService NewAllocationServiceWith(IAllocationStrategy strategy, params string[] permissions)
        => new(Requests, Inventories, Allocations, Shelters, Placements, Outbox, AllocationQueries, strategy,
            new FakeCurrentUser(permissions) { UserId = UserId }, Audit, Uow);
}

internal class FakeChannel : INotificationChannel
{
    public FakeChannel(NotificationChannel channel) => Channel = channel;

    public NotificationChannel Channel { get; }
    public bool IsAvailable { get; set; } = true;
    public bool Fail { get; set; }
    public List<string> Recipients { get; } = new();

    public Task SendAsync(string recipient, string subject, string body, CancellationToken ct = default)
    {
        if (Fail) throw new InvalidOperationException("The mail server is down.");
        Recipients.Add(recipient);
        return Task.CompletedTask;
    }
}

internal class FakeChannelFactory : INotificationChannelFactory
{
    private readonly IReadOnlyList<FakeChannel> _channels;

    public FakeChannelFactory(params FakeChannel[] channels) => _channels = channels;

    public INotificationChannel Create(NotificationChannel channel) => _channels.First(c => c.Channel == channel);
}
