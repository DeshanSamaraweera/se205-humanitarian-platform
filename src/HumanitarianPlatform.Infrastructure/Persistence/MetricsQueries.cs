using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Domain;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianPlatform.Infrastructure.Persistence;

public class MetricsQueries : IMetricsQueries
{
    // A List, not an array: List.Contains translates to SQL "IN" on every C# version.
    private static readonly List<RequestStatus> DecisionStatuses = new()
    {
        RequestStatus.Approved, RequestStatus.Rejected, RequestStatus.MergedDuplicate
    };

    private readonly AppDbContext _db;

    public MetricsQueries(AppDbContext db) => _db = db;

    public async Task<IReadOnlyList<RequestTiming>> GetRequestTimingsAsync(CancellationToken ct = default)
    {
        var requests = await _db.AssistanceRequests.AsNoTracking()
            .Select(r => new { r.Id, r.Status, r.DeclaredUrgency, r.FinalUrgency, r.CreatedAtUtc })
            .ToListAsync(ct);

        var decisions = await _db.RequestHistories.AsNoTracking()
            .Where(h => DecisionStatuses.Contains(h.ToStatus))
            .Select(h => new { h.RequestId, h.CreatedAtUtc })
            .ToListAsync(ct);

        var firstDecision = decisions
            .GroupBy(d => d.RequestId)
            .ToDictionary(group => group.Key, group => group.Min(d => d.CreatedAtUtc));

        return requests
            .Select(r => new RequestTiming(r.Id, r.Status, r.FinalUrgency ?? r.DeclaredUrgency, r.CreatedAtUtc,
                firstDecision.TryGetValue(r.Id, out var at) ? at : null))
            .ToList();
    }

    /// <summary>The latest decision other than a deferral, one per recommendation.</summary>
    public async Task<IReadOnlyList<DecisionOutcome>> GetDecisionOutcomesAsync(CancellationToken ct = default)
    {
        var decisions = await _db.HumanDecisions.AsNoTracking()
            .Where(d => d.Action != DecisionAction.Deferred)
            .Select(d => new { d.RecommendationId, d.Action, d.DecidedAtUtc })
            .ToListAsync(ct);

        return decisions
            .GroupBy(d => d.RecommendationId)
            .Select(group => new DecisionOutcome(group.OrderByDescending(d => d.DecidedAtUtc).First().Action))
            .ToList();
    }

    public async Task<RecommendationCounts> GetRecommendationCountsAsync(CancellationToken ct = default)
    {
        var total = await _db.AiRecommendations.AsNoTracking().CountAsync(ct);
        var fallback = await _db.AiRecommendations.AsNoTracking().CountAsync(r => r.IsFallback, ct);
        return new RecommendationCounts(total, fallback);
    }

    public async Task<IReadOnlyList<StockRow>> GetStockAsync(CancellationToken ct = default)
    {
        return await (
                from inventory in _db.ResourceInventories.AsNoTracking()
                join type in _db.ResourceTypes.AsNoTracking() on inventory.ResourceTypeId equals type.Id
                select new StockRow(type.Name, type.Unit, inventory.QuantityOnHand, inventory.QuantityReserved,
                    inventory.QuantityOnHand - inventory.QuantityReserved <= inventory.ReorderLevel))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ShelterRow>> GetSheltersAsync(CancellationToken ct = default)
    {
        return await _db.Shelters.AsNoTracking()
            .Where(s => s.IsActive)
            .Select(s => new ShelterRow(s.Name, s.Capacity, s.Occupancy))
            .ToListAsync(ct);
    }
}
