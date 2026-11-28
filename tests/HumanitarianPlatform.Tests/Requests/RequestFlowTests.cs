using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Application.Ai;
using HumanitarianPlatform.Application.Common;
using HumanitarianPlatform.Application.Requests;
using HumanitarianPlatform.Domain;
using HumanitarianPlatform.Domain.Common;
using HumanitarianPlatform.Domain.Security;
using HumanitarianPlatform.Tests.Support;

namespace HumanitarianPlatform.Tests.Requests;

public class RequestServiceTests
{
    private static SubmitRequestDto ValidRequest()
        => new(RequestCategory.Food, UrgencyLevel.High, "Four people have had no food since yesterday.", 4);

    [Fact]
    public async Task Submitting_saves_the_request_an_outbox_message_and_an_audit_record_together()
    {
        var f = new RequestFlowFixture();

        var result = await f.NewRequestService(Permissions.RequestsCreate).SubmitAsync(ValidRequest());

        var request = Assert.Single(f.Requests.Items);
        Assert.Equal(RequestStatus.Submitted, request.Status);
        Assert.Equal(f.CrisisId, request.CrisisEventId);
        Assert.Equal(4, request.PeopleAffected);
        Assert.Equal(request.Id, result.Id);

        var message = Assert.Single(f.Outbox.Items);
        Assert.Equal(OutboxTypes.RequestSubmitted, message.Type);
        Assert.Contains(request.Id.ToString(), message.PayloadJson);

        Assert.Equal("request.submitted", Assert.Single(f.Audit.Events).Action);
        Assert.Equal(1, f.Uow.SaveCount);
    }

    [Fact]
    public async Task A_too_short_description_and_zero_people_are_rejected_with_field_errors()
    {
        var f = new RequestFlowFixture();

        var ex = await Assert.ThrowsAsync<ValidationFailedException>(() =>
            f.NewRequestService().SubmitAsync(new SubmitRequestDto(RequestCategory.Food, UrgencyLevel.Low, "Help", 0)));

        Assert.True(ex.Errors.ContainsKey("description"));
        Assert.True(ex.Errors.ContainsKey("peopleAffected"));
        Assert.Empty(f.Requests.Items);
    }

    [Fact]
    public async Task Without_an_active_crisis_a_request_cannot_be_submitted()
    {
        var f = new RequestFlowFixture(withActiveCrisis: false);

        await Assert.ThrowsAsync<DomainException>(() => f.NewRequestService().SubmitAsync(ValidRequest()));
    }

    [Fact]
    public async Task The_owner_and_a_reviewer_can_read_a_request_but_other_people_get_not_found()
    {
        var f = new RequestFlowFixture();
        var request = f.AddRequest(RequestCategory.Food, UrgencyLevel.Low, "Four people need food.");
        var stranger = Guid.NewGuid();

        Assert.Equal(request.Id, (await f.NewRequestService().GetAsync(request.Id)).Id);
        Assert.Equal(request.Id, (await f.NewRequestServiceAs(stranger, Permissions.RequestsReview).GetAsync(request.Id)).Id);
        await Assert.ThrowsAsync<KeyNotFoundException>(() => f.NewRequestServiceAs(stranger).GetAsync(request.Id));
    }

    [Fact]
    public async Task The_person_who_asked_does_not_see_internal_notes_but_a_reviewer_does()
    {
        var f = new RequestFlowFixture();
        var request = f.AddRequest(RequestCategory.Food, UrgencyLevel.Low, "Four people need food.");
        request.ChangeStatus(RequestStatus.AwaitingReview, SystemActor.Id, "Internal note");

        var ownerView = await f.NewRequestService().GetAsync(request.Id);
        var reviewerView = await f.NewRequestServiceAs(Guid.NewGuid(), Permissions.RequestsReview).GetAsync(request.Id);

        Assert.All(ownerView.History, entry => Assert.Null(entry.Note));
        Assert.Contains(reviewerView.History, entry => entry.Note == "Internal note");
    }

    [Fact]
    public async Task The_review_queue_needs_the_review_permission()
    {
        var f = new RequestFlowFixture();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            f.NewRequestService(Permissions.RequestsCreate).GetReviewQueueAsync(10));
    }
}

