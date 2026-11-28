using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Application.Common;
using HumanitarianPlatform.Application.Notifications;
using HumanitarianPlatform.Domain;
using HumanitarianPlatform.Domain.Common;
using HumanitarianPlatform.Domain.Security;

namespace HumanitarianPlatform.Application.Requests;

/// <summary>
/// A person acts on an assessment: approve, modify, reject or defer. The decision, the change to the request
/// and the audit record are saved together. Critical requests need the extra ai.decide.critical permission.
/// </summary>
public class DecisionService
{
    private readonly IRepository<AiRecommendation> _recommendations;
    private readonly IRepository<AssistanceRequest> _requests;
    private readonly IRepository<HumanDecision> _decisions;
    private readonly IRepository<OutboxMessage> _outbox;
    private readonly IRequestQueries _queries;
    private readonly ICurrentUser _currentUser;
    private readonly IAuditLogger _audit;
    private readonly IUnitOfWork _uow;

    public DecisionService(IRepository<AiRecommendation> recommendations, IRepository<AssistanceRequest> requests,
        IRepository<HumanDecision> decisions, IRepository<OutboxMessage> outbox, IRequestQueries queries, ICurrentUser currentUser, IAuditLogger audit,
        IUnitOfWork uow)
    {
        _recommendations = recommendations;
        _requests = requests;
        _decisions = decisions;
        _outbox = outbox;
        _queries = queries;
        _currentUser = currentUser;
        _audit = audit;
        _uow = uow;
    }

    public async Task<RequestDetailDto> DecideAsync(Guid recommendationId, DecideRecommendationDto dto,
        CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(Permissions.AiDecide))
            throw new UnauthorizedAccessException("You do not have permission to decide on recommendations.");
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException("Sign in to decide on recommendations.");

        ValidateInput(dto);

        var recommendation = await _recommendations.GetByIdAsync(recommendationId, ct)
            ?? throw new KeyNotFoundException("Recommendation not found.");
        var request = await _requests.GetByIdAsync(recommendation.RequestId, ct)
            ?? throw new KeyNotFoundException("Request not found.");

        if (request.Status != RequestStatus.AwaitingReview)
            throw new DomainException($"This request is {request.Status}, so it can no longer be decided.");

        var suggestion = AssessmentPayload.Parse(recommendation.PayloadJson);
        var modifying = dto.Action == DecisionAction.Modified;
        var finalCategory = modifying ? dto.Category ?? suggestion.Category : suggestion.Category;
        var finalUrgency = modifying ? dto.Urgency ?? suggestion.Urgency : suggestion.Urgency;

        var touchesCritical = suggestion.Urgency == UrgencyLevel.Critical
                              || request.DeclaredUrgency == UrgencyLevel.Critical
                              || finalUrgency == UrgencyLevel.Critical;
        if (dto.Action != DecisionAction.Deferred && touchesCritical && !_currentUser.HasPermission(Permissions.AiDecideCritical))
            throw new UnauthorizedAccessException("Critical requests can only be decided by an emergency coordinator.");

        var reason = string.IsNullOrWhiteSpace(dto.Reason) ? null : dto.Reason.Trim();
        string? finalPayload = null;

        switch (dto.Action)
        {
            case DecisionAction.Approved:
            case DecisionAction.Modified:
                if (dto.DuplicateOfRequestId is { } originalId)
                {
                    if (await _requests.GetByIdAsync(originalId, ct) is null)
                        throw new KeyNotFoundException("The original request was not found.");

                    request.MarkDuplicateOf(originalId, userId);
                    finalPayload = new AssessmentPayload(suggestion.Category, suggestion.Urgency,
                        new[] { new DuplicateCandidate(originalId, 1.0) }).ToJson();
                }
                else
                {
                    request.Category = finalCategory;
                    request.SetFinalUrgency(finalUrgency);
                    request.ChangeStatus(RequestStatus.Approved, userId, reason);
                    finalPayload = new AssessmentPayload(finalCategory, finalUrgency, suggestion.Duplicates).ToJson();
                }
                break;

            case DecisionAction.Rejected:
                request.ChangeStatus(RequestStatus.Rejected, userId, reason);
                break;

            case DecisionAction.Deferred:
                break; // stays in the queue; the decision is still recorded
        }

        await _decisions.AddAsync(new HumanDecision(recommendation.Id, dto.Action, userId, finalPayload, reason), ct);

        var notifyEvent = dto.Action switch
        {
            DecisionAction.Rejected => RequestEvents.Rejected,
            DecisionAction.Approved or DecisionAction.Modified =>
                request.Status == RequestStatus.MergedDuplicate ? RequestEvents.Duplicate : RequestEvents.Approved,
            _ => null
        };
        if (notifyEvent is not null) await _outbox.AddAsync(RequestEvents.Notification(request.Id, notifyEvent), ct);

        await _audit.LogAsync("request.decided", nameof(AssistanceRequest), request.Id.ToString(), new
        {
            action = dto.Action.ToString(),
            reason,
            suggestedCategory = suggestion.Category.ToString(),
            suggestedUrgency = suggestion.Urgency.ToString(),
            finalCategory = finalCategory.ToString(),
            finalUrgency = finalUrgency.ToString(),
            status = request.Status.ToString()
        }, userId, ct);

        // One save: if someone else changed the request meanwhile, the row version check fails and nothing is saved.
        await _uow.SaveChangesAsync(ct);

        return (await _queries.GetDetailAsync(request.Id, ct))!;
    }

    private static void ValidateInput(DecideRecommendationDto dto)
    {
        var errors = new Dictionary<string, string[]>();

        if (!Enum.IsDefined(dto.Action))
            errors["action"] = new[] { "Choose Approved, Modified, Rejected or Deferred." };

        var needsReason = dto.Action is DecisionAction.Modified or DecisionAction.Rejected;
        if (needsReason && string.IsNullOrWhiteSpace(dto.Reason))
            errors["reason"] = new[] { "Give a reason when you change or reject a recommendation." };

        if (dto.Action == DecisionAction.Modified && dto.Category is null && dto.Urgency is null && dto.DuplicateOfRequestId is null)
            errors["action"] = new[] { "Say what you changed: the category, the urgency, or which request this duplicates." };

        if (dto.DuplicateOfRequestId is not null && dto.Action != DecisionAction.Modified)
            errors["duplicateOfRequestId"] = new[] { "Use the action Modified to mark a request as a duplicate." };

        if (dto.Category is { } category && !Enum.IsDefined(category))
            errors["category"] = new[] { "That category does not exist." };

        if (dto.Urgency is { } urgency && !Enum.IsDefined(urgency))
            errors["urgency"] = new[] { "That urgency does not exist." };

        if (errors.Count > 0) throw new ValidationFailedException(errors);
    }
}
