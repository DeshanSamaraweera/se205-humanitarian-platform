using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Domain;

namespace HumanitarianPlatform.Application.Ai;

/// <summary>
/// The built-in assessment: keyword rules, no network. It is the default provider and the fallback when an
/// external AI service is unavailable. It can raise a declared urgency but never lower it.
/// </summary>
public class RuleBasedAiProvider : IAiRecommendationProvider
{
    private static readonly Dictionary<RequestCategory, string[]> CategoryCues = new()
    {
        [RequestCategory.Medicine] = new[] { "medicine", "medication", "insulin", "tablet", "pills", "injured", "injury", "wound", "bleeding", "fever", "asthma", "oxygen", "doctor", "hospital", "pregnant", "dialysis", "inhaler" },
        [RequestCategory.Food] = new[] { "food", "hungry", "starving", "rice", "meal", "groceries", "milk powder", "formula" },
        [RequestCategory.Water] = new[] { "water", "thirsty", "drinking", "contaminated" },
        [RequestCategory.Shelter] = new[] { "shelter", "roof", "homeless", "house is flooded", "house collapsed", "tent", "blanket", "evacuate", "displaced", "dry place" },
        [RequestCategory.Transport] = new[] { "transport", "vehicle", "boat", "stranded", "stuck", "ambulance", "pick up" },
        [RequestCategory.Accessibility] = new[] { "wheelchair", "disabled", "blind", "deaf", "mobility", "bedridden" }
    };

    private static readonly string[] CriticalCues =
    {
        "not breathing", "unconscious", "heavy bleeding", "bleeding heavily", "trapped", "drowning", "heart attack",
        "chest pain", "stroke", "seizure", "collapsed", "no pulse", "life threatening", "life-threatening", "snake bite"
    };

    private static readonly string[] HighCues =
    {
        "insulin", "dialysis", "oxygen", "asthma", "pregnant", "labour", "labor", "infant", "baby", "newborn",
        "elderly", "bedridden", "wheelchair", "disabled", "injured", "fracture", "fever", "no water", "no food",
        "since yesterday", "two days", "three days", "diabetic"
    };

    public string Name => "rule-based";

    public Task<AiAssessment> AssessAsync(AssessmentInput input, CancellationToken ct = default)
    {
        var text = input.Description.ToLowerInvariant();

        // Category: keep the declared one unless the wording clearly points somewhere else.
        var scores = CategoryCues.ToDictionary(pair => pair.Key, pair => pair.Value.Count(cue => text.Contains(cue)));
        var declaredScore = scores.TryGetValue(input.DeclaredCategory, out var score) ? score : 0;
        var best = scores.OrderByDescending(pair => pair.Value).First();
        var category = best.Value > declaredScore ? best.Key : input.DeclaredCategory;

        // Urgency: raise on life-threatening or high-risk wording, never lower.
        var critical = CriticalCues.Where(cue => text.Contains(cue)).ToList();
        var high = HighCues.Where(cue => text.Contains(cue)).ToList();
        var urgency = input.DeclaredUrgency;
        if (critical.Count > 0) urgency = UrgencyLevel.Critical;
        else if (high.Count > 0 && urgency < UrgencyLevel.High) urgency = UrgencyLevel.High;

        var cues = critical.Count + high.Count;
        var confidence = cues == 0 ? 0.5m : Math.Min(0.9m, 0.6m + 0.1m * cues);

        var found = new List<string>();
        if (critical.Count > 0) found.Add($"life-threatening wording ({string.Join(", ", critical.Take(3))})");
        if (high.Count > 0) found.Add($"high-risk wording ({string.Join(", ", high.Take(3))})");
        var why = found.Count > 0 ? "Found " + string.Join(" and ", found) + "." : "Found no urgent wording.";
        var categoryNote = category == input.DeclaredCategory
            ? $"Kept category {category}."
            : $"Suggested category {category} instead of {input.DeclaredCategory}.";
        var urgencyNote = urgency == input.DeclaredUrgency
            ? $"Kept urgency {urgency}."
            : $"Raised urgency from {input.DeclaredUrgency} to {urgency}.";

        return Task.FromResult(new AiAssessment(category, urgency, confidence, $"{why} {categoryNote} {urgencyNote}",
            Array.Empty<Guid>(), Name, "rules-v1", false));
    }
}
