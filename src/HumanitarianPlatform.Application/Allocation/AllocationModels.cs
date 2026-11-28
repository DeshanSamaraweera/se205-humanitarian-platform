using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Domain;

namespace HumanitarianPlatform.Application.Allocation;

public record ResourceNeed(ResourceCategory Category, string Label, int Quantity, string Unit, string Basis);

public record NeedDto(ResourceCategory ResourceCategory, string Label, int Quantity, int AlreadyAllocated, int Remaining,
    string Unit, string Basis);

public record StockLineDto(Guid InventoryId, string ResourceTypeName, string Unit, string LocationName, int Available,
    int Quantity, double? DistanceKm);

public record ShelterOptionDto(Guid ShelterId, string Name, int Capacity, int Available, IReadOnlyList<string> Facilities,
    double? DistanceKm);

public record ShelterPlanDto(IReadOnlyList<ShelterOptionDto> Options, ShelterOptionDto? Recommended, int PeopleToPlace,
    int Shortfall);

/// <summary>
/// Everything the allocation screen needs: what is needed, what is proposed, what is short, what is already
/// promised, and which actions are allowed now.
/// </summary>
public record AllocationPlanDto(Guid RequestId, RequestStatus Status, string Strategy, NeedDto? Need,
    IReadOnlyList<StockLineDto> Lines, int Shortfall, string Rationale, ShelterPlanDto? Shelter,
    IReadOnlyList<ExistingAllocation> Existing, IReadOnlyList<string> Actions);

public record AllocationLineDto(Guid InventoryId, int Quantity);

/// <summary>Stock lines for most requests; a shelter for requests that need somewhere to stay.</summary>
public record AllocateDto(IReadOnlyList<AllocationLineDto>? Lines = null, Guid? ShelterId = null);

public enum FulfilmentStep { Dispatch, Deliver, Close }

public record AdvanceDto(FulfilmentStep Step);
