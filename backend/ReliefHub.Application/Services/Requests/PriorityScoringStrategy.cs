using System.Text;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.Services.Requests;

/// <summary>
/// Strategy pattern: Evaluates vulnerability factors to compute a 0-100 priority score
/// with a transparent human-readable rationale for explainable AI governance.
/// </summary>
public class PriorityScoringStrategy : IPriorityScoringStrategy
{
    public PriorityScoreResult CalculateScore(PriorityScoringContext context)
    {
        decimal score = 0m;
        var sb = new StringBuilder();

        // 1. Declared Urgency/Priority Weight (Max 35 points)
        decimal urgencyPoints = context.DeclaredPriority switch
        {
            Priority.Critical => 35m,
            Priority.High => 25m,
            Priority.Medium => 15m,
            _ => 5m
        };
        score += urgencyPoints;
        sb.Append($"Declared priority ({context.DeclaredPriority}) contributes {urgencyPoints:0} pts. ");

        // 2. Vulnerable Household Members (Max 25 points)
        decimal vulnerabilityPoints = 0m;
        var vulnFactors = new List<string>();
        if (context.HasElderly)
        {
            vulnerabilityPoints += 10m;
            vulnFactors.Add("elderly");
        }
        if (context.HasChildren)
        {
            vulnerabilityPoints += 10m;
            vulnFactors.Add("children");
        }
        if (context.HasDisabledMember)
        {
            vulnerabilityPoints += 10m;
            vulnFactors.Add("disabled");
        }
        vulnerabilityPoints = Math.Min(vulnerabilityPoints, 25m);
        score += vulnerabilityPoints;
        if (vulnFactors.Count > 0)
        {
            sb.Append($"Vulnerable household members ({string.Join(", ", vulnFactors)}) add {vulnerabilityPoints:0} pts. ");
        }

        // 3. People Affected (Max 15 points)
        decimal peoplePoints = context.PeopleAffected switch
        {
            >= 6 => 15m,
            >= 3 => 10m,
            >= 1 => 5m,
            _ => 0m
        };
        score += peoplePoints;
        sb.Append($"Household size ({context.PeopleAffected} people) contributes {peoplePoints:0} pts. ");

        // 4. Category Criticality (Max 15 points)
        decimal categoryPoints = context.Category switch
        {
            RequestCategory.Medical => 15m,
            RequestCategory.Water => 15m,
            RequestCategory.Food => 10m,
            RequestCategory.Shelter => 10m,
            RequestCategory.Transport => 8m,
            _ => 5m
        };
        score += categoryPoints;
        sb.Append($"Category criticality ({context.Category}) adds {categoryPoints:0} pts. ");

        // 5. Waiting Time / Elapsed Hours (Max 10 points)
        var elapsedHours = (DateTime.UtcNow - context.CreatedAtUtc).TotalHours;
        decimal timePoints = 0m;
        if (elapsedHours >= 48)
        {
            timePoints = 10m;
            sb.Append("Extended wait time (>48h) adds 10 pts. ");
        }
        else if (elapsedHours >= 24)
        {
            timePoints = 5m;
            sb.Append("Wait time (>24h) adds 5 pts. ");
        }
        score += timePoints;

        // Clamp 0 - 100
        score = Math.Clamp(score, 0m, 100m);

        // Determine priority bracket & recommended priority
        string bracket;
        Priority recommendedPriority;
        if (score >= 80m)
        {
            bracket = "critical";
            recommendedPriority = Priority.Critical;
        }
        else if (score >= 60m)
        {
            bracket = "high";
            recommendedPriority = Priority.High;
        }
        else if (score >= 35m)
        {
            bracket = "medium";
            recommendedPriority = Priority.Medium;
        }
        else
        {
            bracket = "low";
            recommendedPriority = Priority.Low;
        }

        sb.Append($"Final computed priority score is {score:0.0} ({bracket.ToUpperInvariant()}).");

        return new PriorityScoreResult(score, sb.ToString().Trim(), recommendedPriority, bracket);
    }
}
