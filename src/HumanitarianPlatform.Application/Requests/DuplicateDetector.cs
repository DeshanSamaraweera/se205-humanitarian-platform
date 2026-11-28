using System.Text.RegularExpressions;
using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Domain;

namespace HumanitarianPlatform.Application.Requests;

/// <summary>Flags (never deletes) requests that look like the same need reported twice.</summary>
public static class DuplicateDetector
{
    private const double DifferentPersonThreshold = 0.6;
    private const double SamePersonThreshold = 0.4;
    private const double MaxDistanceKm = 1.0;

    private static readonly HashSet<string> StopWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "the", "and", "for", "with", "that", "this", "have", "has", "our", "are", "was", "were", "not", "can",
        "need", "needs", "please", "help", "from", "they", "them", "their", "you", "your", "but", "all", "any",
        "out", "who", "get", "got"
    };

    public static IReadOnlyList<DuplicateCandidate> Find(AssistanceRequest request, IEnumerable<OpenRequestInfo> others)
    {
        var words = Words(request.Description);

        return others
            .Where(other => other.Category == request.Category)
            .Where(other => WithinDistance(request, other))
            .Select(other => new { Other = other, Similarity = Jaccard(words, Words(other.Description)) })
            .Where(x => x.Similarity >= (x.Other.RequesterUserId == request.RequesterUserId ? SamePersonThreshold : DifferentPersonThreshold))
            .OrderByDescending(x => x.Similarity)
            .Take(3)
            .Select(x => new DuplicateCandidate(x.Other.Id, Math.Round(x.Similarity, 2)))
            .ToList();
    }

    private static HashSet<string> Words(string text) =>
        Regex.Matches(text.ToLowerInvariant(), @"[\p{L}\p{N}]+")
            .Select(match => match.Value)
            .Where(word => word.Length >= 3 && !StopWords.Contains(word))
            .ToHashSet();

    private static double Jaccard(HashSet<string> a, HashSet<string> b)
    {
        if (a.Count == 0 || b.Count == 0) return 0;
        var shared = a.Count(word => b.Contains(word));
        return (double)shared / (a.Count + b.Count - shared);
    }

    // Without coordinates on both sides, distance cannot rule a request out.
    private static bool WithinDistance(AssistanceRequest request, OpenRequestInfo other)
    {
        if (request.Latitude is null || request.Longitude is null || other.Latitude is null || other.Longitude is null)
            return true;

        return DistanceKm(request.Latitude.Value, request.Longitude.Value, other.Latitude.Value, other.Longitude.Value) <= MaxDistanceKm;
    }

    private static double DistanceKm(double lat1, double lon1, double lat2, double lon2)
    {
        const double EarthRadiusKm = 6371.0;
        static double Radians(double degrees) => degrees * Math.PI / 180.0;

        var dLat = Radians(lat2 - lat1);
        var dLon = Radians(lon2 - lon1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
                + Math.Cos(Radians(lat1)) * Math.Cos(Radians(lat2)) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return 2 * EarthRadiusKm * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }
}
