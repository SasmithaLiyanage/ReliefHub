using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.Events;

/// <summary>Observer pattern: domain event emitted when a monetary or material donation is received.</summary>
public record DonationReceivedEvent(
    Guid DonationId,
    Guid CampaignId,
    Guid DonorId,
    DonationType Type,
    decimal? Amount,
    bool IsFlagged,
    DateTime OccurredAtUtc) : IDomainEvent
{
    public string EventType => "DonationReceived";
    public string IdempotencyKey => $"donation-received:{DonationId}";
}

/// <summary>Observer pattern: domain event emitted when a donation is allocated to a crisis or resource allocation.</summary>
public record DonationAllocatedEvent(
    Guid AllocationId,
    Guid DonationId,
    Guid CrisisEventId,
    decimal Amount,
    bool IsFlagged,
    DateTime OccurredAtUtc) : IDomainEvent
{
    public string EventType => "DonationAllocated";
    public string IdempotencyKey => $"donation-allocated:{AllocationId}";
}

/// <summary>Observer pattern: domain event emitted when a campaign expenditure is recorded.</summary>
public record ExpenditureRecordedEvent(
    Guid ExpenditureId,
    Guid CampaignId,
    decimal Amount,
    string Category,
    DateTime OccurredAtUtc) : IDomainEvent
{
    public string EventType => "ExpenditureRecorded";
    public string IdempotencyKey => $"expenditure:{ExpenditureId}";
}

/// <summary>Observer pattern: domain event emitted when an emergency announcement is published by an EmergencyCoordinator.</summary>
public record AnnouncementPublishedEvent(
    Guid AnnouncementId,
    Guid CrisisEventId,
    Guid? OperationalAreaId,
    string Title,
    string Message,
    Severity Severity,
    string Languages,
    DateTime OccurredAtUtc) : IDomainEvent
{
    public string EventType => "AnnouncementPublished";
    public string IdempotencyKey => $"announcement-published:{AnnouncementId}";
}

/// <summary>Observer pattern: domain event emitted when a communication batch is broadcast.</summary>
public record CommunicationBroadcastedEvent(
    Guid BatchId,
    CommunicationType Channel,
    string Subject,
    string Language,
    Guid? CrisisEventId,
    DateTime OccurredAtUtc) : IDomainEvent
{
    public string EventType => "AnnouncementPublished";
    public string IdempotencyKey => $"comm-broadcast:{BatchId}";
}

/// <summary>Observer pattern: domain event emitted when a crisis event is declared active.</summary>
public record CrisisDeclaredEvent(
    Guid CrisisEventId,
    string Name,
    CrisisType Type,
    Severity Severity,
    DateTime OccurredAtUtc) : IDomainEvent
{
    public string EventType => "CrisisDeclared";
    public string IdempotencyKey => $"crisis-declared:{CrisisEventId}:{OccurredAtUtc.Ticks}";
}

/// <summary>Observer pattern: domain event emitted when a user notification is persisted.</summary>
public record NotificationCreatedEvent(
    Guid NotificationId,
    Guid RecipientUserId,
    NotificationType Type,
    string Title,
    DateTime OccurredAtUtc) : IDomainEvent
{
    public string EventType => "NotificationCreated";
    public string IdempotencyKey => $"notification-created:{NotificationId}";
}

/// <summary>Domain event trigger payload processed by NotificationService handlers.</summary>
public record NotificationTriggerEvent(
    Guid EventId,
    string EventType,
    Guid RecipientUserId,
    string TemplateKey,
    NotificationType Severity,
    string? ActionUrl,
    string? PreferredLanguage,
    IReadOnlyDictionary<string, string> Variables,
    IReadOnlyList<NotificationChannel>? PreferredChannels = null);
