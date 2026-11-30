using System.Security.Cryptography;
using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;

namespace ReliefHub.Application.Services;

public interface IPasswordResetService
{
    Task<ForgotPasswordResponse> RequestResetAsync(ForgotPasswordRequest req, string? ip, CancellationToken ct = default);
    Task<ValidateResetTokenResponse> ValidateAsync(ValidateResetTokenRequest req, CancellationToken ct = default);
    Task<ResetPasswordResponse> ResetAsync(ResetPasswordRequest req, string? ip, CancellationToken ct = default);
}

/// <summary>
/// Forgot / reset password flow using the existing PasswordResetToken table.
/// <list type="bullet">
/// <item>Tokens: 32 bytes from a CSPRNG, base64url-encoded; only their SHA-256 hash is stored.</item>
/// <item>Tokens expire (configurable) and are single-use (atomic consume, prevents reuse races).</item>
/// <item>The forgot-password response is identical whether or not the email exists.</item>
/// <item>Repeated requests per account are throttled; per-IP limits are applied at the API layer.</item>
/// <item>Raw tokens, links and passwords are never written to logs or audit details.</item>
/// </list>
/// </summary>
public class PasswordResetService : IPasswordResetService
{
    public const string GenericRequestMessage =
        "If an account exists for that email address, we've sent a link to reset your password.";
    public const string InvalidTokenMessage =
        "This password reset link is invalid or has expired. Please request a new one.";
    public const string SuccessMessage = "Your password has been successfully reset.";

    private readonly IUserRepository _users;
    private readonly IPasswordResetTokenRepository _resetTokens;
    private readonly IRefreshTokenRepository _refreshTokens;
    private readonly IPasswordHasher _hasher;
    private readonly ITokenService _tokens;
    private readonly IEmailSender _email;
    private readonly IAuditService _audit;
    private readonly IUnitOfWork _uow;
    private readonly PasswordResetOptions _options;

    public PasswordResetService(
        IUserRepository users,
        IPasswordResetTokenRepository resetTokens,
        IRefreshTokenRepository refreshTokens,
        IPasswordHasher hasher,
        ITokenService tokens,
        IEmailSender email,
        IAuditService audit,
        IUnitOfWork uow,
        PasswordResetOptions options)
    {
        _users = users;
        _resetTokens = resetTokens;
        _refreshTokens = refreshTokens;
        _hasher = hasher;
        _tokens = tokens;
        _email = email;
        _audit = audit;
        _uow = uow;
        _options = options;
    }

    public async Task<ForgotPasswordResponse> RequestResetAsync(ForgotPasswordRequest req, string? ip, CancellationToken ct = default)
    {
        var generic = new ForgotPasswordResponse(GenericRequestMessage);
        var email = NormalizeEmail(req.Email);
        var user = await _users.GetByEmailAsync(email, ct);

        if (user is null || !user.IsActive)
        {
            // Same response as the success path: never reveal whether the email is registered.
            await _audit.LogAsync(null, "PASSWORD_RESET_REQUESTED", "User", null, "No matching active account.", ip, ct);
            return generic;
        }

        var now = DateTime.UtcNow;
        var recent = await _resetTokens.ListCreatedSinceAsync(user.Id, now.AddHours(-1), ct);
        var cooldown = TimeSpan.FromSeconds(Math.Max(0, _options.RequestCooldownSeconds));
        if (recent.Count >= Math.Max(1, _options.MaxRequestsPerHour) ||
            recent.Any(t => now - t.CreatedAtUtc < cooldown))
        {
            await _audit.LogAsync(user.Id, "PASSWORD_RESET_THROTTLED", "User", user.Id.ToString(), null, ip, ct);
            return generic;
        }

        // Only the newest link works: expire any earlier outstanding tokens.
        foreach (var old in await _resetTokens.ListActiveForUserAsync(user.Id, now, ct))
            old.ExpiresAtUtc = now;

        var rawToken = GenerateToken();
        await _resetTokens.AddAsync(new PasswordResetToken
        {
            UserId = user.Id,
            TokenHash = _tokens.Hash(rawToken),
            CreatedAtUtc = now,
            ExpiresAtUtc = now.AddMinutes(Math.Max(1, _options.TokenLifetimeMinutes))
        }, ct);
        await _uow.SaveChangesAsync(ct);

        var link = BuildResetLink(rawToken, user.Email);
        try
        {
            await _email.SendAsync(
                PasswordResetEmailTemplate.Build(user.Email, link, Math.Max(1, _options.TokenLifetimeMinutes)), ct);
            await _audit.LogAsync(user.Id, "PASSWORD_RESET_REQUESTED", "User", user.Id.ToString(), "Reset email queued.", ip, ct);
        }
        catch (Exception)
        {
            // Swallow so the response stays generic; the failure (without token or link) is audited.
            await _audit.LogAsync(user.Id, "PASSWORD_RESET_EMAIL_FAILED", "User", user.Id.ToString(), null, ip, ct);
        }

        return generic;
    }

