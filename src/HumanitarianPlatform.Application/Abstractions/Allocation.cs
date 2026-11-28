using HumanitarianPlatform.Domain;

namespace HumanitarianPlatform.Application.Abstractions;

public record StockLevel(Guid InventoryId, Guid OrganisationId, string ResourceTypeName, string Unit, string LocationName,
    string OrganisationName, double Latitude, double Longitude, int Available);

public record ShelterOption(Guid ShelterId, string Name, double Latitude, double Longitude, int Capacity, int Available,
    IReadOnlyList<string> Facilities);

/// <summary>Another approved request that is still waiting for resources.</summary>
public record CompetingRequest(Guid RequestId, RequestCategory Category, int PeopleAffected, UrgencyLevel Urgency,
    int AllocatedQuantity);

public record ExistingAllocation(Guid Id, string Kind, string Description, int Quantity, string Unit, string Status);

/// <summary>Read side for allocation: what stock and shelters exist and what is already promised.</summary>
public interface IAllocationQueries
{
    Task<IReadOnlyList<StockLevel>> GetStockAsync(ResourceCategory category, CancellationToken ct = default);
    Task<IReadOnlyList<ShelterOption>> GetShelterOptionsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<CompetingRequest>> GetCompetingRequestsAsync(Guid excludeRequestId, CancellationToken ct = default);
    Task<IReadOnlyList<ExistingAllocation>> GetExistingAsync(Guid requestId, CancellationToken ct = default);
    Task<int> GetAllocatedQuantityAsync(Guid requestId, CancellationToken ct = default);
}

public record NotificationDto(Guid Id, Guid? RequestId, string Subject, string Body, string Channel, string Status,
    DateTime CreatedAtUtc);

public interface INotificationQueries
{
    Task<IReadOnlyList<NotificationDto>> ListInAppAsync(Guid userId, int take, CancellationToken ct = default);
}
