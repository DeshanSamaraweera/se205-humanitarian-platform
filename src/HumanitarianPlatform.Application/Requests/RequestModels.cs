using System.Text.Json;
using System.Text.Json.Serialization;
using HumanitarianPlatform.Domain;

namespace HumanitarianPlatform.Application.Requests;

public record SubmitRequestDto(RequestCategory Category, UrgencyLevel DeclaredUrgency, string Description,
    int PeopleAffected = 1, string? AddressText = null, double? Latitude = null, double? Longitude = null);

public record RequestSummaryDto(Guid Id, RequestCategory Category, UrgencyLevel Urgency, RequestStatus Status,
    string Description, DateTime CreatedAtUtc);

public record RequestHistoryDto(RequestStatus From, RequestStatus To, DateTime AtUtc, Guid? ByUserId, string? Note);

/// <summary>A row in the staff work list: an approved request on its way to being fulfilled.</summary>
public record StaffRequestDto(Guid Id, RequestCategory Category, UrgencyLevel Urgency, RequestStatus Status,
    string Description, int PeopleAffected, DateTime CreatedAtUtc);

public record DuplicateCandidate(Guid RequestId, double Similarity);

public record RecommendationDto(Guid Id, RequestCategory SuggestedCategory, UrgencyLevel SuggestedUrgency,
    decimal Confidence, string Rationale, string Provider, bool IsFallback,
    IReadOnlyList<DuplicateCandidate> Duplicates, bool IsDecided);

public record RequestDetailDto(Guid Id, Guid RequesterUserId, RequestCategory Category, UrgencyLevel DeclaredUrgency,
    UrgencyLevel? FinalUrgency, RequestStatus Status, string Description, int PeopleAffected, string? AddressText,
    double? Latitude, double? Longitude, DateTime CreatedAtUtc,
    IReadOnlyList<RequestHistoryDto> History, RecommendationDto? Recommendation);

public record ReviewQueueItemDto(Guid RequestId, Guid RecommendationId, RequestCategory DeclaredCategory,
    UrgencyLevel DeclaredUrgency, string Description, int PeopleAffected, DateTime CreatedAtUtc,
    RequestCategory SuggestedCategory, UrgencyLevel SuggestedUrgency, decimal Confidence, string Rationale,
    bool IsFallback, int DuplicateCount);

/// <summary>
/// Approved: accept the suggestion. Modified: change category, urgency or mark a duplicate (reason required).
/// Rejected: decline the request, for example spam or out of scope (reason required). Deferred: decide later.
/// </summary>
public record DecideRecommendationDto(DecisionAction Action, string? Reason = null, RequestCategory? Category = null,
    UrgencyLevel? Urgency = null, Guid? DuplicateOfRequestId = null);

/// <summary>What an assessment suggests. Stored as JSON on the AiRecommendation.</summary>
public record AssessmentPayload(RequestCategory Category, UrgencyLevel Urgency, IReadOnlyList<DuplicateCandidate> Duplicates)
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    public static AssessmentPayload Parse(string json) =>
        JsonSerializer.Deserialize<AssessmentPayload>(json, Options)
        ?? throw new InvalidOperationException("The recommendation has no content.");
}
