using System.Text.Json;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;
using ReliefHub.Infrastructure.Persistence;

namespace ReliefHub.Infrastructure.Services;

/// <summary>Transactional outbox writer persisted inside the active DbContext unit of work.</summary>
public class OutboxService : IOutbox
{
    private readonly AppDbContext _db;

    public OutboxService(AppDbContext db) => _db = db;

    public async Task EnqueueAsync(string type, string payloadJson, string idempotencyKey, CancellationToken ct = default)
    {
        var exists = _db.OutboxMessages.Local.Any(m => m.IdempotencyKey == idempotencyKey);
        if (exists) return;

        await _db.OutboxMessages.AddAsync(new OutboxMessage
        {
            Type = type,
            PayloadJson = payloadJson,
            IdempotencyKey = idempotencyKey,
            OccurredAtUtc = DateTime.UtcNow
        }, ct);
    }
}
