using System.ComponentModel.DataAnnotations;
using ReliefHub.Application.Common;

namespace ReliefHub.Application.DTOs.Requests;

/// <summary>
/// Payload to create an assistance request.
/// </summary>
public record CreateAssistanceRequestDto
{
    public Guid? CrisisEventId { get; init; }

    [Required]
    public string Category { get; init; } = "food";

    [Required]
    public string Priority { get; init; } = "medium";

    [MaxLength(200)]
    public string? Title { get; init; }

    [Required]
    [MaxLength(2000)]
    public string Description { get; init; } = "";

    [Required]
    public GeoLocation Location { get; init; } = new(0, 0);

    [Range(1, 100)]
    public int? HouseholdSize { get; init; }

    public List<string>? SpecialNeeds { get; init; }

    public Guid? HouseholdId { get; init; }
}

/// <summary>
/// Frontend-compatible representation of an AssistanceRequest.
/// </summary>
public record AssistanceRequestDto(
    Guid Id,
    string ReferenceNumber,
    Guid CrisisEventId,
    Guid CitizenId,
    string CitizenName,
    Guid? HouseholdId,
    string Category,
    string Priority,
    decimal UrgencyScore,
    string Status,
    string Title,
    string Description,
    GeoLocation Location,
    IReadOnlyList<EvidenceDto> Evidence,
    int? HouseholdSize,
    IReadOnlyList<string>? SpecialNeeds,
    AiRecommendationDto? AiRecommendation,
    HumanDecisionDto? HumanDecision,
    IReadOnlyList<DuplicateFlagDto>? DuplicateFlags,
    IReadOnlyList<StatusHistoryEntryDto> StatusHistory,
    string? AssignedTo,
    string? AssignedTeam,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    DateTime? ResolvedAt,
    Guid? DuplicateOfRequestId,
    bool IsFlaggedSuspicious,
    string? SuspiciousReason,
    string AiStatus = "analysing");

/// <summary>
/// Uploaded evidence file DTO.
/// </summary>
public record EvidenceDto(
    Guid Id,
    string Type,
    string Url,
    string? ThumbnailUrl,
    string? Description,
    DateTime UploadedAt);

/// <summary>
/// Status change history log entry.
/// </summary>
public record StatusHistoryEntryDto(
    string Status,
    DateTime Timestamp,
    Guid UserId,
    string UserName,
    string? Note);

/// <summary>
/// Duplicate detection flag.
/// </summary>
public record DuplicateFlagDto(
    Guid Id,
    Guid RequestId,
    Guid DuplicateRequestId,
    decimal Similarity,
    IReadOnlyList<string> MatchedFields,
    string Status,
    Guid? ResolvedBy,
    DateTime? ResolvedAt);

/// <summary>
/// Status transition payload.
/// </summary>
public record UpdateStatusDto
{
    [Required]
    public string Status { get; init; } = "";

    public string? Priority { get; init; }

    [MaxLength(2000)]
    public string? Note { get; init; }
}

/// <summary>
/// Assign request to case manager or team.
/// </summary>
public record AssignRequestDto
{
    public Guid? UserId { get; init; }

    [MaxLength(100)]
    public string? Team { get; init; }

    [MaxLength(500)]
    public string? Note { get; init; }
}

/// <summary>
/// Escalate request payload.
/// </summary>
public record EscalateRequestDto
{
    [MaxLength(1000)]
    public string? Note { get; init; }
}

/// <summary>
/// Merge duplicate request into target primary request.
/// </summary>
public record MergeRequestDto
{
    [Required]
    public Guid TargetRequestId { get; init; }

    [Required]
    [MaxLength(1000)]
    public string Reason { get; init; } = "";
}

/// <summary>
/// Citizen feedback submission.
/// </summary>
public record FeedbackDto
{
    [Range(1, 5)]
    public int Rating { get; init; }

    [MaxLength(2000)]
    public string? Comment { get; init; }
}

/// <summary>
/// Update status of a duplicate flag.
/// </summary>
public record UpdateDuplicateFlagDto
{
    [Required]
    public string Status { get; init; } = "kept_separate"; // merged or kept_separate
}

/// <summary>
/// Query filters for staff requests list.
/// </summary>
public record RequestFilterParams
{
    public Guid? CrisisEventId { get; init; }
    public string? Status { get; init; }
    public string? Category { get; init; }
    public string? Urgency { get; init; }
    public Guid? OperationalAreaId { get; init; }
    public string? Search { get; init; }
    public bool? Overdue { get; init; }
    public bool? Suspicious { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 50;
    public string? SortBy { get; init; } = "CreatedAt";
    public bool SortDescending { get; init; } = true;
}
