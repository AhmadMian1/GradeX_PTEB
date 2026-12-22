using FluentValidation;
using GradeX.Application.Common;
using GradeX.Application.Features.Users;
using GradeX.Application.Security;
using GradeX.Domain.Auditing;
using GradeX.Domain.Identity;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Roles;

public sealed record RoleListItemDto(int Id, string Name, string? Description, bool IsSystem, bool IsActive, int UserCount, int PermissionCount);
public sealed record RoleDetailDto(
    int Id, string Name, string? Description, bool IsSystem, bool IsActive, int UserCount, IReadOnlyList<string> Permissions, byte[] RowVersion);
public sealed record RoleOptionDto(int Id, string Name, bool CanAssign);
public sealed record PermissionDto(string Code, string Module, string Name, string Description, bool SuperAdminOnly);

public sealed record GetRolesQuery(string? Search = null, bool? IsActive = null, int Page = 1, int PageSize = 10)
    : IRequest<PagedResult<RoleListItemDto>>, IPagedQuery;
/// <summary>Active roles for pickers, flagged with whether the caller may assign them.</summary>
public sealed record GetRoleOptionsQuery : IRequest<IReadOnlyList<RoleOptionDto>>;
public sealed record GetRoleQuery(int Id) : IRequest<RoleDetailDto>;
public sealed record GetPermissionsQuery : IRequest<IReadOnlyList<PermissionDto>>;

public sealed record CreateRoleCommand(string Name, string? Description) : IRequest<int>;
public sealed record UpdateRoleCommand(int Id, string Name, string? Description, bool IsActive, byte[] RowVersion) : IRequest;
public sealed record SetRolePermissionsCommand(int Id, IReadOnlyList<string> Permissions) : IRequest;

internal sealed class GetRolesValidator : AbstractValidator<GetRolesQuery>
{
    public GetRolesValidator()
    {
        this.AddPagingRules();
        RuleFor(q => q.Search).MaximumLength(100);
    }
}
internal sealed class CreateRoleValidator : AbstractValidator<CreateRoleCommand>
{
    public CreateRoleValidator()
    {
        RuleFor(c => c.Name).NotEmpty().MaximumLength(100);
        RuleFor(c => c.Description).MaximumLength(300);
    }
}
internal sealed class UpdateRoleValidator : AbstractValidator<UpdateRoleCommand>
{
    public UpdateRoleValidator()
    {
        RuleFor(c => c.Name).NotEmpty().MaximumLength(100);
        RuleFor(c => c.Description).MaximumLength(300);
        RuleFor(c => c.RowVersion).NotEmpty();
    }
}
internal sealed class SetRolePermissionsValidator : AbstractValidator<SetRolePermissionsCommand>
{
    public SetRolePermissionsValidator() => RuleFor(c => c.Permissions).NotNull();
}

internal sealed class GetRolesHandler(IApplicationDbContext db) : IRequestHandler<GetRolesQuery, PagedResult<RoleListItemDto>>
{
    public Task<PagedResult<RoleListItemDto>> Handle(GetRolesQuery q, CancellationToken ct)
    {
        var roles = db.Roles.AsNoTracking();
        if (q.Search?.Trim() is { Length: > 0 } search)
            roles = roles.Where(r => r.Name.Contains(search) || r.Description!.Contains(search));
        if (q.IsActive is { } active) roles = roles.Where(r => r.IsActive == active);
        return roles.OrderBy(r => r.Id).Select(r => new RoleListItemDto(
            r.Id, r.Name, r.Description, r.IsSystem, r.IsActive, r.UserRoles.Count, r.RolePermissions.Count)).ToPagedResultAsync(q, ct);
    }
}

internal sealed class GetRoleOptionsHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetRoleOptionsQuery, IReadOnlyList<RoleOptionDto>>
{
    public async Task<IReadOnlyList<RoleOptionDto>> Handle(GetRoleOptionsQuery request, CancellationToken ct)
    {
        var roles = await db.Roles.AsNoTracking().Where(r => r.IsActive).OrderBy(r => r.Id)
            .Select(r => new { r.Id, r.Name, Codes = r.RolePermissions.Select(rp => rp.Permission.Code).ToList() }).ToListAsync(ct);
        return [.. roles.Select(r => new RoleOptionDto(r.Id, r.Name, !PrivilegeGuard.Exceeds(r.Codes, currentUser.Permissions)))];
    }
}

internal sealed class GetRoleHandler(IApplicationDbContext db) : IRequestHandler<GetRoleQuery, RoleDetailDto>
{
    public async Task<RoleDetailDto> Handle(GetRoleQuery request, CancellationToken ct) =>
        await db.Roles.AsNoTracking().Where(r => r.Id == request.Id).Select(r => new RoleDetailDto(
            r.Id, r.Name, r.Description, r.IsSystem, r.IsActive, r.UserRoles.Count,
            r.RolePermissions.OrderBy(rp => rp.PermissionId).Select(rp => rp.Permission.Code).ToList(), r.RowVersion))
            .FirstOrDefaultAsync(ct) ?? throw new NotFoundException("Role");
}

