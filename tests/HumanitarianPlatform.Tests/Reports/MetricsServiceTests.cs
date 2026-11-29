using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Application.Reports;
using HumanitarianPlatform.Domain;
using HumanitarianPlatform.Domain.Security;
using HumanitarianPlatform.Tests.Support;

namespace HumanitarianPlatform.Tests.Reports;

internal class FakeMetricsQueries : IMetricsQueries
{
    public List<RequestTiming> Timings { get; } = new();
    public List<DecisionOutcome> Outcomes { get; } = new();
    public RecommendationCounts Counts { get; set; } = new(0, 0);
    public List<StockRow> Stock { get; } = new();
    public List<ShelterRow> Shelters { get; } = new();

    public Task<IReadOnlyList<RequestTiming>> GetRequestTimingsAsync(CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<RequestTiming>>(Timings);

    public Task<IReadOnlyList<DecisionOutcome>> GetDecisionOutcomesAsync(CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<DecisionOutcome>>(Outcomes);

    public Task<RecommendationCounts> GetRecommendationCountsAsync(CancellationToken ct = default)
        => Task.FromResult(Counts);

    public Task<IReadOnlyList<StockRow>> GetStockAsync(CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<StockRow>>(Stock);

    public Task<IReadOnlyList<ShelterRow>> GetSheltersAsync(CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<ShelterRow>>(Shelters);
}

public class MetricsServiceTests
{
    private static readonly DateTime Start = new(2026, 11, 20, 8, 0, 0, DateTimeKind.Utc);

    private static RequestTiming Timing(RequestStatus status, UrgencyLevel urgency = UrgencyLevel.Medium,
        int? decidedAfterMinutes = null)
        => new(Guid.NewGuid(), status, urgency, Start,
            decidedAfterMinutes is null ? null : Start.AddMinutes(decidedAfterMinutes.Value));

    private static MetricsService NewService(FakeMetricsQueries queries, params string[] permissions)
        => new(queries, new FakeCurrentUser(permissions) { UserId = Guid.NewGuid() });

    [Fact]
    public async Task Reports_need_the_reports_permission()
    {
        var service = NewService(new FakeMetricsQueries(), Permissions.RequestsCreate);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetAsync());
    }

    [Fact]
    public async Task Unresolved_cases_leave_out_closed_rejected_and_merged_requests()
    {
        var queries = new FakeMetricsQueries();
        queries.Timings.AddRange(new[]
        {
            Timing(RequestStatus.AwaitingReview, UrgencyLevel.Critical),
            Timing(RequestStatus.Approved),
            Timing(RequestStatus.InProgress, UrgencyLevel.Critical),
            Timing(RequestStatus.Closed, UrgencyLevel.Critical),
            Timing(RequestStatus.Rejected),
            Timing(RequestStatus.MergedDuplicate)
        });

        var metrics = await NewService(queries, Permissions.ReportsView).GetAsync();

        Assert.Equal(6, metrics.Cases.Total);
        Assert.Equal(3, metrics.Cases.Unresolved);
        Assert.Equal(2, metrics.Cases.UnresolvedCritical);
        Assert.Equal(1, metrics.Cases.ByStatus.Single(s => s.Status == RequestStatus.Closed).Count);
    }

    [Fact]
    public void Response_time_is_the_average_and_median_of_decided_requests_only()
    {
        var timings = new[]
        {
            Timing(RequestStatus.Approved, decidedAfterMinutes: 10),
            Timing(RequestStatus.Approved, decidedAfterMinutes: 20),
            Timing(RequestStatus.Rejected, decidedAfterMinutes: 60),
            Timing(RequestStatus.AwaitingReview)
        };

        var response = MetricsService.ResponseTime(timings);

        Assert.Equal(3, response.Measured);
        Assert.Equal(30.0, response.AverageMinutes);
        Assert.Equal(20.0, response.MedianMinutes);
    }

    [Fact]
    public void With_no_decisions_the_response_time_is_unknown_not_zero()
    {
        var response = MetricsService.ResponseTime(new[] { Timing(RequestStatus.AwaitingReview) });

        Assert.Equal(0, response.Measured);
        Assert.Null(response.AverageMinutes);
        Assert.Null(response.MedianMinutes);
    }

    [Fact]
    public void The_override_rate_counts_modified_and_rejected_decisions()
    {
        var outcomes = new[]
        {
            new DecisionOutcome(DecisionAction.Approved), new DecisionOutcome(DecisionAction.Approved),
            new DecisionOutcome(DecisionAction.Modified), new DecisionOutcome(DecisionAction.Rejected)
        };

        var ai = MetricsService.Ai(outcomes, new RecommendationCounts(6, 1));

        Assert.Equal(4, ai.Decided);
        Assert.Equal(50.0, ai.OverrideRatePercent);
        Assert.Equal(6, ai.Recommendations);
        Assert.Equal(1, ai.Fallbacks);
    }

    [Fact]
    public void With_no_decisions_the_override_rate_is_unknown()
    {
        var ai = MetricsService.Ai(Array.Empty<DecisionOutcome>(), new RecommendationCounts(2, 0));

        Assert.Null(ai.OverrideRatePercent);
    }

    [Fact]
    public void Stock_use_adds_locations_of_the_same_resource_and_counts_low_ones()
    {
        var rows = new[]
        {
            new StockRow("Water", "litres", 100, 20, false),
            new StockRow("Water", "litres", 100, 80, true),
            new StockRow("Blankets", "items", 50, 0, false)
        };

        var stock = MetricsService.StockUse(rows);

        Assert.Equal(new[] { "Blankets", "Water" }, stock.Select(s => s.Name).ToArray());
        var water = stock.Single(s => s.Name == "Water");
        Assert.Equal(200, water.OnHand);
        Assert.Equal(100, water.Reserved);
        Assert.Equal(100, water.Available);
        Assert.Equal(50, water.UtilisationPercent);
        Assert.Equal(1, water.LocationsLow);
    }

    [Fact]
    public void Shelter_occupancy_is_total_people_over_total_capacity()
    {
        var shelters = MetricsService.ShelterOccupancy(new[]
        {
            new ShelterRow("North hall", 100, 30),
            new ShelterRow("School", 50, 45)
        });

        Assert.Equal(150, shelters.Capacity);
        Assert.Equal(75, shelters.Occupancy);
        Assert.Equal(50, shelters.OccupancyPercent);
        Assert.Equal(90, shelters.Shelters.Single(s => s.Name == "School").OccupancyPercent);
    }

    [Fact]
    public void An_empty_system_gives_zeros_not_errors()
    {
        var shelters = MetricsService.ShelterOccupancy(Array.Empty<ShelterRow>());

        Assert.Equal(0, shelters.OccupancyPercent);
        Assert.Empty(MetricsService.StockUse(Array.Empty<StockRow>()));
    }
}