public class AssessmentServiceTests
{
    [Fact]
    public async Task Assessment_stores_a_recommendation_and_puts_the_request_in_review()
    {
        var f = new RequestFlowFixture();
        var request = f.AddRequest(RequestCategory.Medicine, UrgencyLevel.Medium, "My grandfather needs insulin and we ran out yesterday.");

        await f.NewAssessmentService(new RuleBasedAiProvider()).HandleAsync(f.PayloadFor(request));

        Assert.Equal(RequestStatus.AwaitingReview, request.Status);
        var recommendation = Assert.Single(f.Recommendations.Items);
        Assert.False(recommendation.IsFallback);
        Assert.Equal(UrgencyLevel.High, AssessmentPayload.Parse(recommendation.PayloadJson).Urgency);
        Assert.Equal("ai.assessment.created", Assert.Single(f.Audit.Events).Action);
        Assert.Equal(1, f.Uow.SaveCount);
    }

    [Fact]
    public async Task Handling_the_same_message_twice_assesses_the_request_only_once()
    {
        var f = new RequestFlowFixture();
        var request = f.AddRequest(RequestCategory.Food, UrgencyLevel.Medium, "Four people have had no food since yesterday.");
        var service = f.NewAssessmentService(new RuleBasedAiProvider());

        await service.HandleAsync(f.PayloadFor(request));
        await service.HandleAsync(f.PayloadFor(request));

        Assert.Single(f.Recommendations.Items);
        Assert.Equal(1, f.Uow.SaveCount);
    }

    [Fact]
    public async Task An_assessment_never_lowers_the_urgency_the_person_declared()
    {
        var f = new RequestFlowFixture();
        var request = f.AddRequest(RequestCategory.Food, UrgencyLevel.Critical, "Somebody is very hungry.");
        var lowAi = new ScriptedAiProvider(_ => new AiAssessment(RequestCategory.Food, UrgencyLevel.Low, 0.9m,
            "Not urgent.", Array.Empty<Guid>(), "scripted", "v1", false));

        await f.NewAssessmentService(lowAi).HandleAsync(f.PayloadFor(request));

        var recommendation = Assert.Single(f.Recommendations.Items);
        Assert.Equal(UrgencyLevel.Critical, AssessmentPayload.Parse(recommendation.PayloadJson).Urgency);
        Assert.Contains("never lower", recommendation.Rationale);
    }

    [Fact]
    public async Task A_request_that_looks_like_an_earlier_one_is_flagged_not_merged()
    {
        var f = new RequestFlowFixture();
        var first = f.AddRequest(RequestCategory.Medicine, UrgencyLevel.Medium, "My grandfather needs insulin. We ran out yesterday and cannot reach the pharmacy.");
        var second = f.AddRequest(RequestCategory.Medicine, UrgencyLevel.Medium, "Grandfather has no insulin, we ran out yesterday and the pharmacy is unreachable.");

        await f.NewAssessmentService(new RuleBasedAiProvider()).HandleAsync(f.PayloadFor(second));

        var payload = AssessmentPayload.Parse(Assert.Single(f.Recommendations.Items).PayloadJson);
        Assert.Equal(first.Id, Assert.Single(payload.Duplicates).RequestId);
        Assert.Equal(RequestStatus.AwaitingReview, second.Status);
        Assert.Null(second.DuplicateOfRequestId);
    }
}

public class DecisionServiceTests
{
    private static readonly string[] CaseManager = { Permissions.AiDecide };
    private static readonly string[] Coordinator = { Permissions.AiDecide, Permissions.AiDecideCritical };

    [Fact]
    public async Task Approving_applies_the_suggestion_and_records_the_decision()
    {
        var f = new RequestFlowFixture();
        var (request, recommendation) = f.AddAssessed(RequestCategory.Medicine, UrgencyLevel.Medium, UrgencyLevel.High);

        await f.NewDecisionService(CaseManager).DecideAsync(recommendation.Id, new DecideRecommendationDto(DecisionAction.Approved));

        Assert.Equal(RequestStatus.Approved, request.Status);
        Assert.Equal(UrgencyLevel.High, request.FinalUrgency);
        Assert.Equal(DecisionAction.Approved, Assert.Single(f.Decisions.Items).Action);
        Assert.Equal("request.decided", Assert.Single(f.Audit.Events).Action);
        Assert.Equal(1, f.Uow.SaveCount);
    }

