using ReliefHub.Domain.Entities;

namespace ReliefHub.Application.Interfaces;

public interface IUserRepository
{
    Task<User?> GetByEmailAsync(string email, CancellationToken ct = default);
    Task<User?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<List<User>> ListAsync(CancellationToken ct = default);
    Task AddAsync(User user, CancellationToken ct = default);
}

public interface IRefreshTokenRepository
{
    Task AddAsync(RefreshToken token, CancellationToken ct = default);
    Task<RefreshToken?> GetByHashAsync(string hash, CancellationToken ct = default);

    /// <summary>Revokes every still-active refresh token for the user (used after a password reset).</summary>
    Task RevokeAllForUserAsync(Guid userId, DateTime nowUtc, CancellationToken ct = default);
}

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string hash);
}

public interface ITokenService
{
    TimeSpan RefreshTokenLifetime { get; }
    (string Token, DateTime ExpiresAtUtc) CreateAccessToken(User user);
    string GenerateRefreshToken();
    string Hash(string rawToken);
}

public interface IAuditService
{
    Task LogAsync(Guid? actorId, string action, string entityType, string? entityId,
                  string? details, string? ip, CancellationToken ct = default);

    /// <summary>Adds a rich audit event to the current unit of work without committing separately.</summary>
    Task RecordAsync(Guid? actorId, string? actorName, string? actorRole, string action,
                     string entityType, string? entityId, string? details,
                     string? originalValue = null, string? newValue = null,
                     bool isAiRelated = false, string? ip = null, CancellationToken ct = default);
}

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken ct = default);
    Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct = default);
    Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken ct = default);
}

/// <summary>Transactional outbox contract for reliable domain event and realtime notification dispatch.</summary>
public interface IOutbox
{
    Task EnqueueAsync(string type, string payloadJson, string idempotencyKey, CancellationToken ct = default);
}
