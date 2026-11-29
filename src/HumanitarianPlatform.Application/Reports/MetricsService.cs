using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Domain;
using HumanitarianPlatform.Domain.Security;

namespace HumanitarianPlatform.Application.Reports;

/// <summary>The figures behind the reports screen.</summary>
public class MetricsService
{
    private static readonly HashSet<RequestStatus> Resolved = new()
    {
        RequestStatus.Closed, RequestStatus.Rejected, RequestStatus.MergedDuplicate
    };

    private readonly IMetricsQueries _queries;
    private readonly ICurrentUser _currentUser;

    public MetricsService(IMetricsQueries queries, ICurrentUser currentUser)
    {
        _queries = queries;
        _currentUser = currentUser;
    }

    public async Task<MetricsDto> GetAsync(CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(Permissions.ReportsView))
            throw new UnauthorizedAccessException("You do not have permission to view reports.");

        var timings = await _queries.GetRequestTimingsAsync(ct);
        var outcomes = await _queries.GetDecisionOutcomesAsync(ct);
        var counts = await _queries.GetRecommendationCountsAsync(ct);
        var stock = await _queries.GetStockAsync(ct);
        var shelters = await _queries.GetSheltersAsync(ct);

        return new MetricsDto(DateTime.UtcNow, Cases(timings), ResponseTime(timings), StockUse(stock),
            ShelterOccupancy(shelters), Ai(outcomes, counts));
    }

    public static CaseMetricsDto Cases(IReadOnlyList<RequestTiming> timings)
    {
        var unresolved = timings.Where(t => !Resolved.Contains(t.Status)).ToList();
        var byStatus = Enum.GetValues<RequestStatus>()
            .Select(status => new StatusCountDto(status, timings.Count(t => t.Status == status)))
            .ToList();

        return new CaseMetricsDto(timings.Count, unresolved.Count,
            unresolved.Count(t => t.Urgency == UrgencyLevel.Critical), byStatus);
    }

    public static ResponseTimeDto ResponseTime(IReadOnlyList<RequestTiming> timings)
    {
        var minutes = timings
            .Where(t => t.FirstDecisionAtUtc is not null)
            .Select(t => Math.Max(0, (t.FirstDecisionAtUtc!.Value - t.CreatedAtUtc).TotalMinutes))
            .OrderBy(m => m)
            .ToList();

        if (minutes.Count == 0) return new ResponseTimeDto(0, null, null);

        var middle = minutes.Count / 2;
        var median = minutes.Count % 2 == 1 ? minutes[middle] : (minutes[middle - 1] + minutes[middle]) / 2;
        return new ResponseTimeDto(minutes.Count, Math.Round(minutes.Average(), 1), Math.Round(median, 1));
    }

    public static IReadOnlyList<StockUseDto> StockUse(IReadOnlyList<StockRow> rows)
        => rows
            .GroupBy(row => new { row.Name, row.Unit })
            .Select(group =>
            {
                var onHand = group.Sum(row => row.OnHand);
                var reserved = group.Sum(row => row.Reserved);
                return new StockUseDto(group.Key.Name, group.Key.Unit, onHand, reserved, onHand - reserved,
                    Percent(reserved, onHand), group.Count(row => row.BelowReorderLevel));
            })
            .OrderBy(line => line.Name)
            .ToList();

    public static ShelterOccupancyDto ShelterOccupancy(IReadOnlyList<ShelterRow> rows)
    {
        var capacity = rows.Sum(row => row.Capacity);
        var occupancy = rows.Sum(row => row.Occupancy);
        var lines = rows
            .OrderBy(row => row.Name)
            .Select(row => new ShelterLineDto(row.Name, row.Capacity, row.Occupancy, Percent(row.Occupancy, row.Capacity)))
            .ToList();

        return new ShelterOccupancyDto(capacity, occupancy, Percent(occupancy, capacity), lines);
    }

    public static AiMetricsDto Ai(IReadOnlyList<DecisionOutcome> outcomes, RecommendationCounts counts)
    {
        var approved = outcomes.Count(o => o.Action == DecisionAction.Approved);
        var modified = outcomes.Count(o => o.Action == DecisionAction.Modified);
        var rejected = outcomes.Count(o => o.Action == DecisionAction.Rejected);
        var decided = approved + modified + rejected;

        return new AiMetricsDto(counts.Total, counts.Fallback, decided, approved, modified, rejected,
            decided == 0 ? null : Percent(modified + rejected, decided));
    }

    private static double Percent(int part, int whole) => whole <= 0 ? 0 : Math.Round(100.0 * part / whole, 1);
}
