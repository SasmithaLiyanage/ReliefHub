using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.Services;

public interface IUserAdminService
{
    Task<List<UserDto>> ListAsync(CancellationToken ct = default);
    Task<UserDto> CreateAsync(Guid actorId, CreateUserRequest req, string? ip, CancellationToken ct = default);
    Task<UserDto> ChangeRoleAsync(Guid actorId, Guid userId, UserRole role, string? ip, CancellationToken ct = default);
    Task<UserDto> SetActiveAsync(Guid actorId, Guid userId, bool isActive, string? ip, CancellationToken ct = default);
}

public class UserAdminService : IUserAdminService
{
    private readonly IUserRepository _users;
    private readonly IPasswordHasher _hasher;
    private readonly IAuditService _audit;
    private readonly IUnitOfWork _uow;

    public UserAdminService(IUserRepository users, IPasswordHasher hasher, IAuditService audit, IUnitOfWork uow)
    { _users = users; _hasher = hasher; _audit = audit; _uow = uow; }

    public async Task<List<UserDto>> ListAsync(CancellationToken ct = default)
        => (await _users.ListAsync(ct)).Select(UserDto.From).ToList();

    public async Task<UserDto> CreateAsync(Guid actorId, CreateUserRequest req, string? ip, CancellationToken ct = default)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        if (await _users.GetByEmailAsync(email, ct) is not null)
            throw new AppException(409, "Email already in use.");

        var user = new User
        {
            Email = email, FullName = req.FullName.Trim(),
            PasswordHash = _hasher.Hash(req.Password),
            Role = req.Role, OrganisationId = req.OrganisationId
        };
        await _users.AddAsync(user, ct);
        await _uow.SaveChangesAsync(ct);
        await _audit.LogAsync(actorId, "USER_CREATED", "User", user.Id.ToString(), $"Role={user.Role}", ip, ct);
        return UserDto.From(user);
    }

    public async Task<UserDto> ChangeRoleAsync(Guid actorId, Guid userId, UserRole role, string? ip, CancellationToken ct = default)
    {
        var user = await _users.GetByIdAsync(userId, ct) ?? throw new AppException(404, "User not found.");
        if (actorId == userId) throw new AppException(400, "Administrators cannot change their own role.");
        var old = user.Role;
        user.Role = role;
        await _uow.SaveChangesAsync(ct);
        await _audit.LogAsync(actorId, "ROLE_CHANGED", "User", user.Id.ToString(), $"{old} -> {role}", ip, ct);
        return UserDto.From(user);
    }

    public async Task<UserDto> SetActiveAsync(Guid actorId, Guid userId, bool isActive, string? ip, CancellationToken ct = default)
    {
        var user = await _users.GetByIdAsync(userId, ct) ?? throw new AppException(404, "User not found.");
        if (actorId == userId && !isActive) throw new AppException(400, "Administrators cannot deactivate themselves.");
        user.IsActive = isActive;
        await _uow.SaveChangesAsync(ct);
        await _audit.LogAsync(actorId, isActive ? "USER_ACTIVATED" : "USER_DEACTIVATED", "User", user.Id.ToString(), null, ip, ct);
        return UserDto.From(user);
    }
}
