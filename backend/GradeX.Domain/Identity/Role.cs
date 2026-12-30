using GradeX.Domain.Common;

namespace GradeX.Domain.Identity;

public class Role : AuditableEntity
{
    public required string Name { get; set; }
    public string? Description { get; set; }
    /// <summary>System roles cannot be renamed or deactivated.</summary>
    public bool IsSystem { get; set; }

    public ICollection<UserRole> UserRoles { get; set; } = [];
    public ICollection<RolePermission> RolePermissions { get; set; } = [];
}

public class UserRole
{
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public int RoleId { get; set; }
    public Role Role { get; set; } = null!;
    public DateTime AssignedAt { get; set; }
    public int? AssignedBy { get; set; }
}

/// <summary>Permissions are owned by code (see <see cref="Permissions"/>) and seeded through migrations.</summary>
public class Permission
{
    public int Id { get; set; }
    public required string Code { get; set; }
    public required string Module { get; set; }
    public required string Name { get; set; }
    public required string Description { get; set; }

    public ICollection<RolePermission> RolePermissions { get; set; } = [];
}

public class RolePermission
{
    public int RoleId { get; set; }
    public Role Role { get; set; } = null!;
    public int PermissionId { get; set; }
    public Permission Permission { get; set; } = null!;
}

/// <summary>
/// One permission of the Exam Admin role that the Super Admin gave this Exam Admin (user decision, 2026-12-30). An Exam Admin
/// holds only the role's permissions listed here, plus <see cref="SystemRoles.AlwaysGranted"/>.
/// </summary>
public class UserPermission
{
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public int PermissionId { get; set; }
    public Permission Permission { get; set; } = null!;
    public DateTime GrantedAt { get; set; }
    public int? GrantedBy { get; set; }
}
