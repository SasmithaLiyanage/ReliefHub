using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;
using ReliefHub.Infrastructure.Persistence;

namespace ReliefHub.Infrastructure.Services;

public class AuditService : IAuditService
{
    private readonly AppDbContext _db;
    public AuditService(AppDbContext db) => _db = db;

    public async Task LogAsync(Guid? actorId, string action, string entityType, string? entityId,
                               string? details, string? ip, CancellationToken ct = default)
    {
        _db.AuditEvents.Add(new AuditEvent
        {
            ActorUserId = actorId, Action = action, EntityType = entityType,
            EntityId = entityId, Details = details, IpAddress = ip
        });
        await _db.SaveChangesAsync(ct);
    }

    public Task RecordAsync(Guid? actorId, string? actorName, string? actorRole, string action,
                            string entityType, string? entityId, string? details,
                            string? originalValue = null, string? newValue = null,
                            bool isAiRelated = false, string? ip = null, CancellationToken ct = default)
    {
        _db.AuditEvents.Add(new AuditEvent
        {
            ActorUserId = actorId,
            ActorName = actorName,
            ActorRole = actorRole,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            Details = details,
            OriginalValue = originalValue,
            NewValue = newValue,
            IsAiRelated = isAiRelated,
            IpAddress = ip
        });
        return Task.CompletedTask;
    }
}
