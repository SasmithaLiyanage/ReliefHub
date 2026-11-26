namespace ReliefHub.Application.Interfaces;

/// <summary>
/// Observer pattern: Transactional outbox for enqueuing domain events
/// to be asynchronously processed by background workers.
/// </summary>
public interface IOutbox
{
    /// <summary>
    /// Enqueues a pre-serialized event payload into the OutboxMessages table within the active unit of work transaction.
    /// </summary>
    Task EnqueueAsync(string type, string payloadJson, string idempotencyKey, CancellationToken ct = default);

    /// <summary>
    /// Enqueues an event payload object into the OutboxMessages table within the active unit of work transaction.
    /// </summary>
    Task EnqueueAsync<T>(string type, T payload, string? idempotencyKey = null, CancellationToken ct = default) where T : class;
}
