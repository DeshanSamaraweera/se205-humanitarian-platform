using HumanitarianPlatform.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace HumanitarianPlatform.Application.Ai;

/// <summary>
/// Decorator: asks the primary provider (an external AI service, already wrapped in timeout, retry and
/// circuit breaker) and, if it fails for any reason, answers with the built-in rules and marks the result
/// as a fallback so reviewers can see it.
/// </summary>
public class FallbackAiProvider : IAiRecommendationProvider
{
    private readonly IAiRecommendationProvider _primary;
    private readonly IAiRecommendationProvider _fallback;
    private readonly ILogger<FallbackAiProvider> _logger;

    public FallbackAiProvider(IAiRecommendationProvider primary, IAiRecommendationProvider fallback,
        ILogger<FallbackAiProvider> logger)
    {
        _primary = primary;
        _fallback = fallback;
        _logger = logger;
    }

    public string Name => $"{_primary.Name} with {_fallback.Name} fallback";

    public async Task<AiAssessment> AssessAsync(AssessmentInput input, CancellationToken ct = default)
    {
        try
        {
            return await _primary.AssessAsync(input, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "The AI service failed for request {RequestId}; using the rule-based fallback.", input.RequestId);
            var result = await _fallback.AssessAsync(input, ct);
            return result with
            {
                IsFallback = true,
                Rationale = result.Rationale + " The AI service was unavailable, so the built-in rules were used."
            };
        }
    }
}
