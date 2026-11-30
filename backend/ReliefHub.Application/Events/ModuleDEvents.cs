using System.Text.Json;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.Events;

public record ShelterOccupancyChangedEvent(
    Guid ShelterId,
    int Occupancy,
    int Capacity,
    ShelterStatus Status,
    DateTime OccurredAtUtc) : IDomainEvent
{
    public string EventType => "ShelterOccupancyChanged";
    public string IdempotencyKey => $"shelter-occ:{ShelterId}:{Occupancy}:{OccurredAtUtc.Ticks}";
}

public record AiRecommendationCreatedEvent(
    Guid RecommendationId,
    AiRecommendationType RecommendationType,
    Guid? RequestId,
    Guid TargetEntityId,
    decimal Confidence,
    DateTime OccurredAtUtc) : IDomainEvent
{
    public string EventType => "AiRecommendationCreated";
    public string IdempotencyKey => $"ai-rec:{RecommendationId}";
}

public record PartnerResourceRequestedEvent(
    Guid PartnerRequestId,
    Guid ShelterId,
    Guid PartnerOrganisationId,
    Guid CrisisEventId,
    DateTime OccurredAtUtc) : IDomainEvent
{
    public string EventType => "PartnerResourceRequested";
    public string IdempotencyKey => $"partner-req:{PartnerRequestId}";
}

public record VolunteerVerificationChangedEvent(
    Guid VolunteerId,
    Guid UserId,
    VerificationStatus VerificationStatus,
    DateTime OccurredAtUtc) : IDomainEvent
{
    public string EventType => "VolunteerVerificationChanged";
    public string IdempotencyKey => $"vol-verify:{VolunteerId}:{VerificationStatus}:{OccurredAtUtc.Ticks}";
}

public record VolunteerTaskAssignedEvent(
    Guid TaskId,
    Guid AssignmentId,
    Guid VolunteerId,
    AssignmentStatus Status,
    DateTime OccurredAtUtc) : IDomainEvent
{
    public string EventType => "VolunteerTaskAssigned";
    public string IdempotencyKey => $"task-assign:{AssignmentId}:{Status}:{OccurredAtUtc.Ticks}";
}

public record VolunteerMobilizedEvent(
    Guid CommunicationBatchId,
    CommunicationType Channel,
    int RecipientCount,
    Guid? CrisisEventId,
    DateTime OccurredAtUtc) : IDomainEvent
{
    public string EventType => "AnnouncementPublished";
    public string IdempotencyKey => $"vol-mob:{CommunicationBatchId}";
}

/// <summary>
/// Factory pattern: builds standardized <see cref="OutboxMessage"/> payloads from domain events.
/// </summary>
public class OutboxEventFactory : IOutboxEventFactory
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public OutboxMessage CreateOutboxMessage(IDomainEvent domainEvent)
    {
        return new OutboxMessage
        {
            Type = domainEvent.EventType,
            PayloadJson = JsonSerializer.Serialize<object>(domainEvent, JsonOptions),
            IdempotencyKey = domainEvent.IdempotencyKey,
            OccurredAtUtc = domainEvent.OccurredAtUtc
        };
    }
}

/// <summary>
/// Observer pattern: forwards published domain events into the transactional <see cref="IOutbox"/>.
/// </summary>
public class OutboxDomainEventObserver : IDomainEventObserver
{
    private readonly IOutbox _outbox;
    private readonly IOutboxEventFactory _factory;

    public OutboxDomainEventObserver(IOutbox outbox, IOutboxEventFactory factory)
    {
        _outbox = outbox;
        _factory = factory;
    }

    public Task HandleAsync(IDomainEvent domainEvent, CancellationToken ct = default)
    {
        var msg = _factory.CreateOutboxMessage(domainEvent);
        return _outbox.EnqueueAsync(msg.Type, msg.PayloadJson, msg.IdempotencyKey, ct);
    }
}

/// <summary>
/// Observer pattern subject: broadcasts domain events to all registered observers.
/// </summary>
public class DomainEventPublisher : IDomainEventPublisher
{
    private readonly IEnumerable<IDomainEventObserver> _observers;

    public DomainEventPublisher(IEnumerable<IDomainEventObserver> observers)
    {
        _observers = observers;
    }

    public async Task PublishAsync(IDomainEvent domainEvent, CancellationToken ct = default)
    {
        foreach (var observer in _observers)
            await observer.HandleAsync(domainEvent, ct);
    }
}
