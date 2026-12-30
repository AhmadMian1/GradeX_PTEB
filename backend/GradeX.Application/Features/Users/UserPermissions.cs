using FluentValidation;
using GradeX.Application.Common;
using GradeX.Application.Security;
using GradeX.Domain.Auditing;
using GradeX.Domain.Identity;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Users;

/// <summary>One permission a Super Admin may give an Exam Admin.</summary>
public sealed record PermissionChoiceDto(string Code, string Module, string Name, string Description, bool Granted, bool AlwaysOn);

/// <param name="Applies">False for anyone but an Exam Admin: their permissions come from their role alone.</param>
public sealed record UserPermissionsDto(bool Applies, string? Note, IReadOnlyList<PermissionChoiceDto> Choices);

public sealed record GetUserPermissionsQuery(int Id) : IRequest<UserPermissionsDto>;

/// <summary>Replaces what an Exam Admin may do (user decision, 2026-12-30). Only permissions of the Exam Admin role can be given.</summary>
public sealed record SetUserPermissionsCommand(int Id, IReadOnlyList<string> Codes) : IRequest;

/// <summary>
/// Deletes an account that never did any work. An account with work can only be deactivated, so the record of who did it
/// stays. The row is kept, renamed, because the audit log names it; it can never sign in again.
/// </summary>
public sealed record DeleteUserCommand(int Id) : IRequest;

internal sealed class SetUserPermissionsValidator : AbstractValidator<SetUserPermissionsCommand>
{
    public SetUserPermissionsValidator() => RuleFor(c => c.Codes).NotNull().Must(c => c is null || c.Count <= Permissions.All.Count);
}

/// <summary>Finds work a user did, so an account with history is never deleted.</summary>
public interface IUserActivity
{
    /// <summary>A short description of the first work found, or null if the account never did any.</summary>
    Task<string?> FirstWorkAsync(int userId, CancellationToken ct);
}

public static class ExamAdminGrants
{
    /// <summary>What a new Exam Admin starts with: front-page scanning only (user decision, 2026-12-30).</summary>
    public static IEnumerable<UserPermission> Defaults(DateTime now, int? grantedBy)
    {
        var ids = Permissions.All.ToDictionary(p => p.Code, p => p.Id);
        return SystemRoles.NewExamAdminPermissions.Select(code => new UserPermission { PermissionId = ids[code], GrantedAt = now, GrantedBy = grantedBy });
    }
}

