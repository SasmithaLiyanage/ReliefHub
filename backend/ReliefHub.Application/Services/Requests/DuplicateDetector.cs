using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;

namespace ReliefHub.Application.Services.Requests;

/// <summary>
/// Multi-factor duplicate request detector analyzing tokenized text overlap,
/// geographic proximity via Haversine formula, and category alignment.
/// </summary>
public class DuplicateDetector : IDuplicateDetector
{
    private readonly IAssistanceRequestRepository _requestRepo;
    private readonly decimal _threshold;

    private static readonly HashSet<string> StopWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "the", "a", "an", "and", "or", "in", "on", "at", "to", "for", "of", "with", "is", "are", "was", "were", "we", "i", "need", "urgent", "please"
    };

    public DuplicateDetector(IAssistanceRequestRepository requestRepo, decimal threshold = 0.70m)
    {
        _requestRepo = requestRepo;
        _threshold = threshold;
    }

    public async Task<List<DuplicateDetectionResult>> DetectDuplicatesAsync(AssistanceRequest request, CancellationToken ct = default)
    {
        var results = new List<DuplicateDetectionResult>();

        // Query potential candidates in the same category within the last 14 days
        var sinceUtc = DateTime.UtcNow.AddDays(-14);
        var candidates = await _requestRepo.GetPotentialDuplicatesAsync(request.Id, request.Category, sinceUtc, ct);

        var requestTokens = Tokenize(request.Description);

        foreach (var candidate in candidates)
        {
            var matchedFields = new List<string> { "Category" };

            // 1. Category exact match
            decimal categorySim = (request.Category == candidate.Category) ? 1.0m : 0.0m;

            // 2. Text description similarity (Jaccard token similarity)
            var candidateTokens = Tokenize(candidate.Description);
            decimal textSim = ComputeJaccardSimilarity(requestTokens, candidateTokens);
            if (textSim >= 0.40m)
            {
                matchedFields.Add("Description");
            }

            // 3. Geographic proximity (Haversine formula in km)
            decimal geoSim = 0m;
            if (request.Latitude.HasValue && request.Longitude.HasValue &&
                candidate.Latitude.HasValue && candidate.Longitude.HasValue)
            {
                double distKm = HaversineDistance(
                    (double)request.Latitude.Value, (double)request.Longitude.Value,
                    (double)candidate.Latitude.Value, (double)candidate.Longitude.Value);

                if (distKm <= 0.1) // <= 100 meters
                {
                    geoSim = 1.0m;
                    matchedFields.Add("LocationProximity");
                }
                else if (distKm <= 1.0) // <= 1 km
                {
                    geoSim = 0.8m;
                    matchedFields.Add("LocationProximity");
                }
                else if (distKm <= 5.0) // <= 5 km
                {
                    geoSim = 0.4m;
                }
            }

            // 4. Same requester / household match
            if (request.RequesterUserId == candidate.RequesterUserId)
            {
                matchedFields.Add("SameRequester");
            }
            if (request.HouseholdProfileId.HasValue && candidate.HouseholdProfileId.HasValue &&
                request.HouseholdProfileId.Value == candidate.HouseholdProfileId.Value)
            {
                matchedFields.Add("SameHousehold");
            }

            // Weighted composite similarity
            decimal totalSimilarity = (0.50m * textSim) + (0.30m * geoSim) + (0.20m * categorySim);

            if (matchedFields.Contains("SameRequester") || matchedFields.Contains("SameHousehold"))
            {
                totalSimilarity = Math.Min(1.0m, totalSimilarity + 0.20m);
            }

            if (totalSimilarity >= _threshold)
            {
                results.Add(new DuplicateDetectionResult(candidate.Id, Math.Round(totalSimilarity, 4), matchedFields));
            }
        }

        return results;
    }

    public static HashSet<string> Tokenize(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return new HashSet<string>();

        return text
            .Split(new[] { ' ', '\t', '\r', '\n', '.', ',', ';', '!', '?' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(w => w.Trim().ToLowerInvariant())
            .Where(w => w.Length > 2 && !StopWords.Contains(w))
            .ToHashSet();
    }

    public static decimal ComputeJaccardSimilarity(HashSet<string> setA, HashSet<string> setB)
    {
        if (setA.Count == 0 || setB.Count == 0)
            return 0m;

        int intersection = setA.Count(b => setB.Contains(b));
        int union = setA.Union(setB).Count();

        return union == 0 ? 0m : (decimal)intersection / union;
    }

    public static double HaversineDistance(double lat1, double lon1, double lat2, double lon2)
    {
        const double r = 6371; // Earth's radius in kilometers
        double dLat = (lat2 - lat1) * Math.PI / 180.0;
        double dLon = (lon2 - lon1) * Math.PI / 180.0;

        double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                   Math.Cos(lat1 * Math.PI / 180.0) * Math.Cos(lat2 * Math.PI / 180.0) *
                   Math.Sin(dLon / 2) * Math.Sin(dLon / 2);

        double c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return r * c;
    }
}
