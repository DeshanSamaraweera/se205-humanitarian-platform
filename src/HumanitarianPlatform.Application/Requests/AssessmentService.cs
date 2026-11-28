using System.Text.Json;
using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Application.Common;
using HumanitarianPlatform.Domain;
using HumanitarianPlatform.Domain.Common;

namespace HumanitarianPlatform.Application.Requests;

/// <summary>
/// Runs in the background when a request has been submitted: flags possible duplicates, asks the AI provider
/// for a category and urgency, stores the result as a recommendation and puts the request in the review queue.
/// Nothing is applied to the request until a person decides.
/// </summary>
public class AssessmentService : IOutboxMessageHandler
{
    private readonly IRepository<AssistanceRequest> _requests;
    private readonly IRepository<AiRecommendation> _recommendations;
    private readonly IRequestQueries _queries;
    private readonly IAiRecommendationProvider _ai;
    private readonly IAuditLogger _audit;
    private readonly IUnitOfWork _uow;

    public AssessmentService(IRepository<AssistanceRequest> requests, IRepository<AiRecommendation> recommendations,
        IRequestQueries queries, IAiRecommendationProvider ai, IAuditLogger audit, IUnitOfWork uow)
    {
        _requests = requests;
        _recommendations = recommendations;
        _queries = queries;
        _ai = ai;
        _audit = audit;
        _uow = uow;
    }

    public string MessageType => OutboxTypes.RequestSubmitted;

    public async Task HandleAsync(string payloadJson, CancellationToken ct = default)
    {
        using var document = JsonDocument.Parse(payloadJson);
        var requestId = document.RootElement.GetProperty("requestId").GetGuid();

        var request = await _requests.GetByIdAsync(requestId, ct);
        // Idempotent: a request that is gone, or already assessed, is left alone.
        if (request is null || request.Status != RequestStatus.Submitted) return;

        var recent = await _queries.GetRecentOpenRequestsAsync(request.Id, DateTime.UtcNow.AddHours(-48), ct);
        var duplicates = DuplicateDetector.Find(request, recent);

        var assessment = await _ai.AssessAsync(new AssessmentInput(request.Id, request.Description, request.Category,
            request.DeclaredUrgency, "en", Array.Empty<NearbyRequest>()), ct);

        // Safety rule for every provider: an assessment may raise the declared urgency but never lower it.
        var urgency = assessment.Urgency < request.DeclaredUrgency ? request.DeclaredUrgency : assessment.Urgency;
        var rationale = assessment.Rationale;
        if (urgency != assessment.Urgency)
            rationale += $" Urgency kept at {urgency} as declared: assessments never lower it.";
        if (duplicates.Count > 0)
            rationale += $" Possible duplicate of {duplicates.Count} earlier request(s).";

        var payload = new AssessmentPayload(assessment.Category, urgency, duplicates);
        await _recommendations.AddAsync(new AiRecommendation(request.Id, RecommendationKind.Priority,
            assessment.Provider, assessment.ModelVersion, payload.ToJson(), rationale, assessment.Confidence,
            assessment.IsFallback), ct);

        request.ChangeStatus(RequestStatus.AwaitingReview, SystemActor.Id, "Assessment ready for review.");

        await _audit.LogAsync("ai.assessment.created", nameof(AssistanceRequest), request.Id.ToString(), new
        {
            provider = assessment.Provider,
            isFallback = assessment.IsFallback,
            confidence = assessment.Confidence,
            duplicates = duplicates.Count
        }, SystemActor.Id, ct);

        await _uow.SaveChangesAsync(ct);
    }
}
