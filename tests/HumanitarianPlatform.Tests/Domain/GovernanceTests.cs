using HumanitarianPlatform.Domain;
using HumanitarianPlatform.Domain.Common;

namespace HumanitarianPlatform.Tests.Domain;

public class GovernanceTests
{
    [Theory]
    [InlineData(DecisionAction.Modified)]
    [InlineData(DecisionAction.Rejected)]
    public void Overriding_an_AI_recommendation_requires_a_reason(DecisionAction action)
    {
        Assert.Throws<DomainException>(() =>
            new HumanDecision(Guid.NewGuid(), action, Guid.NewGuid(), "{}", null));
    }

    [Fact]
    public void Approving_without_a_reason_is_allowed_and_timestamped()
    {
        var decision = new HumanDecision(Guid.NewGuid(), DecisionAction.Approved, Guid.NewGuid(), null, null);

        Assert.Equal(DecisionAction.Approved, decision.Action);
        Assert.True(decision.DecidedAtUtc <= DateTime.UtcNow);
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.1)]
    public void Confidence_must_be_between_0_and_1(double confidence)
    {
        Assert.Throws<DomainException>(() =>
            new AiRecommendation(Guid.NewGuid(), RecommendationKind.Priority, "rules", "v1", "{}", "because", (decimal)confidence, false));
    }
}
