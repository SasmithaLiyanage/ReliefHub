using System.ComponentModel.DataAnnotations;

namespace ReliefHub.Application.DTOs.Requests;

/// <summary>
/// AI recommendation details matching frontend AiRecommendation.
/// </summary>
public record AiRecommendationDto(
    Guid Id,
    Guid RequestId,
    string RecommendedPriority,
    decimal UrgencyScore,
    decimal Confidence,
    IReadOnlyList<string> Rationale,
    IReadOnlyList<ResourceMatchDto> SuggestedResources,
    ShelterMatchDto? SuggestedShelter,
    VolunteerMatchDto? SuggestedVolunteer,
    IReadOnlyList<AlternativeAllocationDto>? AlternativeAllocations,
    DateTime CreatedAt,
    string ModelVersion,
    string Status,
    bool IsFallbackRule);

public record ResourceMatchDto(
    string ResourceId,
    string ResourceName,
    string DepotId,
    string DepotName,
    decimal Quantity,
    decimal Distance,
    int EstimatedDeliveryMins);

public record ShelterMatchDto(
    string ShelterId,
    string ShelterName,
    decimal Distance,
    decimal SuitabilityScore,
    int AvailableCapacity);

public record VolunteerMatchDto(
    string VolunteerId,
    string VolunteerName,
    decimal Distance,
    decimal SkillMatch);

public record AlternativeAllocationDto(
    string Description,
    IReadOnlyList<ResourceMatchDto> Resources,
    IReadOnlyList<string> Tradeoffs);

/// <summary>
/// Human decision details matching frontend HumanDecision.
/// </summary>
public record HumanDecisionDto(
    Guid Id,
    Guid RequestId,
    Guid AiRecommendationId,
    string Action,
    Guid UserId,
    string UserName,
    string UserRole,
    string OriginalPriority,
    string FinalPriority,
    decimal OriginalUrgencyScore,
    decimal FinalUrgencyScore,
    string? Reason,
    DateTime Timestamp);

/// <summary>
/// Human decision request payload.
/// </summary>
public record DecisionRequestDto
{
    [Required]
    public string Decision { get; init; } = "approve"; // approve | modify | reject | defer

    public string? FinalPriority { get; init; }

    public decimal? FinalUrgencyScore { get; init; }

    public string? FinalValue { get; init; }

    [MaxLength(2000)]
    public string? Reason { get; init; }
}

/// <summary>
/// AI Audit filter parameters.
/// </summary>
public record AiAuditFilterParams
{
    public Guid? UserId { get; init; }
    public string? Action { get; init; }
    public DateTime? From { get; init; }
    public DateTime? To { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 50;
}

/// <summary>
/// Audit event DTO for AI governance dashboard.
/// </summary>
public record AuditEventDto(
    Guid Id,
    DateTime TimestampUtc,
    Guid? ActorUserId,
    string? ActorName,
    string? ActorRole,
    bool IsAiRelated,
    string Action,
    string EntityType,
    string? EntityId,
    string? Details,
    string? OriginalValue,
    string? NewValue);

/// <summary>
/// Summary statistics for AI governance page.
/// </summary>
public record AiStatsDto(
    int Total,
    int Approved,
    int Modified,
    int Rejected,
    int Deferred,
    decimal OverrideRate,
    decimal AvgConfidence,
    int FallbackCount);

/// <summary>
/// Live diagnostics and health metrics for the Gemini AI triage integration.
/// </summary>
public record AiHealthDto(
    bool GeminiEnabled,
    bool ApiKeyPresent,
    string Model,
    DateTime? LastSuccessUtc,
    DateTime? LastErrorUtc,
    string? LastErrorMessage,
    int CallsLastHour,
    int FallbackCountLastHour,
    double AverageLatencyMs);