internal sealed class GetPermissionsHandler(IApplicationDbContext db) : IRequestHandler<GetPermissionsQuery, IReadOnlyList<PermissionDto>>
{
    public async Task<IReadOnlyList<PermissionDto>> Handle(GetPermissionsQuery request, CancellationToken ct) =>
        await db.Permissions.AsNoTracking().OrderBy(p => p.Id)
            .Select(p => new PermissionDto(p.Code, p.Module, p.Name, p.Description, Permissions.SuperAdminOnly.Contains(p.Code))).ToListAsync(ct);
}

internal sealed class CreateRoleHandler(IApplicationDbContext db, AuditService audit) : IRequestHandler<CreateRoleCommand, int>
{
    public async Task<int> Handle(CreateRoleCommand request, CancellationToken ct)
    {
        var name = request.Name.Trim();
        if (await db.Roles.AnyAsync(r => r.Name == name, ct)) throw new ConflictException("A role with this name already exists.");

        var role = new Role { Name = name, Description = request.Description.NullIfBlank() };
        db.Roles.Add(role);
        await db.InTransactionAsync(async () =>
        {
            await db.SaveChangesAsync(ct);
            audit.Add(AuditActions.RoleCreated, $"Created role {role.Name}.", entityType: nameof(Role), entityId: role.Id.ToString());
            await db.SaveChangesAsync(ct);
        }, ct);
        return role.Id;
    }
}

internal sealed class UpdateRoleHandler(IApplicationDbContext db, PrivilegeGuard guard, AuditService audit) : IRequestHandler<UpdateRoleCommand>
{
    public async Task Handle(UpdateRoleCommand request, CancellationToken ct)
    {
        var role = await db.Roles.FirstOrDefaultAsync(r => r.Id == request.Id, ct) ?? throw new NotFoundException("Role");
        await guard.EnsureCanGrantRolesAsync([role.Id], ct, "This role has higher privileges than yours, so you cannot change it.");
        if (!role.RowVersion.SequenceEqual(request.RowVersion))
            throw new ConflictException("This role was changed by someone else. Reload and try again.");

        var name = request.Name.Trim();
        if (role.IsSystem && (name != role.Name || !request.IsActive))
            throw new BusinessRuleException("System roles cannot be renamed or deactivated.");
        if (await db.Roles.AnyAsync(r => r.Name == name && r.Id != role.Id, ct))
            throw new ConflictException("A role with this name already exists.");

        var before = new { role.Name, role.Description, role.IsActive };
        role.Name = name;
        role.Description = request.Description.NullIfBlank();
        role.IsActive = request.IsActive;
        var after = new { role.Name, role.Description, role.IsActive };
        if (before.Equals(after)) return;

        audit.Add(AuditActions.RoleUpdated, $"Updated role {role.Name}.", entityType: nameof(Role), entityId: role.Id.ToString(),
            details: new { before, after });
        await db.SaveChangesAsync(ct);
    }
}

internal sealed class SetRolePermissionsHandler(IApplicationDbContext db, PrivilegeGuard guard, AuditService audit)
    : IRequestHandler<SetRolePermissionsCommand>
{
    public async Task Handle(SetRolePermissionsCommand request, CancellationToken ct)
    {
        var role = await db.Roles.Include(r => r.RolePermissions).ThenInclude(rp => rp.Permission)
            .FirstOrDefaultAsync(r => r.Id == request.Id, ct) ?? throw new NotFoundException("Role");
        if (role.Id == SystemRoles.SuperAdminId)
            throw new BusinessRuleException("Super Admin always has every permission and cannot be changed.");

        var requested = request.Permissions.Distinct().ToList();
        if (requested.Intersect(Permissions.SuperAdminOnly).Any())
            throw new BusinessRuleException("Only Super Admin can create users and assign examiners. These permissions cannot be given to another role.");
        var permissions = await db.Permissions.Where(p => requested.Contains(p.Code)).ToListAsync(ct);
        if (permissions.Count != requested.Count) throw new BusinessRuleException("One or more permissions do not exist.");

        var before = role.RolePermissions.Select(rp => rp.Permission.Code).ToList();
        var added = permissions.Where(p => !before.Contains(p.Code)).ToList();
        var removed = role.RolePermissions.Where(rp => !requested.Contains(rp.Permission.Code)).ToList();
        if (added.Count == 0 && removed.Count == 0) return;
        guard.EnsureCanGrant(before.Concat(requested), "This role carries permissions that you do not hold, so you cannot change it.");

        foreach (var rolePermission in removed) role.RolePermissions.Remove(rolePermission);
        foreach (var permission in added) role.RolePermissions.Add(new RolePermission { PermissionId = permission.Id });

        audit.Add(AuditActions.RolePermissionsChanged, $"Changed permissions of role {role.Name}.",
            entityType: nameof(Role), entityId: role.Id.ToString(),
            details: new { added = added.Select(p => p.Code), removed = removed.Select(rp => rp.Permission.Code) });
        await db.SaveChangesAsync(ct);
    }
}
