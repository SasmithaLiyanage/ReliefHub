using Moq;
using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs;
using ReliefHub.Application.Interfaces;
using ReliefHub.Application.Services;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;
using Xunit;

namespace ReliefHub.Tests;

public class PasswordResetServiceTests
{
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IPasswordResetTokenRepository> _resetTokens = new();
    private readonly Mock<IRefreshTokenRepository> _refresh = new();
    private readonly Mock<IPasswordHasher> _hasher = new();
    private readonly Mock<ITokenService> _tokens = new();
    private readonly Mock<IEmailSender> _email = new();
    private readonly Mock<IAuditService> _audit = new();
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly PasswordResetOptions _options = new() { FrontendBaseUrl = "https://app.example.org/" };

    private readonly List<PasswordResetToken> _stored = new();
    private readonly List<EmailMessage> _sent = new();

    private readonly User _user = new()
    {
        Id = Guid.NewGuid(), Email = "kavindi@example.org", FullName = "Kavindi", PasswordHash = "old-hash",
        Role = UserRole.Citizen, IsActive = true, FailedLoginCount = 3, LockoutEndUtc = DateTime.UtcNow.AddMinutes(5)
    };

    private PasswordResetService Sut()
    {
        // Deterministic stand-in for SHA-256 so tests can look tokens up by raw value.
        _tokens.Setup(t => t.Hash(It.IsAny<string>())).Returns((string raw) => "h:" + raw);

        _users.Setup(u => u.GetByEmailAsync(_user.Email, It.IsAny<CancellationToken>())).ReturnsAsync(_user);
        _users.Setup(u => u.GetByIdAsync(_user.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_user);

        _resetTokens.Setup(r => r.AddAsync(It.IsAny<PasswordResetToken>(), It.IsAny<CancellationToken>()))
            .Callback<PasswordResetToken, CancellationToken>((t, _) => _stored.Add(t))
            .Returns(Task.CompletedTask);
        _resetTokens.Setup(r => r.GetByHashAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string h, CancellationToken _) => _stored.FirstOrDefault(t => t.TokenHash == h));
        _resetTokens.Setup(r => r.ListCreatedSinceAsync(It.IsAny<Guid>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, DateTime since, CancellationToken _) =>
                _stored.Where(t => t.UserId == id && t.CreatedAtUtc >= since).ToList());
        _resetTokens.Setup(r => r.ListActiveForUserAsync(It.IsAny<Guid>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, DateTime now, CancellationToken _) =>
                _stored.Where(t => t.UserId == id && t.UsedAtUtc == null && t.ExpiresAtUtc > now).ToList());
        _resetTokens.Setup(r => r.TryConsumeAsync(It.IsAny<Guid>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, DateTime now, CancellationToken _) =>
            {
                var t = _stored.FirstOrDefault(x => x.Id == id && x.UsedAtUtc == null && x.ExpiresAtUtc > now);
                if (t is null) return false;
                t.UsedAtUtc = now;
                return true;
            });

        _email.Setup(e => e.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()))
            .Callback<EmailMessage, CancellationToken>((m, _) => _sent.Add(m))
            .Returns(Task.CompletedTask);

        _hasher.Setup(h => h.Verify(It.IsAny<string>(), "old-hash")).Returns(false);
        _hasher.Setup(h => h.Hash(It.IsAny<string>())).Returns((string p) => "bcrypt:" + p.Length);

