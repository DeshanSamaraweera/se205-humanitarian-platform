using HumanitarianPlatform.Domain.Common;

namespace HumanitarianPlatform.Domain;

/// <summary>
/// What the AI (or the rule-based fallback) suggested. It is stored, never applied directly:
/// a human approves, modifies, rejects or defers it through a <see cref="HumanDecision"/>.
/// </summary>
public class AiRecommendation : Entity
{
    protected AiRecommendation() { }

    public AiRecommendation(Guid requestId, RecommendationKind kind, string provider, string modelVersion,
        string payloadJson, string rationale, decimal confidence, bool isFallback)
    {
        if (confidence < 0m || confidence > 1m)
            throw new DomainException("Confidence must be between 0 and 1.");

        RequestId = requestId;
        Kind = kind;
        Provider = provider;
        ModelVersion = modelVersion;
        PayloadJson = payloadJson;
        Rationale = rationale;
        Confidence = confidence;
        IsFallback = isFallback;
    }

    public Guid RequestId { get; private set; }
    public RecommendationKind Kind { get; private set; }
    public string Provider { get; private set; } = "";
    public string ModelVersion { get; private set; } = "";
    /// <summary>The suggested values, e.g. {"category":"Medicine","urgency":"Critical"}.</summary>
    public string PayloadJson { get; private set; } = "{}";
    public string Rationale { get; private set; } = "";
    public decimal Confidence { get; private set; }
    /// <summary>True when the rule-based fallback produced this because the AI service was unavailable.</summary>
    public bool IsFallback { get; private set; }
    public ICollection<HumanDecision> Decisions { get; private set; } = new List<HumanDecision>();

    public bool IsDecided => Decisions.Any(d => d.Action != DecisionAction.Deferred);
}

/// <summary>The audit record of a human acting on an AI recommendation.</summary>
public class HumanDecision : Entity
{
    protected HumanDecision() { }

    public HumanDecision(Guid recommendationId, DecisionAction action, Guid decidedByUserId,
        string? finalPayloadJson, string? reason)
    {
        if ((action is DecisionAction.Modified or DecisionAction.Rejected) && string.IsNullOrWhiteSpace(reason))
            throw new DomainException("A reason is required when an AI recommendation is modified or rejected.");

        RecommendationId = recommendationId;
        Action = action;
        DecidedByUserId = decidedByUserId;
        FinalPayloadJson = finalPayloadJson;
        Reason = reason;
        DecidedAtUtc = DateTime.UtcNow;
    }

    public Guid RecommendationId { get; private set; }
    public DecisionAction Action { get; private set; }
    public Guid DecidedByUserId { get; private set; }
    /// <summary>What was actually applied (differs from the AI payload when Modified).</summary>
    public string? FinalPayloadJson { get; private set; }
    public string? Reason { get; private set; }
    public DateTime DecidedAtUtc { get; private set; }
}