    [Fact]
    public async Task Modifying_changes_the_urgency_and_keeps_the_reason()
    {
        var f = new RequestFlowFixture();
        var (request, recommendation) = f.AddAssessed(RequestCategory.Medicine, UrgencyLevel.Medium, UrgencyLevel.Medium);

        await f.NewDecisionService(CaseManager).DecideAsync(recommendation.Id,
            new DecideRecommendationDto(DecisionAction.Modified, "Child is diabetic", Urgency: UrgencyLevel.High));

        Assert.Equal(RequestStatus.Approved, request.Status);
        Assert.Equal(UrgencyLevel.High, request.FinalUrgency);
        Assert.Equal("Child is diabetic", Assert.Single(f.Decisions.Items).Reason);
    }

    [Fact]
    public async Task Modifying_or_rejecting_without_a_reason_is_refused_and_nothing_changes()
    {
        var f = new RequestFlowFixture();
        var (request, recommendation) = f.AddAssessed(RequestCategory.Medicine, UrgencyLevel.Medium, UrgencyLevel.Medium);
        var service = f.NewDecisionService(CaseManager);

        var ex = await Assert.ThrowsAsync<ValidationFailedException>(() =>
            service.DecideAsync(recommendation.Id, new DecideRecommendationDto(DecisionAction.Rejected)));

        Assert.True(ex.Errors.ContainsKey("reason"));
        Assert.Equal(RequestStatus.AwaitingReview, request.Status);
        Assert.Empty(f.Decisions.Items);
    }

    [Fact]
    public async Task Rejecting_with_a_reason_declines_the_request()
    {
        var f = new RequestFlowFixture();
        var (request, recommendation) = f.AddAssessed(RequestCategory.Food, UrgencyLevel.Low, UrgencyLevel.Low);

        await f.NewDecisionService(CaseManager).DecideAsync(recommendation.Id,
            new DecideRecommendationDto(DecisionAction.Rejected, "Test message, not a real request"));

        Assert.Equal(RequestStatus.Rejected, request.Status);
    }

    [Fact]
    public async Task Deferring_keeps_the_request_in_the_queue_but_records_the_decision()
    {
        var f = new RequestFlowFixture();
        var (request, recommendation) = f.AddAssessed(RequestCategory.Food, UrgencyLevel.Low, UrgencyLevel.Low);

        await f.NewDecisionService(CaseManager).DecideAsync(recommendation.Id, new DecideRecommendationDto(DecisionAction.Deferred));

        Assert.Equal(RequestStatus.AwaitingReview, request.Status);
        Assert.Equal(DecisionAction.Deferred, Assert.Single(f.Decisions.Items).Action);
    }

    [Fact]
    public async Task A_critical_request_can_only_be_decided_with_the_critical_permission()
    {
        var f = new RequestFlowFixture();
        var (request, recommendation) = f.AddAssessed(RequestCategory.Transport, UrgencyLevel.Critical, UrgencyLevel.Critical);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            f.NewDecisionService(CaseManager).DecideAsync(recommendation.Id, new DecideRecommendationDto(DecisionAction.Approved)));
        Assert.Equal(RequestStatus.AwaitingReview, request.Status);

