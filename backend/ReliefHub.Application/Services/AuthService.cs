using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.Services;

public interface IAuthService
{
    Task<AuthResponse> RegisterCitizenAsync(RegisterRequest req, string? ip, CancellationToken ct = default);
    Task<AuthResponse> LoginAsync(LoginRequest req, string? ip, CancellationToken ct = default);
    Task<AuthResponse> RefreshAsync(string refreshToken, string? ip, CancellationToken ct = default);
    Task LogoutAsync(string refreshToken, CancellationToken ct = default);
    Task<UserDto> GetProfileAsync(Guid userId, CancellationToken ct = default);
}

public class AuthService : IAuthService
{
    private const int MaxFailedAttempts = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    private readonly IUserRepository _users;
    private readonly IRefreshTokenRepository _refresh;
    private readonly IPasswordHasher _hasher;
    private readonly ITokenService _tokens;
    private readonly IAuditService _audit;
    private readonly IUnitOfWork _uow;

    public AuthService(IUserRepository users, IRefreshTokenRepository refresh, IPasswordHasher hasher,
                       ITokenService tokens, IAuditService audit, IUnitOfWork uow)
    {
        _users = users; _refresh = refresh; _hasher = hasher;
        _tokens = tokens; _audit = audit; _uow = uow;
    }

    public async Task<AuthResponse> RegisterCitizenAsync(RegisterRequest req, string? ip, CancellationToken ct = default)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        if (await _users.GetByEmailAsync(email, ct) is not null)
            throw new AppException(409, "An account with this email already exists.");

        var user = new User
        {
            Email = email,
            FullName = req.FullName.Trim(),
            PasswordHash = _hasher.Hash(req.Password),
            Role = UserRole.Citizen // public registration can NEVER create staff roles
        };
        await _users.AddAsync(user, ct);
        await _uow.SaveChangesAsync(ct);
        await _audit.LogAsync(user.Id, "USER_REGISTERED", "User", user.Id.ToString(), null, ip, ct);
        return await IssueTokensAsync(user, ct);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest req, string? ip, CancellationToken ct = default)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        var user = await _users.GetByEmailAsync(email, ct);
        var now = DateTime.UtcNow;

        if (user is null)
        {
            await _audit.LogAsync(null, "LOGIN_FAILED", "User", null, "Unknown email", ip, ct);
            throw new AppException(401, "Invalid email or password.");
        }
        if (!user.IsActive)
            throw new AppException(403, "This account has been deactivated.");
        if (user.IsLockedOut(now))
            throw new AppException(423, "Account temporarily locked. Try again later.");

        if (!_hasher.Verify(req.Password, user.PasswordHash))
        {
            user.FailedLoginCount++;
            if (user.FailedLoginCount >= MaxFailedAttempts)
            {
                user.LockoutEndUtc = now.Add(LockoutDuration);
                user.FailedLoginCount = 0;
            }
            await _uow.SaveChangesAsync(ct);
            await _audit.LogAsync(user.Id, "LOGIN_FAILED", "User", user.Id.ToString(), "Wrong password", ip, ct);
            throw new AppException(401, "Invalid email or password.");
        }

        user.FailedLoginCount = 0;
        user.LockoutEndUtc = null;
        var response = await IssueTokensAsync(user, ct);
        await _audit.LogAsync(user.Id, "LOGIN_SUCCESS", "User", user.Id.ToString(), null, ip, ct);
        return response;
    }

    public async Task<AuthResponse> RefreshAsync(string refreshToken, string? ip, CancellationToken ct = default)
    {
        var hash = _tokens.Hash(refreshToken);
        var stored = await _refresh.GetByHashAsync(hash, ct);
        var now = DateTime.UtcNow;

        if (stored is null || !stored.IsActive(now))
            throw new AppException(401, "Invalid or expired refresh token.");

        var user = await _users.GetByIdAsync(stored.UserId, ct);
        if (user is null || !user.IsActive)
            throw new AppException(401, "Account unavailable.");

        stored.RevokedAtUtc = now; // rotation: old token cannot be reused
        var response = await IssueTokensAsync(user, ct, stored);
        await _audit.LogAsync(user.Id, "TOKEN_REFRESHED", "User", user.Id.ToString(), null, ip, ct);
        return response;
    }

    public async Task LogoutAsync(string refreshToken, CancellationToken ct = default)
    {
        var stored = await _refresh.GetByHashAsync(_tokens.Hash(refreshToken), ct);
        if (stored is null) return;
        stored.RevokedAtUtc = DateTime.UtcNow;
        await _uow.SaveChangesAsync(ct);
        await _audit.LogAsync(stored.UserId, "LOGOUT", "User", stored.UserId.ToString(), null, null, ct);
    }

    public async Task<UserDto> GetProfileAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await _users.GetByIdAsync(userId, ct) ?? throw new AppException(404, "User not found.");
        return UserDto.From(user);
    }

    private async Task<AuthResponse> IssueTokensAsync(User user, CancellationToken ct, RefreshToken? replaced = null)
    {
        var (access, expires) = _tokens.CreateAccessToken(user);
        var raw = _tokens.GenerateRefreshToken();
        var hash = _tokens.Hash(raw);
        if (replaced is not null) replaced.ReplacedByHash = hash;

        await _refresh.AddAsync(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = hash,
            ExpiresAtUtc = DateTime.UtcNow.Add(_tokens.RefreshTokenLifetime)
        }, ct);
        await _uow.SaveChangesAsync(ct);
        return new AuthResponse(access, raw, expires, UserDto.From(user));
    }
}
