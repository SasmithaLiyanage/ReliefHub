using System.ComponentModel.DataAnnotations;
using ReliefHub.Application.DTOs.Maps;
using ReliefHub.Application.DTOs.Shelters;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.DTOs.Volunteers;

/// <summary>Weekly recurring availability slot aligned with frontend VolunteerAvailability.</summary>
public record VolunteerAvailabilityDto(
    [Range(0, 6)] int DayOfWeek,
    [Required, RegularExpression(@"^\d{2}:\d{2}$")] string StartTime,
    [Required, RegularExpression(@"^\d{2}:\d{2}$")] string EndTime);

/// <summary>Skill name and proficiency level (1-5) for volunteer registration/update.</summary>
public record VolunteerSkillInput(
    [Required, MaxLength(120)] string Name,
    [Range(1, 5)] int Level = 3,
    [MaxLength(80)] string? Category = null);

/// <summary>Volunteer representation aligned with frontend Volunteer interface.</summary>
public record VolunteerDto(
    Guid Id,
    Guid UserId,
    string Name,
    string Email,
    string Phone,
    GeoLocationDto Location,
    IReadOnlyList<string> Skills,
    IReadOnlyList<VolunteerAvailabilityDto> Availability,
    VolunteerStatus Status,
    VerificationStatus VerificationStatus,
    Guid? CurrentTaskId,
    int CompletedTasks,
    decimal Rating,
    Guid? CrisisEventId,
    decimal MaxTravelKm,
    IReadOnlyList<string> Languages);

/// <summary>Citizen registration payload to create a pending volunteer profile.</summary>
public record RegisterVolunteerRequest(
    [Required, MaxLength(40)] string Phone,
    [Required, MinLength(1)] List<VolunteerSkillInput> Skills,
    [Required, MinLength(1)] List<VolunteerAvailabilityDto> Availability,
    [Required] GeoLocationDto Location,
    List<string>? Languages = null,
    [Range(1, 500)] decimal MaxTravelKm = 25m,
    Guid? CrisisEventId = null);

/// <summary>Payload to replace a volunteer's skill set.</summary>
public record UpdateVolunteerSkillsRequest([Required, MinLength(1)] List<VolunteerSkillInput> Skills);

/// <summary>Payload to replace a volunteer's weekly availability slots.</summary>
public record UpdateVolunteerAvailabilityRequest([Required, MinLength(1)] List<VolunteerAvailabilityDto> Availability);

/// <summary>Payload for VolunteerCoordinator verification decision.</summary>
public record VerifyVolunteerRequest(
    [Required] VerificationStatus Status,
    [MaxLength(500)] string? Notes = null);

/// <summary>Filtering, sorting, and pagination options for volunteer queries.</summary>
public record VolunteerFilterQuery(
    Guid? CrisisEventId = null,
    VolunteerStatus? Status = null,
    VerificationStatus? VerificationStatus = null,
    string? Skill = null,
    string? Search = null,
    string? SortBy = null,
    string? SortDir = null,
    int Page = 1,
    int PageSize = 100);

/// <summary>Volunteer task representation aligned with frontend VolunteerTask interface.</summary>
public record VolunteerTaskDto(
    Guid Id,
    Guid? VolunteerId,
    string VolunteerName,
    Guid? RequestId,
    string Title,
    string Description,
    GeoLocationDto Location,
    VolunteerTaskStatus Status,
    DateTime AssignedAt,
    DateTime? AcceptedAt,
    DateTime? CompletedAt,
    string? RequiredSkill,
    int VolunteersNeeded,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    Guid CrisisEventId);

/// <summary>Payload to create a volunteer task.</summary>
public record CreateVolunteerTaskRequest(
    [Required, MaxLength(200)] string Title,
    [Required, MaxLength(2000)] string Description,
    [Required] GeoLocationDto Location,
    Guid? CrisisEventId = null,
    Guid? OperationalAreaId = null,
    Guid? RequestId = null,
    Guid? RequiredSkillId = null,
    [MaxLength(120)] string? RequiredSkillName = null,
    [Range(1, 100)] int VolunteersNeeded = 1,
    DateTime? StartsAtUtc = null,
    DateTime? EndsAtUtc = null);