        await f.NewDecisionService(Coordinator).DecideAsync(recommendation.Id, new DecideRecommendationDto(DecisionAction.Approved));
        Assert.Equal(RequestStatus.Approved, request.Status);
    }

    [Fact]
    public async Task Anyone_who_can_decide_may_defer_a_critical_request()
    {
        var f = new RequestFlowFixture();
        var (request, recommendation) = f.AddAssessed(RequestCategory.Transport, UrgencyLevel.Critical, UrgencyLevel.Critical);

        await f.NewDecisionService(CaseManager).DecideAsync(recommendation.Id, new DecideRecommendationDto(DecisionAction.Deferred));

        Assert.Equal(RequestStatus.AwaitingReview, request.Status);
    }

    [Fact]
    public async Task A_request_can_only_be_decided_once()
    {
        var f = new RequestFlowFixture();
        var (_, recommendation) = f.AddAssessed(RequestCategory.Food, UrgencyLevel.Low, UrgencyLevel.Low);
        var service = f.NewDecisionService(CaseManager);

        await service.DecideAsync(recommendation.Id, new DecideRecommendationDto(DecisionAction.Approved));

        await Assert.ThrowsAsync<DomainException>(() =>
            service.DecideAsync(recommendation.Id, new DecideRecommendationDto(DecisionAction.Approved)));
    }

    [Fact]
    public async Task Without_the_decide_permission_nothing_can_be_decided()
    {
        var f = new RequestFlowFixture();
        var (_, recommendation) = f.AddAssessed(RequestCategory.Food, UrgencyLevel.Low, UrgencyLevel.Low);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            f.NewDecisionService().DecideAsync(recommendation.Id, new DecideRecommendationDto(DecisionAction.Approved)));
    }

    [Fact]
    public async Task Marking_a_duplicate_links_the_request_to_the_original()
    {
        var f = new RequestFlowFixture();
        var original = f.AddRequest(RequestCategory.Food, UrgencyLevel.Low, "Four people need food.");
        var (request, recommendation) = f.AddAssessed(RequestCategory.Food, UrgencyLevel.Low, UrgencyLevel.Low);

        await f.NewDecisionService(CaseManager).DecideAsync(recommendation.Id,
            new DecideRecommendationDto(DecisionAction.Modified, "Same household", DuplicateOfRequestId: original.Id));

        Assert.Equal(RequestStatus.MergedDuplicate, request.Status);
        Assert.Equal(original.Id, request.DuplicateOfRequestId);
    }

    [Fact]
    public async Task A_duplicate_needs_the_Modified_action()
    {
        var f = new RequestFlowFixture();
        var original = f.AddRequest(RequestCategory.Food, UrgencyLevel.Low, "Four people need food.");
        var (_, recommendation) = f.AddAssessed(RequestCategory.Food, UrgencyLevel.Low, UrgencyLevel.Low);

        await Assert.ThrowsAsync<ValidationFailedException>(() =>
            f.NewDecisionService(CaseManager).DecideAsync(recommendation.Id,
                new DecideRecommendationDto(DecisionAction.Approved, DuplicateOfRequestId: original.Id)));
    }

    [Fact]
    public async Task An_unknown_recommendation_is_not_found()
    {
        var f = new RequestFlowFixture();

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            f.NewDecisionService(CaseManager).DecideAsync(Guid.NewGuid(), new DecideRecommendationDto(DecisionAction.Approved)));
    }
}

public class StaffRequestAccessTests
{
    private static AssistanceRequest Approve(RequestFlowFixture f, UrgencyLevel urgency, string text)
    {
        var request = f.AddRequest(RequestCategory.Food, urgency, text);
        request.ChangeStatus(RequestStatus.AwaitingReview, SystemActor.Id, "Ready.");
        request.ChangeStatus(RequestStatus.Approved, f.UserId, "Approved.");
        return request;
    }

    [Fact]
    public async Task An_allocator_can_read_any_request_but_does_not_get_the_assessment()
    {
        var f = new RequestFlowFixture();
        var request = f.AddRequest(RequestCategory.Food, UrgencyLevel.High, "Four people need food.");

        var view = await f.NewRequestServiceAs(Guid.NewGuid(), Permissions.ResourcesAllocate).GetAsync(request.Id);

        Assert.Equal(request.Id, view.Id);
        Assert.Null(view.Recommendation);
    }

    [Fact]
    public async Task The_work_list_holds_only_requests_that_are_being_fulfilled_most_urgent_first()
    {
        var f = new RequestFlowFixture();
        var medium = Approve(f, UrgencyLevel.Medium, "Medium need for food.");
        var critical = Approve(f, UrgencyLevel.Critical, "Critical need for food.");
        f.AddRequest(RequestCategory.Food, UrgencyLevel.Critical, "Still waiting for a decision.");

        var list = await f.NewRequestServiceAs(Guid.NewGuid(), Permissions.ResourcesAllocate).ListActiveAsync(50);

        Assert.Equal(new[] { critical.Id, medium.Id }, list.Select(x => x.Id).ToArray());
    }

    [Fact]
    public async Task The_work_list_needs_a_staff_permission()
    {
        var f = new RequestFlowFixture();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            f.NewRequestServiceAs(Guid.NewGuid(), Permissions.RequestsCreate).ListActiveAsync(50));
    }
}