        _uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task> fn, CancellationToken ct) => fn(ct));

        return new PasswordResetService(_users.Object, _resetTokens.Object, _refresh.Object, _hasher.Object,
            _tokens.Object, _email.Object, _audit.Object, _uow.Object, _options);
    }

    private static string TokenFrom(EmailMessage m)
    {
        var start = m.TextBody.IndexOf("token=", StringComparison.Ordinal) + "token=".Length;
        var end = m.TextBody.IndexOf('&', start);
        return Uri.UnescapeDataString(m.TextBody[start..end]);
    }

    [Fact]
    public async Task Request_UnknownEmail_ReturnsGenericMessage_AndSendsNothing()
    {
        var res = await Sut().RequestResetAsync(new ForgotPasswordRequest { Email = "nobody@example.org" }, null);

        Assert.Equal(PasswordResetService.GenericRequestMessage, res.Message);
        Assert.Empty(_sent);
        Assert.Empty(_stored);
    }

    [Fact]
    public async Task Request_KnownEmail_SameMessage_StoresOnlyHash_AndEmailsBrandedLink()
    {
        var res = await Sut().RequestResetAsync(new ForgotPasswordRequest { Email = "  Kavindi@Example.org " }, null);

        Assert.Equal(PasswordResetService.GenericRequestMessage, res.Message);
        var stored = Assert.Single(_stored);
        var mail = Assert.Single(_sent);
        var raw = TokenFrom(mail);

        Assert.Equal("Reset Your ReliefHub Password", mail.Subject);
        Assert.Equal("h:" + raw, stored.TokenHash);            // only the hash is stored
        Assert.True(raw.Length >= 43);                         // 32 random bytes, base64url
        Assert.Contains("https://app.example.org/reset-password?token=", mail.TextBody);
        Assert.InRange(stored.ExpiresAtUtc, DateTime.UtcNow.AddMinutes(29), DateTime.UtcNow.AddMinutes(31));
        Assert.Contains("If you did not request this change, you can safely ignore this email.", mail.HtmlBody);
    }

    [Fact]
    public async Task Request_RepeatedWithinCooldown_IsThrottledButStillGeneric()
    {
        var sut = Sut();
        await sut.RequestResetAsync(new ForgotPasswordRequest { Email = _user.Email }, null);
        var second = await sut.RequestResetAsync(new ForgotPasswordRequest { Email = _user.Email }, null);

        Assert.Equal(PasswordResetService.GenericRequestMessage, second.Message);
        Assert.Single(_sent);
    }

    [Fact]
    public async Task Request_NewLink_InvalidatesPreviousLink()
    {
        _options.RequestCooldownSeconds = 0;
        var sut = Sut();
        await sut.RequestResetAsync(new ForgotPasswordRequest { Email = _user.Email }, null);
        await sut.RequestResetAsync(new ForgotPasswordRequest { Email = _user.Email }, null);

        var first = TokenFrom(_sent[0]);
        var second = TokenFrom(_sent[1]);
        Assert.False((await sut.ValidateAsync(new ValidateResetTokenRequest { Email = _user.Email, Token = first })).Valid);
        Assert.True((await sut.ValidateAsync(new ValidateResetTokenRequest { Email = _user.Email, Token = second })).Valid);
    }

    [Fact]
    public async Task Reset_ValidToken_UpdatesHash_ClearsLockout_RevokesSessions_AndIsSingleUse()
    {
        var sut = Sut();
        await sut.RequestResetAsync(new ForgotPasswordRequest { Email = _user.Email }, null);
        var raw = TokenFrom(_sent.Single());
        var req = new ResetPasswordRequest { Email = _user.Email, Token = raw, NewPassword = "NewPassw0rd" };

        var res = await sut.ResetAsync(req, null);

        Assert.Equal("Your password has been successfully reset.", res.Message);
        Assert.Equal("bcrypt:11", _user.PasswordHash);
        Assert.Equal(0, _user.FailedLoginCount);
        Assert.Null(_user.LockoutEndUtc);
        Assert.NotNull(_stored.Single().UsedAtUtc);
        _refresh.Verify(r => r.RevokeAllForUserAsync(_user.Id, It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Once);

        var reuse = await Assert.ThrowsAsync<AppException>(() => sut.ResetAsync(req, null));
        Assert.Equal(400, reuse.StatusCode);
    }

    [Fact]
    public async Task Reset_ExpiredToken_Throws400()
    {
        var sut = Sut();
        await sut.RequestResetAsync(new ForgotPasswordRequest { Email = _user.Email }, null);
        var raw = TokenFrom(_sent.Single());
        _stored.Single().ExpiresAtUtc = DateTime.UtcNow.AddSeconds(-1);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            sut.ResetAsync(new ResetPasswordRequest { Email = _user.Email, Token = raw, NewPassword = "NewPassw0rd" }, null));
        Assert.Equal(400, ex.StatusCode);
        Assert.Equal("old-hash", _user.PasswordHash);
    }

    [Fact]
    public async Task Reset_TokenForDifferentEmail_Throws400()
    {
        var sut = Sut();
        await sut.RequestResetAsync(new ForgotPasswordRequest { Email = _user.Email }, null);
        var raw = TokenFrom(_sent.Single());

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            sut.ResetAsync(new ResetPasswordRequest { Email = "attacker@example.org", Token = raw, NewPassword = "NewPassw0rd" }, null));
        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public async Task Request_EmailFailure_StillReturnsGenericMessage()
    {
        var sut = Sut();
        _email.Setup(e => e.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("queue full"));

        var res = await sut.RequestResetAsync(new ForgotPasswordRequest { Email = _user.Email }, null);
        Assert.Equal(PasswordResetService.GenericRequestMessage, res.Message);
    }

    [Fact]
    public async Task AuditDetails_NeverContainRawToken()
    {
        var details = new List<string?>();
        _audit.Setup(a => a.LogAsync(It.IsAny<Guid?>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(),
                It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .Callback<Guid?, string, string, string?, string?, string?, CancellationToken>((_, _, _, _, d, _, _) => details.Add(d))
            .Returns(Task.CompletedTask);

        var sut = Sut();
        await sut.RequestResetAsync(new ForgotPasswordRequest { Email = _user.Email }, null);
        var raw = TokenFrom(_sent.Single());

        Assert.NotEmpty(details);
        Assert.All(details, d => Assert.DoesNotContain(raw, d ?? string.Empty));
    }
}
