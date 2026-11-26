using System.ComponentModel.DataAnnotations;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.DTOs.Notifications;

/// <summary>User notification DTO aligned with frontend AppNotification type.</summary>
public record AppNotificationDto(
    Guid Id,
    NotificationType Type,
    string Title,
    string Message,
    bool Read,
    string? ActionUrl,
    DateTime CreatedAt,
    NotificationChannel Channel,
    NotificationStatus Status,
    string Language,
    int AttemptCount);

/// <summary>Filter, sort, and pagination query for user notifications.</summary>
public record NotificationFilterQuery(
    bool? UnreadOnly = null,
    NotificationType? Type = null,
    string? SortBy = null,
    string? SortDir = null,
    int Page = 1,
    int PageSize = 100);

/// <summary>Emergency announcement DTO.</summary>
public record EmergencyAnnouncementDto(
    Guid Id,
    Guid CrisisEventId,
    Guid? OperationalAreaId,
    string Title,
    string Message,
    string Languages,
    Severity Severity,
    Guid CreatedByUserId,
    Guid? ApprovedByUserId,
    DateTime? PublishedAtUtc,
    bool IsPublished);

/// <summary>Payload to create a draft emergency announcement.</summary>
public record CreateAnnouncementRequest(
    [Required] Guid CrisisEventId,
    Guid? OperationalAreaId,
    [Required, MaxLength(300)] string Title,
    [Required] string Message,
    [Required, MaxLength(200)] string Languages = "en,si,ta",
    Severity Severity = Severity.High);

/// <summary>Payload to update an unpublished emergency announcement.</summary>
public record UpdateAnnouncementRequest(
    Guid? OperationalAreaId,
    [Required, MaxLength(300)] string Title,
    [Required] string Message,
    [Required, MaxLength(200)] string Languages = "en,si,ta",
    Severity Severity = Severity.High);

/// <summary>Filter, sort, and pagination query for emergency announcements.</summary>
public record AnnouncementFilterQuery(
    Guid? CrisisEventId = null,
    bool? PublishedOnly = null,
    Severity? Severity = null,
    string? Search = null,
    string? SortBy = null,
    string? SortDir = null,
    int Page = 1,
    int PageSize = 100);

/// <summary>Communication broadcast batch DTO aligned with frontend Communication type.</summary>
public record CommunicationDto(
    Guid Id,
    CommunicationType Type,
    string Subject,
    string Body,
    int RecipientCount,
    DateTime? SentAt,
    CommunicationStatus Status,
    int DeliveredCount,
    int FailedCount,
    bool IsDuplicateSuppressed,
    Guid? TemplateId,
    string Language,
    Guid? CrisisEventId);

/// <summary>Multilingual communication template DTO aligned with frontend CommunicationTemplate type.</summary>
public record CommunicationTemplateDto(
    Guid Id,
    string Name,
    CommunicationType Type,
    string Subject,
    string Body,
    string Language,
    IReadOnlyList<string> Variables);

/// <summary>Payload to broadcast a multi-channel communication (Idempotency-Key required).</summary>
public record BroadcastCommunicationRequest(
    [Required, MaxLength(300)] string Subject,
    [Required] string Body,
    Severity Severity = Severity.High,
    [Required, MinLength(1)] List<CommunicationType>? Channels = null,
    [Required, MaxLength(10)] string Language = "en",
    Guid? CrisisEventId = null,
    Guid? OperationalAreaId = null,
    Guid? TemplateId = null);

/// <summary>Filter, sort, and pagination query for communication batches.</summary>
public record CommunicationFilterQuery(
    Guid? CrisisEventId = null,
    CommunicationType? Type = null,
    CommunicationStatus? Status = null,
    string? Search = null,
    string? SortBy = null,
    string? SortDir = null,
    int Page = 1,
    int PageSize = 100);
