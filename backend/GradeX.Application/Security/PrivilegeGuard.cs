using GradeX.Application.Common;
using GradeX.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Security;

/// <summary>
/// Prevents privilege escalation. Nobody can manage an account, or grant a role, that carries administrative
/// permissions they do not hold themselves. Operational permissions (for example marking) are deliberately
/// exempt: an Exam Admin must be able to create examiners without being one.
/// </summary>
public sealed class PrivilegeGuard(IApplicationDbContext db, ICurrentUser currentUser)
{
    private static readonly string[] AdministrativeModules = ["Users", "Roles", "Audit"];

    public static readonly IReadOnlySet<string> AdministrativePermissions =
        Permissions.All.Where(p => AdministrativeModules.Contains(p.Module)).Select(p => p.Code).ToHashSet();

    public static bool Exceeds(IEnumerable<string> requested, IReadOnlySet<string> held) =>
        requested.Any(p => AdministrativePermissions.Contains(p) && !held.Contains(p));

    public async Task EnsureCanManageUserAsync(int userId, CancellationToken ct)
    {
        var roleIds = await db.UserRoles.Where(ur => ur.UserId == userId).Select(ur => ur.RoleId).ToListAsync(ct);
        await EnsureCanGrantRolesAsync(roleIds, ct, "This account has higher privileges than yours, so you cannot change it.");
    }

    public async Task EnsureCanGrantRolesAsync(IReadOnlyCollection<int> roleIds, CancellationToken ct,
        string message = "You cannot assign a role that has higher privileges than yours.")
    {
        if (roleIds.Count == 0) return;
        var codes = await db.RolePermissions.Where(rp => roleIds.Contains(rp.RoleId))
            .Select(rp => rp.Permission.Code).Distinct().ToListAsync(ct);
        EnsureCanGrant(codes, message);
    }

    public void EnsureCanGrant(IEnumerable<string> permissionCodes, string message)
    {
        if (Exceeds(permissionCodes, currentUser.Permissions)) throw new ForbiddenException(message);
    }
}
