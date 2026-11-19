using HumanitarianPlatform.Domain;
using HumanitarianPlatform.Domain.Common;

namespace HumanitarianPlatform.Tests.Domain;

public class AssistanceRequestTests
{
    private static AssistanceRequest NewRequest() =>
        new(Guid.NewGuid(), Guid.NewGuid(), RequestCategory.Medicine, UrgencyLevel.High,
            "Insulin needed urgently", null, null, null);

    [Fact]
    public void New_request_starts_as_Submitted()
    {
        Assert.Equal(RequestStatus.Submitted, NewRequest().Status);
    }

    [Fact]
    public void Empty_description_is_rejected()
    {
        Assert.Throws<DomainException>(() =>
            new AssistanceRequest(Guid.NewGuid(), Guid.NewGuid(), RequestCategory.Food, UrgencyLevel.Low, "  ", null, null, null));
    }

    [Fact]
    public void Valid_transition_is_recorded_in_history()
    {
        var request = NewRequest();

        request.ChangeStatus(RequestStatus.AwaitingReview, Guid.NewGuid(), "AI recommendation ready");

        Assert.Equal(RequestStatus.AwaitingReview, request.Status);
        var entry = Assert.Single(request.History);
        Assert.Equal(RequestStatus.Submitted, entry.FromStatus);
        Assert.Equal(RequestStatus.AwaitingReview, entry.ToStatus);
    }

    [Fact]
    public void Skipping_review_is_not_allowed()
    {
        var request = NewRequest();

        Assert.Throws<DomainException>(() => request.ChangeStatus(RequestStatus.Approved, Guid.NewGuid()));
        Assert.Equal(RequestStatus.Submitted, request.Status);
    }

    [Fact]
    public void Duplicate_is_linked_to_the_original_not_deleted()
    {
        var request = NewRequest();
        var originalId = Guid.NewGuid();
        request.ChangeStatus(RequestStatus.AwaitingReview, Guid.NewGuid());

        request.MarkDuplicateOf(originalId, Guid.NewGuid());

        Assert.Equal(RequestStatus.MergedDuplicate, request.Status);
        Assert.Equal(originalId, request.DuplicateOfRequestId);
    }
}
