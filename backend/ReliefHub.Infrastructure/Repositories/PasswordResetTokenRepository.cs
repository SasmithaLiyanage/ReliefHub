using Microsoft.EntityFrameworkCore;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;
using ReliefHub.Infrastructure.Persistence;

namespace ReliefHub.Infrastructure.Repositories;

/// <summary>EF Core repository over the existing PasswordResetTokens table (no schema changes).</summary>
public class PasswordResetTokenRepository : IPasswordResetTokenRepository
{
    private readonly AppDbContext _db;
    public PasswordResetTokenRepository(AppDbContext db) => _db = db;

    public async Task AddAsync(PasswordResetToken token, CancellationToken ct = default)
        => await _db.PasswordResetTokens.AddAsync(token, ct);

    public Task<PasswordResetToken?> GetByHashAsync(string tokenHash, CancellationToken ct = default)
        => _db.PasswordResetTokens.FirstOrDefaultAsync(t => t.TokenHash == tokenHash, ct);

    public async Task<IReadOnlyList<PasswordResetToken>> ListCreatedSinceAsync(Guid userId, DateTime sinceUtc, CancellationToken ct = default)
        => await _db.PasswordResetTokens
            .AsNoTracking()
            .Where(t => t.UserId == userId && t.CreatedAtUtc >= sinceUtc)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<PasswordResetToken>> ListActiveForUserAsync(Guid userId, DateTime nowUtc, CancellationToken ct = default)
        => await _db.PasswordResetTokens
            .Where(t => t.UserId == userId && t.UsedAtUtc == null && t.ExpiresAtUtc > nowUtc)
            .ToListAsync(ct);

    public async Task<bool> TryConsumeAsync(Guid tokenId, DateTime nowUtc, CancellationToken ct = default)
    {
        var affected = await _db.PasswordResetTokens
            .Where(t => t.Id == tokenId && t.UsedAtUtc == null && t.ExpiresAtUtc > nowUtc)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsedAtUtc, nowUtc), ct);
        return affected == 1;
    }
}
