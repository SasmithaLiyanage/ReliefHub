using System.ComponentModel.DataAnnotations;
using ReliefHub.Application.DTOs.Maps;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.DTOs.Admin;

/// <summary>Audit trail event DTO aligned with frontend AuditEvent type.</summary>
public record AdminAuditEventDto(
    Guid Id,
    Guid? UserId,
    string UserName,
    string UserRole,
    string Action,
    string EntityType,
    string? EntityId,
    string? Details,
    DateTime Timestamp,
    string? IpAddress,
    bool AiRelated,
    string? OriginalValue,
    string? NewValue);

/// <summary>Filter, sort, and pagination query for audit logs.</summary>
public record AuditFilterQuery(
    bool? AiRelated = null,
    string? EntityType = null,
    Guid? UserId = null,
    string? Action = null,
    DateTime? From = null,
    DateTime? To = null,
    string? Search = null,
    string? SortBy = null,
    string? SortDir = null,
    int Page = 1,
    int PageSize = 100);

/// <summary>Recent failure details exposed in system health diagnostics.</summary>
public record SystemFailureSummaryDto(
    Guid MessageId,
    string Type,
    int AttemptCount,
    string? LastError,
    DateTime OccurredAtUtc);

/// <summary>Live service health item aligned with frontend SystemService type.</summary>
public record SystemServiceDto(
    string Id,
    string Name,
    string Status,
    DateTime LastChecked,
    int? ResponseTimeMs = null,
    string? FallbackMessage = null,
    int? OutboxBacklogCount = null,
    IReadOnlyList<SystemFailureSummaryDto>? RecentFailures = null);

/// <summary>Operational area geometry payload for crisis event creation.</summary>
public record CrisisOperationalAreaInput(
    [Required, MaxLength(200)] string Name,
    [Range(-90, 90)] decimal CenterLatitude,
    [Range(-180, 180)] decimal CenterLongitude,
    [Range(0.1, 1000)] decimal RadiusKm = 15m);

/// <summary>Operational area projection returned on CrisisEventDto.</summary>
public record CrisisOperationalAreaDto(
    string Type,
    GeoLocationDto? Center,
    decimal? RadiusKm);

/// <summary>Crisis event DTO aligned with frontend CrisisEvent type.</summary>
public record CrisisEventDto(
    Guid Id,
    string Name,
    CrisisType Type,
    Severity Severity,
    CrisisStatus Status,
    string Description,
    GeoLocationDto Location,
    CrisisOperationalAreaDto OperationalArea,
    DateTime StartDate,
    DateTime? EndDate,
    bool IsActive,
    int AffectedPopulation,
    int TotalRequests,
    int ResolvedRequests);

/// <summary>Payload to create or declare a crisis event.</summary>
public record CreateCrisisEventRequest(
    [Required, MaxLength(200)] string Name,
    [Required] CrisisType Type,
    Severity Severity = Severity.High,
    [MaxLength(4000)] string? Description = null,
    GeoLocationDto? Location = null,
    CrisisOperationalAreaInput? OperationalArea = null,
    [Range(0, 100000000)] int AffectedPopulation = 0,
    DateTime? StartDate = null);

/// <summary>Payload to update an existing crisis event.</summary>
public record UpdateCrisisEventRequest(
    [Required, MaxLength(200)] string Name,
    [Required] CrisisType Type,
    Severity Severity,
    CrisisStatus Status,
    [MaxLength(4000)] string? Description = null,
    GeoLocationDto? Location = null,
    [Range(0, 100000000)] int AffectedPopulation = 0);

/// <summary>Filter, sort, and pagination query for crisis events.</summary>
public record CrisisFilterQuery(
    bool? Active = null,
    CrisisType? Type = null,
    CrisisStatus? Status = null,
    string? Search = null,
    string? SortBy = null,
    string? SortDir = null,
    int Page = 1,
    int PageSize = 100);

/// <summary>Organisation DTO aligned with frontend Organisation type.</summary>
public record OrganisationDto(
    Guid Id,
    string Name,
    OrganisationType Type,
    string ContactPerson,
    string ContactEmail,
    string ContactPhone,
    GeoLocationDto Location,
    bool IsActive,
    int MemberCount,
    string? Country);

/// <summary>Payload to create a participating organisation.</summary>
public record CreateOrganisationRequest(
    [Required, MaxLength(200)] string Name,
    [Required] OrganisationType Type,
    [MaxLength(120)] string? ContactPerson = null,
    [EmailAddress, MaxLength(200)] string? ContactEmail = null,
    [MaxLength(40)] string? ContactPhone = null,
    GeoLocationDto? Location = null,
    [Range(0, 1000000)] int MemberCount = 0,
    [MaxLength(100)] string? Country = "Sri Lanka");

/// <summary>Payload to update an existing organisation.</summary>
public record UpdateOrganisationRequest(
    [Required, MaxLength(200)] string Name,
    [Required] OrganisationType Type,
    [MaxLength(120)] string? ContactPerson = null,
    [EmailAddress, MaxLength(200)] string? ContactEmail = null,
    [MaxLength(40)] string? ContactPhone = null,
    GeoLocationDto? Location = null,
    bool IsActive = true,
    [Range(0, 1000000)] int MemberCount = 0,
    [MaxLength(100)] string? Country = "Sri Lanka");

/// <summary>Filter, sort, and pagination query for organisations.</summary>
public record OrganisationFilterQuery(
    OrganisationType? Type = null,
    bool? IsActive = null,
    string? Search = null,
    string? SortBy = null,
    string? SortDir = null,
    int Page = 1,
    int PageSize = 100);
