using ReliefHub.Domain.Enums;

namespace ReliefHub.Domain.Entities;

/// <summary>Permission assignment for a user role.</summary>
public class RolePermission
{
    public UserRole Role { get; set; }
    public Guid PermissionId { get; set; }
}
