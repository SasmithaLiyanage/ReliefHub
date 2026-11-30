using System.Text.Json;
using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs.Shelters;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.Strategies;

/// <summary>
/// Strategy pattern: ranks shelters by available capacity, accessibility needs,
/// medical/wheelchair facilities, distance, and household size.
/// </summary>
public class ShelterMatchingStrategy : IShelterMatchingStrategy
{
    private const decimal MaxRecommendedDistanceKm = 25m;

    public IReadOnlyList<ShelterMatchDto> RankShelters(ShelterMatchingContext context)
    {
        var householdSize = Math.Max(1, context.Request.HouseholdSize ?? context.Request.PeopleAffected);
        var needsAccessibility = NeedsAccessibility(context);
        var needsMedical = NeedsMedicalFacility(context);
        var needsChildcare = context.Household?.HasChildren == true;

        var matches = new List<ShelterMatchDto>();

        foreach (var shelter in context.Shelters)
        {
            if (shelter.Status is ShelterStatus.Closed or ShelterStatus.Planned)
                continue;

            var availableCapacity = Math.Max(0, shelter.Capacity - shelter.CurrentOccupancy);
            var capacityMet = availableCapacity >= householdSize;

            var facilities = context.FacilitiesByShelter.TryGetValue(shelter.Id, out var list)
                ? list.Where(f => f.IsAvailable).ToList()
                : [];

            var hasWheelchair = shelter.IsAccessible || facilities.Any(f => f.Type == FacilityType.Wheelchair);
            var hasMedical = facilities.Any(f => f.Type == FacilityType.Medical);
            var hasFoodOrWater = facilities.Any(f => f.Type is FacilityType.Food or FacilityType.Water);
            var hasSanitation = facilities.Any(f => f.Type == FacilityType.Sanitation);
            var hasChildcare = facilities.Any(f => f.Type == FacilityType.Childcare);

            var distanceKm = context.DistancesKmByShelter.TryGetValue(shelter.Id, out var d)
                ? d
                : (context.Request.Latitude.HasValue && context.Request.Longitude.HasValue
                    ? GeoDistance.CalculateKm(
                        context.Request.Latitude.Value,
                        context.Request.Longitude.Value,
                        shelter.Latitude,
                        shelter.Longitude)
                    : 15m);

            var distanceMet = distanceKm <= MaxRecommendedDistanceKm;
            var accessibilityMet = !needsAccessibility || hasWheelchair;

            // Weighted score (0-100)
            decimal capacityScore = capacityMet
                ? 22m + Math.Min(8m, (availableCapacity - householdSize) / 10m)
                : 0m;

            decimal accessibilityScore = needsAccessibility
                ? (hasWheelchair ? 25m : 0m)
                : (hasWheelchair ? 22m : 15m);

            decimal facilityScore = 0m;
            if (needsMedical)
                facilityScore += hasMedical ? 12m : 0m;
            else if (hasMedical)
                facilityScore += 6m;

            if (hasFoodOrWater) facilityScore += 5m;
            if (hasSanitation) facilityScore += 3m;
            if (needsChildcare && hasChildcare) facilityScore += 4m;
            facilityScore = Math.Min(20m, facilityScore);

            decimal distanceScore = Math.Max(0m, 25m * (1m - Math.Min(1m, distanceKm / 50m)));

            var totalScore = Math.Round(
                Math.Min(100m, capacityScore + accessibilityScore + facilityScore + distanceScore),
                2);

            if (!capacityMet)
                totalScore = Math.Round(totalScore * 0.25m, 2);

            var breakdown = new ConstraintBreakdownDto(
                Distance: new NumericConstraintDto(
                    distanceKm,
                    distanceMet,
                    distanceMet ? $"Within {MaxRecommendedDistanceKm:0}km ({distanceKm:0.##}km)" : $"Exceeds {MaxRecommendedDistanceKm:0}km ({distanceKm:0.##}km)"),
                Stock: null,
                Accessibility: new BoolConstraintDto(
                    hasWheelchair,
                    accessibilityMet,
                    hasWheelchair ? "Wheelchair accessible" : (needsAccessibility ? "Wheelchair access required" : "Standard access")),
                Capacity: new NumericConstraintDto(
                    availableCapacity,
                    capacityMet,
                    capacityMet ? $"{availableCapacity} beds available for {householdSize}" : $"Insufficient capacity ({availableCapacity}/{householdSize})"));

            matches.Add(new ShelterMatchDto(
                shelter.Id,
                shelter.Name,
                distanceKm,
                totalScore,
                availableCapacity,
                breakdown));
        }

        return matches
            .OrderByDescending(m => m.Constraints.Capacity?.Met == true)
            .ThenByDescending(m => m.SuitabilityScore)
            .ThenBy(m => m.Distance)
            .ToList();
    }

    private static bool NeedsAccessibility(ShelterMatchingContext context)
    {
        if (context.Household?.HasDisabledMember == true || context.Household?.HasElderly == true)
            return true;

        var needs = ParseSpecialNeeds(context.Request.SpecialNeedsJson);
        if (needs.Any(n => n.Contains("wheelchair", StringComparison.OrdinalIgnoreCase)
                        || n.Contains("disabled", StringComparison.OrdinalIgnoreCase)
                        || n.Contains("elderly", StringComparison.OrdinalIgnoreCase)
                        || n.Contains("mobility", StringComparison.OrdinalIgnoreCase)))
            return true;

        return context.Request.Description.Contains("wheelchair", StringComparison.OrdinalIgnoreCase)
            || context.Request.Description.Contains("disabled", StringComparison.OrdinalIgnoreCase);
    }

    private static bool NeedsMedicalFacility(ShelterMatchingContext context)
    {
        if (context.Request.Category == RequestCategory.Medical || !string.IsNullOrWhiteSpace(context.Household?.MedicalNeeds))
            return true;

        var needs = ParseSpecialNeeds(context.Request.SpecialNeedsJson);
        return needs.Any(n => n.Contains("medical", StringComparison.OrdinalIgnoreCase)
                           || n.Contains("medication", StringComparison.OrdinalIgnoreCase))
            || context.Request.Description.Contains("medical", StringComparison.OrdinalIgnoreCase);
    }

    private static string[] ParseSpecialNeeds(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return Array.Empty<string>();
        try
        {
            return JsonSerializer.Deserialize<string[]>(json) ?? Array.Empty<string>();
        }
        catch
        {
            return Array.Empty<string>();
        }
    }
}
