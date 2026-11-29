using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Application.Common;
using HumanitarianPlatform.Application.Notifications;
using HumanitarianPlatform.Application.Requests;
using HumanitarianPlatform.Domain;
using HumanitarianPlatform.Domain.Common;
using HumanitarianPlatform.Domain.Security;

namespace HumanitarianPlatform.Application.Allocation;

/// <summary>
/// Turns an approved request into reserved stock or a shelter place, then follows it through dispatch, delivery
/// and closing. Reserving is protected by row versions: if two coordinators take the last units at the same
/// moment, one save wins and the other is told to refresh.
/// </summary>
public class AllocationService
{
    private readonly IRepository<AssistanceRequest> _requests;
    private readonly IRepository<ResourceInventory> _inventories;
    private readonly IRepository<ResourceAllocation> _allocations;
    private readonly IRepository<Shelter> _shelters;
    private readonly IRepository<ShelterAllocation> _shelterAllocations;
    private readonly IRepository<OutboxMessage> _outbox;
    private readonly IAllocationQueries _queries;
    private readonly IAllocationStrategy _strategy;
    private readonly ICurrentUser _currentUser;
    private readonly IAuditLogger _audit;
    private readonly IUnitOfWork _uow;
    private readonly IMappingService? _mapping;

    public AllocationService(IRepository<AssistanceRequest> requests, IRepository<ResourceInventory> inventories,
        IRepository<ResourceAllocation> allocations, IRepository<Shelter> shelters,
        IRepository<ShelterAllocation> shelterAllocations, IRepository<OutboxMessage> outbox,
        IAllocationQueries queries, IAllocationStrategy strategy, ICurrentUser currentUser, IAuditLogger audit,
        IUnitOfWork uow, IMappingService? mapping = null)
    {
        _requests = requests;
        _inventories = inventories;
        _allocations = allocations;
        _shelters = shelters;
        _shelterAllocations = shelterAllocations;
        _outbox = outbox;
        _queries = queries;
        _strategy = strategy;
        _currentUser = currentUser;
        _audit = audit;
        _uow = uow;
        _mapping = mapping;
    }

    public async Task<AllocationPlanDto> GetPlanAsync(Guid requestId, CancellationToken ct = default)
    {
        RequirePermission();
        var request = await _requests.GetByIdAsync(requestId, ct) ?? throw new KeyNotFoundException("Request not found.");
        return await BuildPlanAsync(request, ct);
    }