    public async Task<ValidateResetTokenResponse> ValidateAsync(ValidateResetTokenRequest req, CancellationToken ct = default)
    {
        var (token, _) = await FindUsableTokenAsync(req.Email, req.Token, DateTime.UtcNow, ct);
        return new ValidateResetTokenResponse(token is not null);
    }

    public async Task<ResetPasswordResponse> ResetAsync(ResetPasswordRequest req, string? ip, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var (token, user) = await FindUsableTokenAsync(req.Email, req.Token, now, ct);
        if (token is null || user is null)
            throw new AppException(400, InvalidTokenMessage);

        if (_hasher.Verify(req.NewPassword, user.PasswordHash))
            throw new AppException(400, "Choose a password you haven't used for this account before.");

        await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            // Atomic single-use check: a second concurrent request with the same token gets false here.
            if (!await _resetTokens.TryConsumeAsync(token.Id, now, innerCt))
                throw new AppException(400, InvalidTokenMessage);

            user.PasswordHash = _hasher.Hash(req.NewPassword);
            user.FailedLoginCount = 0;
            user.LockoutEndUtc = null;

            foreach (var other in await _resetTokens.ListActiveForUserAsync(user.Id, now, innerCt))
                if (other.Id != token.Id) other.ExpiresAtUtc = now;

            // Sign out everywhere: existing sessions must not survive a password reset.
            await _refreshTokens.RevokeAllForUserAsync(user.Id, now, innerCt);

            await _audit.RecordAsync(
                user.Id, user.FullName, user.Role.ToString(),
                "PASSWORD_RESET_COMPLETED", "User", user.Id.ToString(),
                "Password reset via emailed link; active sessions revoked.",
                ip: ip, ct: innerCt);

            await _uow.SaveChangesAsync(innerCt);
        }, ct);

        return new ResetPasswordResponse(SuccessMessage);
    }

    private async Task<(PasswordResetToken? Token, User? User)> FindUsableTokenAsync(
        string email, string rawToken, DateTime now, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(rawToken) || string.IsNullOrWhiteSpace(email))
            return (null, null);

        var stored = await _resetTokens.GetByHashAsync(_tokens.Hash(rawToken.Trim()), ct);
        if (stored is null || stored.UsedAtUtc is not null || stored.ExpiresAtUtc <= now)
            return (null, null);

        var user = await _users.GetByIdAsync(stored.UserId, ct);
        if (user is null || !user.IsActive || !string.Equals(user.Email, NormalizeEmail(email), StringComparison.OrdinalIgnoreCase))
            return (null, null);

        return (stored, user);
    }

    private string BuildResetLink(string rawToken, string email)
    {
        var baseUrl = string.IsNullOrWhiteSpace(_options.FrontendBaseUrl)
            ? "http://localhost:3000"
            : _options.FrontendBaseUrl.TrimEnd('/');
        return $"{baseUrl}/reset-password?token={Uri.EscapeDataString(rawToken)}&email={Uri.EscapeDataString(email)}";
    }

    /// <summary>256-bit token from a cryptographically secure RNG, URL-safe base64 without padding.</summary>
    private static string GenerateToken()
        => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();
}