internal sealed class UserPermissionHandlers(
    IApplicationDbContext db, UserManagement users, CredentialService credentials, IUserActivity activity, AuditService audit, ICurrentUser currentUser,
    TimeProvider clock) : IRequestHandler<GetUserPermissionsQuery, UserPermissionsDto>, IRequestHandler<SetUserPermissionsCommand>, IRequestHandler<DeleteUserCommand>
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>The most an Exam Admin can be given: the Exam Admin role's permissions, never one reserved for Super Admins.</summary>
    private Task<List<Permission>> GrantableAsync(CancellationToken ct) =>
        db.RolePermissions.Where(rp => rp.RoleId == SystemRoles.ExamAdminId && !Permissions.SuperAdminOnly.Contains(rp.Permission.Code))
            .Select(rp => rp.Permission).OrderBy(p => p.Id).ToListAsync(ct);

    private static string? NotApplicable(User user) =>
        user.UserRoles.Any(ur => ur.RoleId == SystemRoles.SuperAdminId) ? "A Super Admin holds every permission; there is nothing to choose."
        : user.UserRoles.All(ur => ur.RoleId != SystemRoles.ExamAdminId) ? "Permissions are chosen only for Exam Admins. This account's role decides what it can do."
        : null;

    public async Task<UserPermissionsDto> Handle(GetUserPermissionsQuery q, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().Include(u => u.UserRoles).FirstOrDefaultAsync(u => u.Id == q.Id && u.DeletedAt == null, ct)
            ?? throw new NotFoundException("User");
        var note = NotApplicable(user);
        var granted = await db.UserPermissions.Where(p => p.UserId == user.Id).Select(p => p.PermissionId).ToListAsync(ct);
        var choices = (await GrantableAsync(ct)).Select(p => new PermissionChoiceDto(p.Code, p.Module, p.Name, p.Description,
            SystemRoles.AlwaysGranted.Contains(p.Code) || granted.Contains(p.Id), SystemRoles.AlwaysGranted.Contains(p.Code))).ToList();
        return new UserPermissionsDto(note is null, note, choices);
    }

    public async Task Handle(SetUserPermissionsCommand c, CancellationToken ct)
    {
        users.EnsureNotSelf(c.Id, "You cannot choose your own permissions.");
        var user = await users.LoadManageableAsync(c.Id, ct);
        if (user.IsDeleted) throw new NotFoundException("User");
        if (NotApplicable(user) is { } note) throw new BusinessRuleException(note);

        var grantable = (await GrantableAsync(ct)).ToDictionary(p => p.Code);
        var unknown = c.Codes.Where(code => !grantable.ContainsKey(code)).Distinct().ToList();
        if (unknown.Count > 0)
            throw new BusinessRuleException($"These cannot be given to an Exam Admin: {string.Join(", ", unknown)}. Approvals and account management stay with Super Admins.");

        var wanted = c.Codes.Where(code => !SystemRoles.AlwaysGranted.Contains(code)).Select(code => grantable[code].Id).ToHashSet();
        var current = await db.UserPermissions.Where(p => p.UserId == user.Id).ToListAsync(ct);
        var removed = current.Where(p => !wanted.Contains(p.PermissionId)).ToList();
        var added = wanted.Where(id => current.All(p => p.PermissionId != id)).ToList();
        if (removed.Count == 0 && added.Count == 0) return;

        var codes = Permissions.All.ToDictionary(p => p.Id, p => p.Code);
        var before = current.Select(p => codes[p.PermissionId]).Order().ToList();
        db.UserPermissions.RemoveRange(removed);
        foreach (var id in added) db.UserPermissions.Add(new UserPermission { UserId = user.Id, PermissionId = id, GrantedAt = Now, GrantedBy = currentUser.UserId });
        audit.Add(AuditActions.UserPermissionsChanged, $"Changed what {user.Username} may do.", target: user,
            details: new { before, after = wanted.Select(id => codes[id]).Order() });
        await db.SaveChangesAsync(ct);
    }

    public async Task Handle(DeleteUserCommand c, CancellationToken ct)
    {
        users.EnsureNotSelf(c.Id, "You cannot delete your own account.");
        var user = await users.LoadManageableAsync(c.Id, ct);
        if (user.IsDeleted) throw new NotFoundException("User");
        if (user.UserRoles.Any(ur => ur.RoleId == SystemRoles.SuperAdminId))
            throw new BusinessRuleException("A Super Admin account cannot be deleted. Deactivate it instead.");
        if (await activity.FirstWorkAsync(user.Id, ct) is { } work)
            throw new BusinessRuleException($"{user.FullName} has already worked in GradeX ({work}). To keep the record of who did that work, the account can only be deactivated.");

        var original = new { user.Username, user.FullName, user.Email };
        await db.InTransactionAsync(async () =>
        {
            await credentials.RevokeSessionsAsync(user.Id, "Account deleted", null, ct);
            db.UserRoles.RemoveRange(user.UserRoles);
            db.UserPermissions.RemoveRange(await db.UserPermissions.Where(p => p.UserId == user.Id).ToListAsync(ct));
            db.MfaRecoveryCodes.RemoveRange(await db.MfaRecoveryCodes.Where(r => r.UserId == user.Id).ToListAsync(ct));
            db.PasswordResetTokens.RemoveRange(await db.PasswordResetTokens.Where(t => t.UserId == user.Id).ToListAsync(ct));
            user.ClearMfa();
            (user.IsActive, user.DeletedAt, user.DeletedBy) = (false, Now, currentUser.UserId);
            // Frees the username and email for a new account; the audit log keeps the original ones.
            (user.Username, user.Email, user.PhoneNumber) = ($"deleted.{user.Id}", $"deleted.{user.Id}@deleted.invalid", null);
            audit.Add(AuditActions.UserDeleted, $"Deleted the unused account {original.Username} ({original.FullName}).", target: user, details: original);
            await db.SaveChangesAsync(ct);
        }, ct);
    }
}
