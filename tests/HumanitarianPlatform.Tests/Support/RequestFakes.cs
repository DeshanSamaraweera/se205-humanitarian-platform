using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Application.Requests;
using HumanitarianPlatform.Domain;
using HumanitarianPlatform.Domain.Common;

namespace HumanitarianPlatform.Tests.Support;

public class FakeRequestQueries : IRequestQueries
{
    private readonly InMemoryRepository<AssistanceRequest> _requests;

    public FakeRequestQueries(InMemoryRepository<AssistanceRequest> requests) => _requests = requests;

    public Task<IReadOnlyList<RequestSummaryDto>> ListByRequesterAsync(Guid userId, CancellationToken ct = default)
        => throw new NotSupportedException();

    public Task<IReadOnlyList<StaffRequestDto>> ListByStatusAsync(IReadOnlyCollection<RequestStatus> statuses, int take,
        CancellationToken ct = default)
    {
        IReadOnlyList<StaffRequestDto> rows = _requests.Items
            .Where(r => statuses.Contains(r.Status))
            .Select(r => new StaffRequestDto(r.Id, r.Category, r.FinalUrgency ?? r.DeclaredUrgency, r.Status,
                r.Description, r.PeopleAffected, r.CreatedAtUtc))
            .OrderByDescending(r => (int)r.Urgency)
            .Take(take)
            .ToList();
        return Task.FromResult(rows);
    }

    public Task<IReadOnlyList<ReviewQueueItemDto>> GetReviewQueueAsync(int take, CancellationToken ct = default)
        => throw new NotSupportedException();

    public Task<RequestDetailDto?> GetDetailAsync(Guid requestId, CancellationToken ct = default)
    {
        var r = _requests.Items.FirstOrDefault(x => x.Id == requestId);
        RequestDetailDto? dto = r is null
            ? null
            : new RequestDetailDto(r.Id, r.RequesterUserId, r.Category, r.DeclaredUrgency, r.FinalUrgency, r.Status,
                r.Description, r.PeopleAffected, r.AddressText, r.Latitude, r.Longitude, r.CreatedAtUtc,
                r.History.Select(h => new RequestHistoryDto(h.FromStatus, h.ToStatus, h.CreatedAtUtc, h.ChangedByUserId, h.Note)).ToList(),
                null);
        return Task.FromResult(dto);
    }

    public Task<IReadOnlyList<OpenRequestInfo>> GetRecentOpenRequestsAsync(Guid excludeRequestId, DateTime sinceUtc,
        CancellationToken ct = default)
    {
        IReadOnlyList<OpenRequestInfo> open = _requests.Items
            .Where(r => r.Id != excludeRequestId)
            .Select(r => new OpenRequestInfo(r.Id, r.Category, r.Description, r.Latitude, r.Longitude,
                r.RequesterUserId, r.CreatedAtUtc))
            .ToList();
        return Task.FromResult(open);
    }
}

/// <summary>An AI provider whose answer the test decides.</summary>
public class ScriptedAiProvider : IAiRecommendationProvider
{
    private readonly Func<AssessmentInput, AiAssessment> _answer;

    public ScriptedAiProvider(Func<AssessmentInput, AiAssessment> answer) => _answer = answer;

    public string Name => "scripted";

    public Task<AiAssessment> AssessAsync(AssessmentInput input, CancellationToken ct = default)
        => Task.FromResult(_answer(input));
}

/// <summary>An AI service that is down.</summary>
public class ThrowingAiProvider : IAiRecommendationProvider
{
    public string Name => "broken-ai";

    public Task<AiAssessment> AssessAsync(AssessmentInput input, CancellationToken ct = default)
        => throw new HttpRequestException("The service is down.");
}

/// <summary>Everything the request, assessment and decision services need, wired to in-memory fakes.</summary>
internal class RequestFlowFixture
{
    public InMemoryRepository<AssistanceRequest> Requests { get; } = new();
    public InMemoryRepository<CrisisEvent> Crises { get; } = new();
    public InMemoryRepository<OutboxMessage> Outbox { get; } = new();
    public InMemoryRepository<AiRecommendation> Recommendations { get; } = new();
    public InMemoryRepository<HumanDecision> Decisions { get; } = new();
    public FakeAuditLogger Audit { get; } = new();
    public FakeUnitOfWork Uow { get; } = new();
    public FakeRequestQueries Queries { get; }
    public Guid UserId { get; } = Guid.NewGuid();
    public Guid CrisisId { get; }

    public RequestFlowFixture(bool withActiveCrisis = true)
    {
        Queries = new FakeRequestQueries(Requests);
        var crisis = new CrisisEvent { Name = "Test flood", Type = CrisisType.Flood, Status = CrisisStatus.Active };
        CrisisId = crisis.Id;
        if (withActiveCrisis) Crises.Items.Add(crisis);
    }

    public RequestService NewRequestService(params string[] permissions)
        => NewRequestServiceAs(UserId, permissions);

    public RequestService NewRequestServiceAs(Guid user, params string[] permissions)
        => new(Requests, Crises, Outbox, Queries, Audit, Uow, new FakeCurrentUser(permissions) { UserId = user });

    public AssessmentService NewAssessmentService(IAiRecommendationProvider ai)
        => new(Requests, Recommendations, Queries, ai, Audit, Uow);

    public DecisionService NewDecisionService(params string[] permissions)
        => new(Recommendations, Requests, Decisions, Outbox, Queries, new FakeCurrentUser(permissions) { UserId = UserId }, Audit, Uow);

    public AssistanceRequest AddRequest(RequestCategory category, UrgencyLevel urgency, string description,
        Guid? requesterId = null)
    {
        var request = new AssistanceRequest(CrisisId, requesterId ?? UserId, category, urgency, description, null, null, null);
        Requests.Items.Add(request);
        return request;
    }

    public string PayloadFor(AssistanceRequest request) => $"{{\"requestId\":\"{request.Id}\"}}";

    /// <summary>A request that has been assessed and now waits for a decision.</summary>
    public (AssistanceRequest Request, AiRecommendation Recommendation) AddAssessed(RequestCategory category,
        UrgencyLevel declared, UrgencyLevel suggested)
    {
        var request = AddRequest(category, declared, "An elderly person needs help urgently.");
        request.ChangeStatus(RequestStatus.AwaitingReview, SystemActor.Id, "Assessment ready for review.");

        var payload = new AssessmentPayload(category, suggested, Array.Empty<DuplicateCandidate>());
        var recommendation = new AiRecommendation(request.Id, RecommendationKind.Priority, "test", "v1",
            payload.ToJson(), "because", 0.8m, false);
        Recommendations.Items.Add(recommendation);
        return (request, recommendation);
    }
}
