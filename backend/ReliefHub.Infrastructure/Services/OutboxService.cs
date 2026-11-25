using System.Text.Json;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;
using ReliefHub.Infrastructure.Persistence;

namespace ReliefHub.Infrastructure.Services;

/// <summary>
/// Transactional outbox service implementing the Observer pattern.
/// Enqueues domain events within the active unit of work transaction.
/// </summary>
public class OutboxService : IOutbox
{
    private readonly AppDbContext _db;

    public OutboxService(AppDbContext db) => _db = db;

    public async Task EnqueueAsync<T>(string type, T payload, string? idempotencyKey = null, CancellationToken ct = default) where T : class
    {
        var message = new OutboxMessage
        {
            Type = type,
            PayloadJson = JsonSerializer.Serialize(payload, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }),
            IdempotencyKey = idempotencyKey ?? Guid.NewGuid().ToString(),
            OccurredAtUtc = DateTime.UtcNow,
            AttemptCount = 0
        };

        await _db.OutboxMessages.AddAsync(message, ct);
    }
}
