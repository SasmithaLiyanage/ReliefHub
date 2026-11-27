using ReliefHub.Domain.Entities;

namespace ReliefHub.Application.Interfaces;

/// <summary>An outgoing email with both HTML and plain-text bodies.</summary>
public record EmailMessage(string To, string Subject, string HtmlBody, string TextBody);

/// <summary>
/// Email delivery abstraction. Implementations must never log message bodies,
/// because they can contain secrets such as password reset links.
/// </summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken ct = default);
}

/// <summary>Persistence for hashed, single-use password reset tokens (Repository pattern).</summary>
public interface IPasswordResetTokenRepository
{
    Task AddAsync(PasswordResetToken token, CancellationToken ct = default);
    Task<PasswordResetToken?> GetByHashAsync(string tokenHash, CancellationToken ct = default);

    /// <summary>Tokens created for the user at or after <paramref name="sinceUtc"/> (used for request throttling).</summary>
    Task<IReadOnlyList<PasswordResetToken>> ListCreatedSinceAsync(Guid userId, DateTime sinceUtc, CancellationToken ct = default);

    /// <summary>Unused, unexpired tokens for the user (tracked, so they can be invalidated).</summary>
    Task<IReadOnlyList<PasswordResetToken>> ListActiveForUserAsync(Guid userId, DateTime nowUtc, CancellationToken ct = default);

    /// <summary>
    /// Atomically marks the token as used if it is still unused and unexpired.
    /// Returns <c>false</c> when another request already consumed it, which prevents token reuse races.
    /// </summary>
    Task<bool> TryConsumeAsync(Guid tokenId, DateTime nowUtc, CancellationToken ct = default);
}