    public async Task<AllocationPlanDto> AllocateAsync(Guid requestId, AllocateDto dto, CancellationToken ct = default)
    {
        RequirePermission();
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException("Sign in to allocate.");
        var request = await _requests.GetByIdAsync(requestId, ct) ?? throw new KeyNotFoundException("Request not found.");

        if (request.Status != RequestStatus.Approved)
            throw new DomainException($"Only approved requests can be allocated. This one is {request.Status}.");

        object details;
        bool assigned;

        if (request.Category == RequestCategory.Shelter)
        {
            var shelterId = dto.ShelterId ?? throw Invalid("shelterId", "Choose a shelter.");
            var shelter = await _shelters.GetByIdAsync(shelterId, ct) ?? throw new KeyNotFoundException("Shelter not found.");
            if (!shelter.TryAllocate(request.PeopleAffected))
                throw new DomainException($"{shelter.Name} has room for only {shelter.Available} people.");

            await _shelterAllocations.AddAsync(new ShelterAllocation(shelter.Id, request.Id, request.PeopleAffected, userId), ct);
            request.ChangeStatus(RequestStatus.Assigned, userId, $"Placed at {shelter.Name}.");
            assigned = true;
            details = new { kind = "shelter", shelter = shelter.Name, people = request.PeopleAffected };
        }
        else
        {
            var need = NeedsCalculator.For(request.Category, request.PeopleAffected)
                ?? throw new DomainException("There is no stock rule for this kind of request. Arrange the help directly.");
            var lines = dto.Lines ?? Array.Empty<AllocationLineDto>();
            if (lines.Count == 0 || lines.Any(line => line.Quantity < 1))
                throw Invalid("lines", "Choose at least one location and a quantity of 1 or more.");

            var stock = await _queries.GetStockAsync(need.Category, ct);
            var remaining = Math.Max(0, need.Quantity - await _queries.GetAllocatedQuantityAsync(request.Id, ct));
            var requested = lines.Sum(line => line.Quantity);
            if (requested > remaining)
                throw new DomainException($"You chose {requested}, but only {remaining} more are needed.");

            foreach (var line in lines)
            {
                if (stock.All(s => s.InventoryId != line.InventoryId))
                    throw new DomainException("One of the chosen locations does not hold this kind of stock.");

                var inventory = await _inventories.GetByIdAsync(line.InventoryId, ct)
                    ?? throw new KeyNotFoundException("Stock location not found.");
                if (!inventory.TryReserve(line.Quantity))
                    throw new DomainException($"Only {inventory.Available} are left at {inventory.LocationName}. Refresh the proposal.");

                await _allocations.AddAsync(new ResourceAllocation(request.Id, inventory.Id, line.Quantity, userId), ct);
            }

            assigned = requested == remaining;
            if (assigned) request.ChangeStatus(RequestStatus.Assigned, userId, "Resources allocated.");
            details = new { kind = "stock", resource = need.Label, quantity = requested, stillNeeded = remaining - requested };
        }

        if (assigned) await _outbox.AddAsync(RequestEvents.Notification(request.Id, RequestEvents.Assigned), ct);
        await _audit.LogAsync("request.allocated", nameof(AssistanceRequest), request.Id.ToString(), details, userId, ct);
        await _uow.SaveChangesAsync(ct);

        return await BuildPlanAsync(request, ct);
    }

    public async Task<AllocationPlanDto> AdvanceAsync(Guid requestId, FulfilmentStep step, CancellationToken ct = default)
    {
        RequirePermission();
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException("Sign in to continue.");
        var request = await _requests.GetByIdAsync(requestId, ct) ?? throw new KeyNotFoundException("Request not found.");

        switch (step)
        {
            case FulfilmentStep.Dispatch:
                RequireStatus(request, RequestStatus.Assigned, "dispatched");
                foreach (var allocation in await _allocations.ListAsync(a => a.RequestId == request.Id && a.Status == AllocationStatus.Reserved, ct))
                {
                    var inventory = await _inventories.GetByIdAsync(allocation.InventoryId, ct)
                        ?? throw new KeyNotFoundException("Stock location not found.");
                    inventory.ConfirmDispatch(allocation.Quantity);
                    allocation.MarkDispatched();
                }
                request.ChangeStatus(RequestStatus.InProgress, userId, "Dispatched.");
                break;

            case FulfilmentStep.Deliver:
                RequireStatus(request, RequestStatus.InProgress, "marked as delivered");
                foreach (var allocation in await _allocations.ListAsync(a => a.RequestId == request.Id && a.Status == AllocationStatus.Dispatched, ct))
                    allocation.MarkDelivered();
                request.ChangeStatus(RequestStatus.Fulfilled, userId, "Delivered.");
                await _outbox.AddAsync(RequestEvents.Notification(request.Id, RequestEvents.Fulfilled), ct);
                break;

            case FulfilmentStep.Close:
                RequireStatus(request, RequestStatus.Fulfilled, "closed");
                foreach (var placement in await _shelterAllocations.ListAsync(p => p.RequestId == request.Id && p.ReleasedAtUtc == null, ct))
                {
                    var shelter = await _shelters.GetByIdAsync(placement.ShelterId, ct);
                    shelter?.Release(placement.HouseholdSize);
                    placement.MarkReleased();
                }
                request.ChangeStatus(RequestStatus.Closed, userId, "Closed.");
                break;

            default:
                throw new DomainException("Unknown step.");
        }

        await _audit.LogAsync($"request.{step.ToString().ToLowerInvariant()}", nameof(AssistanceRequest),
            request.Id.ToString(), new { status = request.Status.ToString() }, userId, ct);
        await _uow.SaveChangesAsync(ct);

        return await BuildPlanAsync(request, ct);
    }

