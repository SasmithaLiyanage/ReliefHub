using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs.Shelters;
using ReliefHub.Application.DTOs.Volunteers;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.Strategies;

/// <summary>
/// Strategy pattern: ranks verified, online volunteers by skill level, availability overlap,
/// distance within MaxTravelKm, and spoken language alignment.
/// </summary>
public class VolunteerMatchingStrategy : IVolunteerMatchingStrategy
{
    public IReadOnlyList<VolunteerMatchDto> RankVolunteers(VolunteerMatchingContext context)
    {
        var task = context.Task;
        var targetLang = string.IsNullOrWhiteSpace(context.TargetLanguage) ? "en" : context.TargetLanguage.Trim().ToLowerInvariant();
        var matches = new List<VolunteerMatchDto>();

        foreach (var volunteer in context.Volunteers)
        {
            if (volunteer.VerificationStatus != VerificationStatus.Verified)
                continue;

            // Offline volunteers (Go Offline) are excluded from new matching entirely.
            if (volunteer.Status == VolunteerStatus.Unavailable)
                continue;

            var reasons = new List<string>();
            var volunteerName = context.UserNamesByUserId.TryGetValue(volunteer.UserId, out var name)
                ? name
                : $"Volunteer {volunteer.Id.ToString()[..6]}";

            // 1. Skill level (max 35 pts)
            var skills = context.SkillsByVolunteer.TryGetValue(volunteer.Id, out var vSkills)
                ? vSkills
                : Array.Empty<VolunteerSkill>();

            decimal skillScore;
            if (task.RequiredSkillId.HasValue)
            {
                var matchedSkill = skills.FirstOrDefault(s => s.SkillId == task.RequiredSkillId.Value);
                if (matchedSkill is not null)
                {
                    skillScore = 20m + (matchedSkill.Level * 3m); // 23..35
                    reasons.Add($"Required skill proficiency level {matchedSkill.Level}/5");
                }
                else
                {
                    skillScore = 0m;
                }
            }
            else
            {
                var maxLevel = skills.Count > 0 ? skills.Max(s => s.Level) : 2;
                skillScore = 15m + (maxLevel * 2m);
                reasons.Add("General volunteer task readiness");
            }

            // 2. Availability overlap (max 25 pts)
            var availabilities = context.AvailabilityByVolunteer.TryGetValue(volunteer.Id, out var slots)
                ? slots
                : Array.Empty<VolunteerAvailability>();

            var overlapRatio = ComputeAvailabilityOverlapRatio(task.StartsAtUtc, task.EndsAtUtc, availabilities);
            var availabilityScore = Math.Round(25m * overlapRatio, 2);
            if (overlapRatio > 0m)
                reasons.Add($"Availability overlap {(overlapRatio * 100m):0}%");

            // 3. Distance within MaxTravelKm (max 25 pts)
            decimal distanceKm;
            if (context.DistancesKmByVolunteer.TryGetValue(volunteer.Id, out var precomputed))
            {
                distanceKm = precomputed;
            }
            else if (task.Latitude.HasValue && task.Longitude.HasValue
                     && volunteer.HomeLatitude.HasValue && volunteer.HomeLongitude.HasValue)
            {
                distanceKm = GeoDistance.CalculateKm(
                    volunteer.HomeLatitude.Value,
                    volunteer.HomeLongitude.Value,
                    task.Latitude.Value,
                    task.Longitude.Value);
            }
            else
            {
                distanceKm = 10m;
            }

            var maxTravel = Math.Max(1m, volunteer.MaxTravelKm);
            var distanceMet = distanceKm <= maxTravel;
            decimal distanceScore = distanceMet
                ? Math.Round(Math.Max(5m, 25m * (1m - (distanceKm / maxTravel) * 0.8m)), 2)
                : 0m;
            if (distanceMet)
                reasons.Add($"Within travel radius ({distanceKm:0.##}km / {maxTravel:0}km)");

            // 4. Language match (max 15 pts)
            var langs = volunteer.Languages
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(l => l.ToLowerInvariant())
                .ToHashSet();
            var langMatched = langs.Contains(targetLang) || langs.Contains("en");
            decimal languageScore = langs.Contains(targetLang) ? 15m : (langMatched ? 8m : 0m);
            if (langs.Contains(targetLang))
                reasons.Add($"Speaks target language ({targetLang})");

            var totalScore = Math.Round(skillScore + availabilityScore + distanceScore + languageScore, 2);

            if (volunteer.Status == VolunteerStatus.OnTask)
                totalScore = Math.Round(totalScore * 0.7m, 2);

            var constraints = new ConstraintBreakdownDto(
                Distance: new NumericConstraintDto(
                    distanceKm,
                    distanceMet,
                    distanceMet ? $"Within {maxTravel:0}km max travel" : $"Exceeds {maxTravel:0}km max travel"),
                Accessibility: new BoolConstraintDto(
                    volunteer.Status == VolunteerStatus.Available,
                    volunteer.Status == VolunteerStatus.Available,
                    $"Status: {volunteer.Status}"));

            matches.Add(new VolunteerMatchDto(
                volunteer.Id,
                volunteerName,
                distanceKm,
                totalScore,
                constraints,
                reasons));
        }

        return matches
            .OrderByDescending(m => m.Constraints.Distance.Met)
            .ThenByDescending(m => m.SkillMatch)
            .ThenBy(m => m.Distance)
            .ToList();
    }

    private static decimal ComputeAvailabilityOverlapRatio(
        DateTime startsAtUtc,
        DateTime endsAtUtc,
        IReadOnlyList<VolunteerAvailability> slots)
    {
        if (slots.Count == 0 || endsAtUtc <= startsAtUtc)
            return 0m;

        var totalTaskMinutes = (decimal)(endsAtUtc - startsAtUtc).TotalMinutes;
        if (totalTaskMinutes <= 0) return 0m;

        var taskDay = startsAtUtc.DayOfWeek;
        var taskStart = TimeOnly.FromDateTime(startsAtUtc);
        var taskEnd = endsAtUtc.Date == startsAtUtc.Date
            ? TimeOnly.FromDateTime(endsAtUtc)
            : new TimeOnly(23, 59);

        decimal bestOverlap = 0m;
        foreach (var slot in slots.Where(s => s.DayOfWeek == taskDay))
        {
            var overlapStart = slot.StartTime > taskStart ? slot.StartTime : taskStart;
            var overlapEnd = slot.EndTime < taskEnd ? slot.EndTime : taskEnd;
            if (overlapEnd > overlapStart)
            {
                var mins = (decimal)(overlapEnd.ToTimeSpan() - overlapStart.ToTimeSpan()).TotalMinutes;
                var ratio = Math.Min(1m, mins / Math.Min(totalTaskMinutes, 480m));
                if (ratio > bestOverlap) bestOverlap = ratio;
            }
        }

        return Math.Round(bestOverlap, 4);
    }
}
