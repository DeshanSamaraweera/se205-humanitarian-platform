using HumanitarianPlatform.Application.Requests;
using HumanitarianPlatform.Domain;

namespace HumanitarianPlatform.Application.Abstractions;

public record OpenRequestInfo(Guid Id, RequestCategory Category, string Description,
    double? Latitude, double? Longitude, Guid RequesterUserId, DateTime CreatedAtUtc);

/// <summary>Read side for requests: queries that return ready-made DTOs, so services stay free of EF Core.</summary>
public interface IRequestQueries
{
    Task<IReadOnlyList<RequestSummaryDto>> ListByRequesterAsync(Guid userId, CancellationToken ct = default);
    Task<RequestDetailDto?> GetDetailAsync(Guid requestId, CancellationToken ct = default);
    Task<IReadOnlyList<StaffRequestDto>> ListByStatusAsync(IReadOnlyCollection<RequestStatus> statuses, int take,
        CancellationToken ct = default);
    Task<IReadOnlyList<ReviewQueueItemDto>> GetReviewQueueAsync(int take, CancellationToken ct = default);
    Task<IReadOnlyList<OpenRequestInfo>> GetRecentOpenRequestsAsync(Guid excludeRequestId, DateTime sinceUtc,
        CancellationToken ct = default);
}
