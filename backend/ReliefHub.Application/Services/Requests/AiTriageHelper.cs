using System.Text.Json;
using ReliefHub.Application.DTOs.Requests;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;

namespace ReliefHub.Application.Services.Requests;

/// <summary>
/// Shared helpers for building AI triage inputs (including vulnerability flags)
/// and mapping persisted AiRecommendation entities to DTOs without losing UrgencyScore.
/// </summary>
public static class AiTriageHelper
{
    public static AiTriageInput BuildInput(AssistanceRequest request, HouseholdProfile? household)
    {
        var specialNeeds = ParseSpecialNeeds(request.SpecialNeedsJson);
        string combinedNeeds = string.Join(" ", specialNeeds).ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(household?.MedicalNeeds))
        {
            combinedNeeds += " " + household.MedicalNeeds.ToLowerInvariant();
        }

        bool hasElderly = (household?.HasElderly ?? false) || combinedNeeds.Contains("elderly") || combinedNeeds.Contains("senior");
        bool hasChildren = (household?.HasChildren ?? false) || combinedNeeds.Contains("child") || combinedNeeds.Contains("infant") || combinedNeeds.Contains("baby");
        bool hasDisabled = (household?.HasDisabledMember ?? false) || combinedNeeds.Contains("disab");
        bool hasMedical = !string.IsNullOrWhiteSpace(household?.MedicalNeeds) || combinedNeeds.Contains("chronic") || combinedNeeds.Contains("medical") || combinedNeeds.Contains("illness") || combinedNeeds.Contains("oxygen") || combinedNeeds.Contains("dialysis") || combinedNeeds.Contains("insulin");
        bool isPregnant = combinedNeeds.Contains("pregnan");

        return new AiTriageInput(
            Category: request.Category.ToString().ToLowerInvariant(),
            DeclaredUrgency: request.DeclaredPriority.ToString().ToLowerInvariant(),
            PeopleAffected: request.PeopleAffected,
            District: request.District ?? "Unknown",
            DescriptionCleaned: request.Description,
            Title: request.Title,
            HouseholdSize: request.HouseholdSize ?? household?.MemberCount ?? request.PeopleAffected,
            HasElderly: hasElderly,
            HasChildren: hasChildren,
            HasDisabledMember: hasDisabled,
            HasMedicalNeeds: hasMedical,
            IsPregnant: isPregnant,
            SpecialNeeds: specialNeeds);
    }

    public static decimal ExtractUrgencyScore(AiRecommendation rec, decimal? fallbackScore = null)
    {
        if (!string.IsNullOrWhiteSpace(rec.OutputJson))
        {
            try
            {
                using var doc = JsonDocument.Parse(rec.OutputJson);
                if (doc.RootElement.ValueKind == JsonValueKind.Object)
                {
                    foreach (var prop in doc.RootElement.EnumerateObject())
                    {
                        if (prop.Value.ValueKind == JsonValueKind.Number &&
                            (prop.NameEquals("urgencyScore") || prop.NameEquals("score") || prop.NameEquals("priorityScore")) &&
                            prop.Value.TryGetDecimal(out var val))
                        {
                            return Math.Clamp(val, 0m, 100m);
                        }
                    }
                }
            }
            catch
            {
                // Fall back cleanly if OutputJson is malformed
            }
        }

        if (fallbackScore.HasValue)
        {
            return Math.Clamp(fallbackScore.Value, 0m, 100m);
        }

        return rec.SuggestedValue.Trim().ToLowerInvariant() switch
        {
            "critical" => 90m,
            "high" => 70m,
            "medium" => 45m,
            "low" => 20m,
            _ => 50m
        };
    }

    public static AiRecommendationDto ToDto(AiRecommendation r, decimal? explicitUrgencyScore = null)
    {
        decimal urgencyScore = ExtractUrgencyScore(r, explicitUrgencyScore);
        return new AiRecommendationDto(
            r.Id,
            r.RequestId ?? Guid.Empty,
            r.SuggestedValue.ToLowerInvariant(),
            urgencyScore,
            r.ConfidenceScore * 100m,
            new[] { r.Rationale },
            new List<ResourceMatchDto>(),
            null,
            null,
            null,
            r.CreatedAtUtc,
            $"{r.ModelName} {r.ModelVersion}".Trim(),
            r.Status.ToString().ToLowerInvariant(),
            r.IsFallbackRule);
    }

    public static List<string> ParseSpecialNeeds(string? specialNeedsJson)
    {
        if (string.IsNullOrWhiteSpace(specialNeedsJson)) return new List<string>();
        try
        {
            return JsonSerializer.Deserialize<List<string>>(specialNeedsJson) ?? new List<string>();
        }
        catch
        {
            return new List<string>();
        }
    }
}
