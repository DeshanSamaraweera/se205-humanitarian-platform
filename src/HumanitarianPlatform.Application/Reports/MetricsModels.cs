using HumanitarianPlatform.Domain;

namespace HumanitarianPlatform.Application.Reports;

public record StatusCountDto(RequestStatus Status, int Count);

/// <summary>Unresolved means not yet Closed, Rejected or merged as a duplicate.</summary>
public record CaseMetricsDto(int Total, int Unresolved, int UnresolvedCritical, IReadOnlyList<StatusCountDto> ByStatus);

/// <summary>Minutes from submission to the first human decision, for requests that have had one.</summary>
public record ResponseTimeDto(int Measured, double? AverageMinutes, double? MedianMinutes);

public record StockUseDto(string Name, string Unit, int OnHand, int Reserved, int Available, double UtilisationPercent,
    int LocationsLow);

public record ShelterLineDto(string Name, int Capacity, int Occupancy, double OccupancyPercent);

public record ShelterOccupancyDto(int Capacity, int Occupancy, double OccupancyPercent,
    IReadOnlyList<ShelterLineDto> Shelters);

/// <summary>
/// The override rate is the share of decided AI recommendations that a person modified or rejected.
/// Approved suggestions and deferrals do not count as overrides.
/// </summary>
public record AiMetricsDto(int Recommendations, int Fallbacks, int Decided, int Approved, int Modified, int Rejected,
    double? OverrideRatePercent);

public record MetricsDto(DateTime GeneratedAtUtc, CaseMetricsDto Cases, ResponseTimeDto Response,
    IReadOnlyList<StockUseDto> Stock, ShelterOccupancyDto Shelters, AiMetricsDto Ai);