    private async Task<AllocationPlanDto> BuildPlanAsync(AssistanceRequest request, CancellationToken ct)
    {
        var existing = await _queries.GetExistingAsync(request.Id, ct);

        if (request.Category == RequestCategory.Shelter)
        {
            ShelterPlanDto? shelterPlan = null;
            var message = $"Status: {request.Status}.";
            if (request.Status == RequestStatus.Approved)
            {
                var shelterOptions = await _queries.GetShelterOptionsAsync(ct);
                shelterPlan = ShelterPlacement.Plan(request.PeopleAffected, request.Latitude, request.Longitude,
                    shelterOptions);
                var shelterNote = "";
                (shelterPlan, shelterNote) = await WithRoadDistancesAsync(request, shelterPlan, shelterOptions, ct);
                message = shelterPlan.Recommended is null
                    ? $"No shelter has room for {request.PeopleAffected} people together."
                    : $"Recommended: {shelterPlan.Recommended.Name}, room for {shelterPlan.Recommended.Available}.{shelterNote}";
            }

            var shelterActions = request.Status == RequestStatus.Approved && shelterPlan?.Recommended is not null
                ? new[] { "Allocate" }
                : ActionsFor(request.Status, allocatable: false);
            return new AllocationPlanDto(request.Id, request.Status, "best-fit shelter", null, Array.Empty<StockLineDto>(),
                0, message, shelterPlan, existing, shelterActions);
        }

        var need = NeedsCalculator.For(request.Category, request.PeopleAffected);
        if (need is null)
        {
            return new AllocationPlanDto(request.Id, request.Status, _strategy.Name, null, Array.Empty<StockLineDto>(), 0,
                "There is no stock rule for this kind of request. Arrange the help directly.", null, existing, ActionsFor(request.Status, false));
        }

        var allocated = await _queries.GetAllocatedQuantityAsync(request.Id, ct);
        var remaining = Math.Max(0, need.Quantity - allocated);
        var needDto = new NeedDto(need.Category, need.Label, need.Quantity, allocated, remaining, need.Unit, need.Basis);

        if (request.Status != RequestStatus.Approved || remaining == 0)
        {
            return new AllocationPlanDto(request.Id, request.Status, _strategy.Name, needDto, Array.Empty<StockLineDto>(), 0,
                $"Status: {request.Status}.", null, existing, ActionsFor(request.Status));
        }

        var stock = await _queries.GetStockAsync(need.Category, ct);
        var competing = (await _queries.GetCompetingRequestsAsync(request.Id, ct))
            .Select(other => (Other: other, Need: NeedsCalculator.For(other.Category, other.PeopleAffected)))
            .Where(x => x.Need is not null && x.Need.Category == need.Category)
            .Select(x => new CompetingDemand(x.Other.RequestId, x.Other.Urgency, Math.Max(0, x.Need!.Quantity - x.Other.AllocatedQuantity)))
            .Where(demand => demand.Quantity > 0)
            .ToList();

        var candidates = stock
            .Select(s => new AllocationCandidate(s.InventoryId, s.OrganisationId, s.Available, DistanceTo(request, s.Latitude, s.Longitude) ?? 0))
            .ToList();

        var urgency = request.FinalUrgency ?? request.DeclaredUrgency;
        var proposal = _strategy.Propose(new AllocationContext(request.Id, urgency, remaining, candidates, competing));

        var lines = proposal.Lines
            .Select(line =>
            {
                var s = stock.First(x => x.InventoryId == line.InventoryId);
                return new StockLineDto(s.InventoryId, s.ResourceTypeName, s.Unit, s.LocationName, s.Available, line.Quantity,
                    DistanceTo(request, s.Latitude, s.Longitude));
            })
            .ToList();

        var distanceNote = "";
        if (_mapping is not null && request.Latitude is not null && request.Longitude is not null && lines.Count > 0)
        {
            var from = new GeoPoint(request.Latitude.Value, request.Longitude.Value);
            int road = 0, straight = 0;
            var withRoads = new List<StockLineDto>();
            foreach (var line in lines)
            {
                var s = stock.First(x => x.InventoryId == line.InventoryId);
                var route = await _mapping.RouteAsync(new GeoPoint(s.Latitude, s.Longitude), from, ct);
                if (route.IsRoadRoute) road++; else straight++;
                withRoads.Add(line with { DistanceKm = Math.Round(route.DistanceKm, 1) });
            }

            lines = withRoads;
            distanceNote = DistanceNote(road, straight);
        }

        var actions = lines.Count > 0 ? new[] { "Allocate" } : Array.Empty<string>();
        return new AllocationPlanDto(request.Id, request.Status, _strategy.Name, needDto, lines, proposal.Shortfall,
            proposal.Rationale + distanceNote, null, existing, actions);
    }

