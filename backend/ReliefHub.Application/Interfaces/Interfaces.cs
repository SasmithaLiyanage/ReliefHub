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
}

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
