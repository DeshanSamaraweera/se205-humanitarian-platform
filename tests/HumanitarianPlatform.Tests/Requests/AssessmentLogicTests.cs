using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Application.Ai;
using HumanitarianPlatform.Application.Requests;
using HumanitarianPlatform.Domain;
using HumanitarianPlatform.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;

namespace HumanitarianPlatform.Tests.Requests;

public class DuplicateDetectorTests
{
    private static AssistanceRequest NewRequest(RequestCategory category, string text, Guid? requester = null,
        double? lat = null, double? lng = null)
        => new(Guid.NewGuid(), requester ?? Guid.NewGuid(), category, UrgencyLevel.Medium, text, lat, lng, null);

    private static OpenRequestInfo Open(AssistanceRequest r)
        => new(r.Id, r.Category, r.Description, r.Latitude, r.Longitude, r.RequesterUserId, r.CreatedAtUtc);

    [Fact]
    public void The_same_need_worded_differently_is_flagged_as_a_possible_duplicate()
    {
        var first = NewRequest(RequestCategory.Medicine, "My grandfather needs insulin. We ran out yesterday and cannot reach the pharmacy.");
        var second = NewRequest(RequestCategory.Medicine, "Grandfather has no insulin, we ran out yesterday and the pharmacy is unreachable.");

        var found = DuplicateDetector.Find(second, new[] { Open(first) });

        Assert.Equal(first.Id, Assert.Single(found).RequestId);
    }

    [Fact]
    public void A_weaker_match_counts_only_when_the_same_person_sent_both()
    {
        var person = Guid.NewGuid();
        var first = NewRequest(RequestCategory.Medicine, "No insulin for grandfather since yesterday", person);
        var sameSender = NewRequest(RequestCategory.Medicine, "Grandfather needs insulin and food", person);
        var otherSender = NewRequest(RequestCategory.Medicine, "Grandfather needs insulin and food");

        Assert.Single(DuplicateDetector.Find(sameSender, new[] { Open(first) }));
        Assert.Empty(DuplicateDetector.Find(otherSender, new[] { Open(first) }));
    }

    [Fact]
    public void A_different_category_is_never_a_duplicate()
    {
        var first = NewRequest(RequestCategory.Food, "Four people have had no food since yesterday morning");
        var second = NewRequest(RequestCategory.Water, "Four people have had no food since yesterday morning");

        Assert.Empty(DuplicateDetector.Find(second, new[] { Open(first) }));
    }

    [Fact]
    public void A_request_far_away_is_not_a_duplicate_even_with_the_same_words()
    {
        var first = NewRequest(RequestCategory.Food, "Four people have had no food since yesterday morning", lat: 10.0, lng: 10.0);
        var second = NewRequest(RequestCategory.Food, "Four people have had no food since yesterday morning", lat: 10.1, lng: 10.1);

        Assert.Empty(DuplicateDetector.Find(second, new[] { Open(first) }));
    }
}

public class RuleBasedAiProviderTests
{
    private readonly RuleBasedAiProvider _provider = new();

    private static AssessmentInput Input(string text, RequestCategory category = RequestCategory.Other,
        UrgencyLevel urgency = UrgencyLevel.Medium)
        => new(Guid.NewGuid(), text, category, urgency, "en", Array.Empty<NearbyRequest>());

    [Fact]
    public async Task High_risk_wording_raises_the_urgency()
    {
        var result = await _provider.AssessAsync(Input("My father needs insulin and has run out", RequestCategory.Medicine));

        Assert.Equal(UrgencyLevel.High, result.Urgency);
        Assert.Equal(RequestCategory.Medicine, result.Category);
        Assert.False(result.IsFallback);
        Assert.Equal("rule-based", result.Provider);
    }

    [Fact]
    public async Task Life_threatening_wording_makes_it_critical()
    {
        var result = await _provider.AssessAsync(Input("He is not breathing", RequestCategory.Medicine, UrgencyLevel.Low));

        Assert.Equal(UrgencyLevel.Critical, result.Urgency);
    }

    [Fact]
    public async Task The_declared_urgency_is_never_lowered()
    {
        var result = await _provider.AssessAsync(Input("We would like some rice", RequestCategory.Food, UrgencyLevel.Critical));

        Assert.Equal(UrgencyLevel.Critical, result.Urgency);
    }

    [Fact]
    public async Task The_wording_can_change_the_category()
    {
        var result = await _provider.AssessAsync(Input("We have no drinking water", RequestCategory.Other));

        Assert.Equal(RequestCategory.Water, result.Category);
    }

    [Fact]
    public async Task Confidence_is_between_0_and_1_and_the_reason_is_given()
    {
        var result = await _provider.AssessAsync(Input("Some help please"));

        Assert.InRange(result.Confidence, 0m, 1m);
        Assert.False(string.IsNullOrWhiteSpace(result.Rationale));
    }
}

public class FallbackAiProviderTests
{
    private static AssessmentInput Input()
        => new(Guid.NewGuid(), "We need insulin", RequestCategory.Medicine, UrgencyLevel.Medium, "en", Array.Empty<NearbyRequest>());

    [Fact]
    public async Task When_the_AI_service_fails_the_rules_answer_and_the_result_is_marked_as_a_fallback()
    {
        var provider = new FallbackAiProvider(new ThrowingAiProvider(), new RuleBasedAiProvider(), NullLogger<FallbackAiProvider>.Instance);

        var result = await provider.AssessAsync(Input());

        Assert.True(result.IsFallback);
        Assert.Equal("rule-based", result.Provider);
        Assert.Contains("unavailable", result.Rationale);
    }

    [Fact]
    public async Task When_the_AI_service_works_its_answer_is_used_as_it_is()
    {
        var answer = new AiAssessment(RequestCategory.Medicine, UrgencyLevel.High, 0.9m, "Insulin is time-critical.",
            Array.Empty<Guid>(), "scripted", "v1", false);
        var provider = new FallbackAiProvider(new ScriptedAiProvider(_ => answer), new RuleBasedAiProvider(), NullLogger<FallbackAiProvider>.Instance);

        var result = await provider.AssessAsync(Input());

        Assert.Equal(answer, result);
    }
}