    /// <summary>Replaces straight-line distances with road distances where the map service answers.</summary>
    private async Task<(ShelterPlanDto Plan, string Note)> WithRoadDistancesAsync(AssistanceRequest request,
        ShelterPlanDto plan, IReadOnlyList<ShelterOption> sources, CancellationToken ct)
    {
        if (_mapping is null || request.Latitude is null || request.Longitude is null || plan.Options.Count == 0)
            return (plan, "");

        var from = new GeoPoint(request.Latitude.Value, request.Longitude.Value);
        int road = 0, straight = 0;
        var options = new List<ShelterOptionDto>();
        foreach (var option in plan.Options)
        {
            var source = sources.First(x => x.ShelterId == option.ShelterId);
            var route = await _mapping.RouteAsync(new GeoPoint(source.Latitude, source.Longitude), from, ct);
            if (route.IsRoadRoute) road++; else straight++;
            options.Add(option with { DistanceKm = Math.Round(route.DistanceKm, 1) });
        }

        var recommended = plan.Recommended is null ? null : options.First(o => o.ShelterId == plan.Recommended.ShelterId);
        return (plan with { Options = options, Recommended = recommended }, DistanceNote(road, straight));
    }

    private static string DistanceNote(int road, int straight) => (road, straight) switch
    {
        (> 0, 0) => " Distances are by road.",
        (0, > 0) => " Distances are straight-line because the map service could not be reached.",
        (> 0, > 0) => " Some distances are by road and some are straight-line because the map service was unreachable for part of this plan.",
        _ => ""
    };

    private static double? DistanceTo(AssistanceRequest request, double latitude, double longitude)
        => request.Latitude is null || request.Longitude is null
            ? null
            : Math.Round(GeoMath.DistanceKm(request.Latitude.Value, request.Longitude.Value, latitude, longitude), 1);

    private static IReadOnlyList<string> ActionsFor(RequestStatus status, bool allocatable = true) => status switch
    {
        RequestStatus.Approved => allocatable ? new[] { "Allocate" } : Array.Empty<string>(),
        RequestStatus.Assigned => new[] { "Dispatch" },
        RequestStatus.InProgress => new[] { "Deliver" },
        RequestStatus.Fulfilled => new[] { "Close" },
        _ => Array.Empty<string>()
    };

    private void RequirePermission()
    {
        if (!_currentUser.HasPermission(Permissions.ResourcesAllocate))
            throw new UnauthorizedAccessException("You do not have permission to allocate resources.");
    }

    private static void RequireStatus(AssistanceRequest request, RequestStatus expected, string verb)
    {
        if (request.Status != expected)
            throw new DomainException($"This request is {request.Status}, so it cannot be {verb} now.");
    }

    private static ValidationFailedException Invalid(string field, string message)
        => new(new Dictionary<string, string[]> { [field] = new[] { message } });
}
