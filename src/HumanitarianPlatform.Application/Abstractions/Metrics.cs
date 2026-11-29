using HumanitarianPlatform.Domain;

namespace HumanitarianPlatform.Application.Abstractions;

/// <summary>A request with the time of the first human decision on it (approve, reject or merge), if any.</summary>
public record RequestTiming(Guid Id, RequestStatus Status, UrgencyLevel Urgency, DateTime CreatedAtUtc,
    DateTime? FirstDecisionAtUtc);

/// <summary>The final human decision on one AI recommendation (a deferral is not a decision).</summary>
public record DecisionOutcome(DecisionAction Action);

public record RecommendationCounts(int Total, int Fallback);

public record StockRow(string Name, string Unit, int OnHand, int Reserved, bool BelowReorderLevel);

public record ShelterRow(string Name, int Capacity, int Occupancy);

/// <summary>Read side for the reports: raw figures only. The maths lives in MetricsService, where it can be tested.</summary>
public interface IMetricsQueries
{
    Task<IReadOnlyList<RequestTiming>> GetRequestTimingsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<DecisionOutcome>> GetDecisionOutcomesAsync(CancellationToken ct = default);
    Task<RecommendationCounts> GetRecommendationCountsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<StockRow>> GetStockAsync(CancellationToken ct = default);
    Task<IReadOnlyList<ShelterRow>> GetSheltersAsync(CancellationToken ct = default);
}
