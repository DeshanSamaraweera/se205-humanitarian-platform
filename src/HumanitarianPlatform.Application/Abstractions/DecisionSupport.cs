using HumanitarianPlatform.Domain;

namespace HumanitarianPlatform.Application.Abstractions;

// ---------- AI recommendations (Strategy pattern) ----------

public record NearbyRequest(Guid Id, string Description, RequestCategory Category, double? Latitude, double? Longitude);

public record AssessmentInput(
    Guid RequestId,
    string Description,
    RequestCategory DeclaredCategory,
    UrgencyLevel DeclaredUrgency,
    string Language,
    IReadOnlyList<NearbyRequest> RecentNearby);

public record AiAssessment(
    RequestCategory Category,
    UrgencyLevel Urgency,
    decimal Confidence,
    string Rationale,
    IReadOnlyList<Guid> PossibleDuplicateIds,
    string Provider,
    string ModelVersion,
    bool IsFallback);

/// <summary>
/// Implementations: an external AI service, a rule-based provider, and a resilient decorator that
/// applies timeout/retry to the first and falls back to the second (IsFallback = true).
/// </summary>
public interface IAiRecommendationProvider
{
    string Name { get; }
    Task<AiAssessment> AssessAsync(AssessmentInput input, CancellationToken ct = default);
}

// ---------- Resource allocation (Strategy pattern) ----------

public record AllocationCandidate(Guid InventoryId, Guid OrganisationId, int Available, double DistanceKm);

public record CompetingDemand(Guid RequestId, UrgencyLevel Urgency, int Quantity);

public record AllocationContext(
    Guid RequestId,
    UrgencyLevel Urgency,
    int QuantityNeeded,
    bool CanUsePartnerStock,
    IReadOnlyList<AllocationCandidate> Candidates,
    IReadOnlyList<CompetingDemand> CompetingDemands);

public record AllocationLine(Guid InventoryId, int Quantity);

/// <summary>Shortfall &gt; 0 means the need could not be fully met (shortage scenario).</summary>
public record AllocationProposal(IReadOnlyList<AllocationLine> Lines, int Shortfall, string Rationale);

public interface IAllocationStrategy
{
    string Name { get; }
    AllocationProposal Propose(AllocationContext context);
}
