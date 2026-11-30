using ReliefHub.Application.Common;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.Common;

/// <summary>Re-validates actor existence, active status, and role permissions inside application services.</summary>
public static class RoleGuard
{
    public static async Task<User> EnsureRoleAsync(
        IUserRepository users,
        Guid actorId,
        CancellationToken ct,
        params UserRole[] allowedRoles)
    {
        var user = await users.GetByIdAsync(actorId, ct)
            ?? throw new AppException(401, "Authenticated user record not found.");

        if (!user.IsActive)
            throw new AppException(403, "This user account has been deactivated.");

        if (allowedRoles.Length > 0 && !allowedRoles.Contains(user.Role))
            throw new AppException(403, $"Role '{user.Role}' is not authorized to perform this action.");

        return user;
    }

    public static async Task<User> EnsureActiveUserAsync(
        IUserRepository users,
        Guid actorId,
        CancellationToken ct)
    {
        var user = await users.GetByIdAsync(actorId, ct)
            ?? throw new AppException(401, "Authenticated user record not found.");

        if (!user.IsActive)
            throw new AppException(403, "This user account has been deactivated.");

        return user;
    }
}
