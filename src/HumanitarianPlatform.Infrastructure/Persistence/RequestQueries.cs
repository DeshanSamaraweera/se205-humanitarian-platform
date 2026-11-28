using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Application.Requests;
using HumanitarianPlatform.Domain;
using HumanitarianPlatform.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianPlatform.Infrastructure.Persistence;

public class RequestQueries : IRequestQueries
{
    // A List, not an array: List.Contains translates to SQL "IN" on every C# version.
    private static readonly List<RequestStatus> OpenStatuses = new()
    {
        RequestStatus.Submitted, RequestStatus.AwaitingReview, RequestStatus.Approved,
        RequestStatus.Assigned, RequestStatus.InProgress
    };

    private readonly AppDbContext _db;

    public RequestQueries(AppDbContext db) => _db = db;

    public async Task<IReadOnlyList<RequestSummaryDto>> ListByRequesterAsync(Guid userId, CancellationToken ct = default)
    {
        var rows = await _db.AssistanceRequests.AsNoTracking()
            .Where(r => r.RequesterUserId == userId)
            .OrderByDescending(r => r.CreatedAtUtc)
            .Select(r => new { r.Id, r.Category, r.DeclaredUrgency, r.FinalUrgency, r.Status, r.Description, r.CreatedAtUtc })
            .ToListAsync(ct);

        return rows
            .Select(r => new RequestSummaryDto(r.Id, r.Category, r.FinalUrgency ?? r.DeclaredUrgency, r.Status,
                r.Description, r.CreatedAtUtc))
            .ToList();
    }

    public async Task<IReadOnlyList<StaffRequestDto>> ListByStatusAsync(IReadOnlyCollection<RequestStatus> statuses,
        int take, CancellationToken ct = default)
    {
        var wanted = statuses.ToList(); // List.Contains translates to SQL "IN"
        var rows = await _db.AssistanceRequests.AsNoTracking()
            .Where(r => wanted.Contains(r.Status))
            .Select(r => new { r.Id, r.Category, r.DeclaredUrgency, r.FinalUrgency, r.Status, r.Description,
                r.PeopleAffected, r.CreatedAtUtc })
            .ToListAsync(ct);

        return rows
            .Select(r => new StaffRequestDto(r.Id, r.Category, r.FinalUrgency ?? r.DeclaredUrgency, r.Status,
                r.Description, r.PeopleAffected, r.CreatedAtUtc))
            .OrderByDescending(r => (int)r.Urgency)
            .ThenBy(r => r.CreatedAtUtc)
            .Take(take)
            .ToList();
    }

    public async Task<RequestDetailDto?> GetDetailAsync(Guid requestId, CancellationToken ct = default)
    {
        var request = await _db.AssistanceRequests.AsNoTracking()
            .Include(r => r.History)
            .FirstOrDefaultAsync(r => r.Id == requestId, ct);
        if (request is null) return null;

        var recommendation = await _db.AiRecommendations.AsNoTracking()
            .Include(r => r.Decisions)
            .Where(r => r.RequestId == requestId)
            .OrderByDescending(r => r.CreatedAtUtc)
            .FirstOrDefaultAsync(ct);

        var history = request.History
            .OrderBy(h => h.CreatedAtUtc)
            .Select(h => new RequestHistoryDto(h.FromStatus, h.ToStatus, h.CreatedAtUtc,
                h.ChangedByUserId == SystemActor.Id ? null : h.ChangedByUserId, h.Note))
            .ToList();

        return new RequestDetailDto(request.Id, request.RequesterUserId, request.Category, request.DeclaredUrgency,
            request.FinalUrgency, request.Status, request.Description, request.PeopleAffected, request.AddressText,
            request.Latitude, request.Longitude, request.CreatedAtUtc, history,
            recommendation is null ? null : ToDto(recommendation));
    }

    /// <summary>Requests waiting for a decision, most urgent first (a declared urgency is never sunk by the assessment).</summary>
    public async Task<IReadOnlyList<ReviewQueueItemDto>> GetReviewQueueAsync(int take, CancellationToken ct = default)
    {
        var rows = await (
                from recommendation in _db.AiRecommendations.AsNoTracking()
                join request in _db.AssistanceRequests.AsNoTracking() on recommendation.RequestId equals request.Id
                where request.Status == RequestStatus.AwaitingReview
                select new { Recommendation = recommendation, Request = request })
            .ToListAsync(ct);

        return rows
            .GroupBy(row => row.Request.Id)
            .Select(group => group.OrderByDescending(row => row.Recommendation.CreatedAtUtc).First())
            .Select(row =>
            {
                var payload = AssessmentPayload.Parse(row.Recommendation.PayloadJson);
                return new ReviewQueueItemDto(row.Request.Id, row.Recommendation.Id, row.Request.Category,
                    row.Request.DeclaredUrgency, row.Request.Description, row.Request.PeopleAffected,
                    row.Request.CreatedAtUtc, payload.Category, payload.Urgency, row.Recommendation.Confidence,
                    row.Recommendation.Rationale, row.Recommendation.IsFallback, payload.Duplicates.Count);
            })
            .OrderByDescending(item => (int)(item.SuggestedUrgency > item.DeclaredUrgency ? item.SuggestedUrgency : item.DeclaredUrgency))
            .ThenBy(item => item.CreatedAtUtc)
            .Take(take)
            .ToList();
    }

    public async Task<IReadOnlyList<OpenRequestInfo>> GetRecentOpenRequestsAsync(Guid excludeRequestId, DateTime sinceUtc,
        CancellationToken ct = default)
    {
        return await _db.AssistanceRequests.AsNoTracking()
            .Where(r => r.Id != excludeRequestId && r.CreatedAtUtc >= sinceUtc && OpenStatuses.Contains(r.Status))
            .Select(r => new OpenRequestInfo(r.Id, r.Category, r.Description, r.Latitude, r.Longitude,
                r.RequesterUserId, r.CreatedAtUtc))
            .ToListAsync(ct);
    }

    private static RecommendationDto ToDto(AiRecommendation recommendation)
    {
        var payload = AssessmentPayload.Parse(recommendation.PayloadJson);
        return new RecommendationDto(recommendation.Id, payload.Category, payload.Urgency, recommendation.Confidence,
            recommendation.Rationale, recommendation.Provider, recommendation.IsFallback, payload.Duplicates,
            recommendation.IsDecided);
    }
}