/// <summary>Payload to update an existing volunteer task.</summary>
public record UpdateVolunteerTaskRequest(
    [Required, MaxLength(200)] string Title,
    [Required, MaxLength(2000)] string Description,
    [Required] GeoLocationDto Location,
    Guid? RequiredSkillId = null,
    [MaxLength(120)] string? RequiredSkillName = null,
    [Range(1, 100)] int VolunteersNeeded = 1,
    DateTime? StartsAtUtc = null,
    DateTime? EndsAtUtc = null);

/// <summary>Filtering, sorting, and pagination options for volunteer task queries.</summary>
public record VolunteerTaskFilterQuery(
    Guid? CrisisEventId = null,
    VolunteerTaskStatus? Status = null,
    string? Search = null,
    string? SortBy = null,
    string? SortDir = null,
    int Page = 1,
    int PageSize = 100);

/// <summary>Payload to update volunteer task status.</summary>
public record UpdateTaskStatusRequest(
    [Required] VolunteerTaskStatus Status,
    [Range(0, 240)] decimal? HoursWorked = null);

/// <summary>Task assignment offer/acceptance/completion DTO.</summary>
public record TaskAssignmentDto(
    Guid Id,
    Guid VolunteerTaskId,
    Guid VolunteerId,
    string VolunteerName,
    AssignmentStatus Status,
    Guid? AiRecommendationId,
    decimal? MatchScore,
    DateTime OfferedAtUtc,
    DateTime? RespondedAtUtc,
    DateTime? CompletedAtUtc,
    decimal? HoursWorked);

/// <summary>Payload to offer a task assignment to a verified volunteer.</summary>
public record OfferTaskAssignmentRequest(
    [Required] Guid VolunteerId,
    Guid? AiRecommendationId = null);

/// <summary>Payload to complete an accepted assignment with recorded hours.</summary>
public record CompleteTaskAssignmentRequest([Range(0.1, 240)] decimal HoursWorked);

/// <summary>Ranked volunteer match candidate produced by IVolunteerMatchingStrategy.</summary>
public record VolunteerMatchDto(
    Guid VolunteerId,
    string VolunteerName,
    decimal Distance,
    decimal SkillMatch,
    ConstraintBreakdownDto Constraints,
    IReadOnlyList<string> MatchedReasons);

/// <summary>Volunteer matching response including AiRecommendation requiring human approval.</summary>
public record VolunteerMatchResponseDto(
    Guid RecommendationId,
    RecommendationStatus Status,
    Guid TaskId,
    IReadOnlyList<VolunteerMatchDto> Matches);

/// <summary>Optional payload when approving a VolunteerMatch recommendation.</summary>
public record ApproveVolunteerMatchRequest(Guid? VolunteerId = null);

/// <summary>Payload to send an emergency mobilization broadcast to matching volunteers.</summary>
public record MobilizeVolunteersRequest(
    [Required, MaxLength(2000)] string Message,
    [MaxLength(200)] string? Subject,
    [Required, MinLength(1)] List<CommunicationType> Channels,
    [MaxLength(120)] string? Skill = null,
    Guid? CrisisEventId = null,
    [MaxLength(10)] string Language = "en");

/// <summary>Communication batch returned by mobilization endpoint, aligned with frontend Communication.</summary>
public record MobilizationCommunicationDto(
    Guid Id,
    CommunicationType Type,
    string Subject,
    string Body,
    int RecipientCount,
    DateTime SentAt,
    CommunicationStatus Status,
    int DeliveredCount,
    int FailedCount,
    bool IsDuplicateSuppressed,
    string Language,
    Guid? CrisisEventId);
