using Moq;
using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs;
using ReliefHub.Application.Interfaces;
using ReliefHub.Application.Services;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;
using Xunit;

namespace ReliefHub.Tests;

public class AuthServiceTests
{
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IRefreshTokenRepository> _refresh = new();
    private readonly Mock<IPasswordHasher> _hasher = new();
    private readonly Mock<ITokenService> _tokens = new();
    private readonly Mock<IAuditService> _audit = new();
    private readonly Mock<IUnitOfWork> _uow = new();

    private AuthService Sut()
    {
        _tokens.Setup(t => t.CreateAccessToken(It.IsAny<User>())).Returns(("jwt", DateTime.UtcNow.AddMinutes(15)));
        _tokens.Setup(t => t.GenerateRefreshToken()).Returns("raw");
        _tokens.Setup(t => t.Hash(It.IsAny<string>())).Returns("hash");
        _tokens.SetupGet(t => t.RefreshTokenLifetime).Returns(TimeSpan.FromDays(7));
        return new AuthService(_users.Object, _refresh.Object, _hasher.Object, _tokens.Object, _audit.Object, _uow.Object);
    }

    [Fact]
    public async Task Register_AlwaysCreatesCitizenRole()
    {
        User? saved = null;
        _users.Setup(u => u.GetByEmailAsync(It.IsAny<string>(), default)).ReturnsAsync((User?)null);
        _users.Setup(u => u.AddAsync(It.IsAny<User>(), default)).Callback<User, CancellationToken>((u, _) => saved = u);
        _hasher.Setup(h => h.Hash(It.IsAny<string>())).Returns("pwdhash");

        var res = await Sut().RegisterCitizenAsync(new RegisterRequest { Email = "A@x.com", FullName = "A", Password = "Passw0rd1" }, null);

        Assert.Equal(UserRole.Citizen, saved!.Role);
        Assert.Equal("a@x.com", saved.Email);
        Assert.Equal("jwt", res.AccessToken);
    }

    [Fact]
    public async Task Register_DuplicateEmail_Throws409()
    {
        _users.Setup(u => u.GetByEmailAsync(It.IsAny<string>(), default)).ReturnsAsync(new User());
        var ex = await Assert.ThrowsAsync<AppException>(() =>
            Sut().RegisterCitizenAsync(new RegisterRequest { Email = "a@x.com", FullName = "A", Password = "Passw0rd1" }, null));
        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task Login_WrongPassword_Throws401()
    {
        _users.Setup(u => u.GetByEmailAsync("a@x.com", default)).ReturnsAsync(new User { Email = "a@x.com", PasswordHash = "h" });
        _hasher.Setup(h => h.Verify(It.IsAny<string>(), It.IsAny<string>())).Returns(false);
        var ex = await Assert.ThrowsAsync<AppException>(() => Sut().LoginAsync(new LoginRequest { Email = "a@x.com", Password = "bad" }, null));
        Assert.Equal(401, ex.StatusCode);
    }

    [Fact]
    public async Task Login_FiveWrongPasswords_LocksAccount()
    {
        var user = new User { Email = "a@x.com", PasswordHash = "h" };
        _users.Setup(u => u.GetByEmailAsync("a@x.com", default)).ReturnsAsync(user);
        _hasher.Setup(h => h.Verify(It.IsAny<string>(), It.IsAny<string>())).Returns(false);
        var sut = Sut();
        for (int i = 0; i < 5; i++)
            await Assert.ThrowsAsync<AppException>(() => sut.LoginAsync(new LoginRequest { Email = "a@x.com", Password = "bad" }, null));

        Assert.True(user.IsLockedOut(DateTime.UtcNow));
        var ex = await Assert.ThrowsAsync<AppException>(() => sut.LoginAsync(new LoginRequest { Email = "a@x.com", Password = "bad" }, null));
        Assert.Equal(423, ex.StatusCode);
    }

    [Fact]
    public async Task Login_ValidCredentials_ReturnsTokensAndRole()
    {
        var user = new User { Email = "a@x.com", PasswordHash = "h", Role = UserRole.CaseManager };
        _users.Setup(u => u.GetByEmailAsync("a@x.com", default)).ReturnsAsync(user);
        _hasher.Setup(h => h.Verify("Passw0rd1", "h")).Returns(true);
        var res = await Sut().LoginAsync(new LoginRequest { Email = "a@x.com", Password = "Passw0rd1" }, null);
        Assert.Equal("CaseManager", res.User.Role);
        Assert.Equal("raw", res.RefreshToken);
    }
}
